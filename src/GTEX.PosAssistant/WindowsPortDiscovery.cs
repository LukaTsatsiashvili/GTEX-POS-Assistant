using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;
using GTEX.PosAssistant.Core;

namespace GTEX.PosAssistant;

internal sealed class WindowsPortDiscovery
{
    private static readonly Guid PortsClass = new("4d36e978-e325-11ce-bfc1-08002be10318");
    private static readonly Guid ComInterface = new("86e0d1e0-8089-11d0-9ce4-08003e301f73");
    private static readonly Guid DateFormat = new("83da6326-97a6-4088-9453-a1923f573b29");
    private static readonly Guid BusFormat = new("540b947e-8b40-45bc-a8a2-6a0b894cbda2");
    private static readonly IntPtr Invalid = new(-1);
    private const uint Present = 2, DeviceInterface = 16;
    private static readonly Regex ComPattern = new(@"^COM[1-9][0-9]*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex NamePattern = new(@"\((COM[1-9][0-9]*)\)\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private sealed record Raw(string Id, string Port, string Name, DateTimeOffset? First,
        DateTimeOffset? Arrival, DateTimeOffset? Install, DateTimeOffset? Removal, string Source, HardwareMetadata Hardware);

    public PortDevice[] Scan()
    {
        var listed = ReadOsPorts();
        // Device interface and setup-class sets overlap. Prefer the interface when available.
        var all = new Dictionary<string, Raw>(StringComparer.OrdinalIgnoreCase);
        var present = new Dictionary<string, Raw>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in Enumerate(PortsClass, 0).Concat(Enumerate(ComInterface, DeviceInterface)))
            all[row.Id] = row;
        foreach (var row in Enumerate(PortsClass, Present).Concat(Enumerate(ComInterface, Present | DeviceInterface)))
            present[row.Id] = row;
        foreach (var row in present.Values) all[row.Id] = row;
        var result = all.Values.Select(r => new PortDevice(r.Id, r.Port, r.Name,
            present.ContainsKey(r.Id), listed.Contains(r.Port), r.First, r.Arrival, r.Install, r.Removal, r.Source, r.Hardware)).ToList();
        var mapped = result.Where(r => r.Present == true).Select(r => r.Port).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var port in listed.Where(p => !mapped.Contains(p)))
            result.Add(new PortDevice("os:" + port, port, "Unmapped serial port", null, true, null, null, null, null, "OS registry"));
        return result.ToArray();
    }

    // Present-device topology is independent of the historical COM scan.
    // Read exact-node registry port names only; never open a device handle for I/O.
    private sealed record DiagnosticRaw(PeripheralNode Node, string Name, string? Port, uint? Problem,
        DateTimeOffset? Arrival, DateTimeOffset? First, bool HidKeyboard, HardwareMetadata Hardware);

    public DiagnosticDevice[] ScanDiagnostics()
    {
        var set = SetupDiGetClassDevsAll(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, Present | 4);
        if (set == Invalid) throw new Win32Exception(Marshal.GetLastWin32Error());
        var raw = new Dictionary<uint, DiagnosticRaw>();
        try
        {
            for (uint i = 0; ; i++)
            {
                var info = new DeviceInfo { Size = (uint)Marshal.SizeOf<DeviceInfo>() };
                if (!SetupDiEnumDeviceInfo(set, i, ref info))
                {
                    int error = Marshal.GetLastWin32Error();
                    if (error == 259) break;
                    throw new Win32Exception(error);
                }
                var buffer = new StringBuilder(1024);
                if (!SetupDiGetDeviceInstanceIdW(set, ref info, buffer, (uint)buffer.Capacity, out _)) continue;
                var id = buffer.ToString();
                var cls = ReadText(set, ref info, 7) ?? "Unknown";
                var node = new PeripheralNode(info.DevInst, CM_Get_Parent(out var parent, info.DevInst, 0) == 0 ? parent : null,
                    id, cls, ReadDword(set, ref info, 15), ReadDword(set, ref info, 31));
                var name = ReadText(set, ref info, 12) ?? ReadText(set, ref info, 0) ?? "Unknown device";
                uint? problem = CM_Get_DevNode_Status(out var status, out var code, info.DevInst, 0) == 0
                    ? (status & 0x400) != 0 ? (uint?)code : 0u : null;
                string? port = null;
                // PortName is read only for relevant classes / enumerators.
                if (cls.Equals("Ports", StringComparison.OrdinalIgnoreCase) || cls.Equals("Modem", StringComparison.OrdinalIgnoreCase) ||
                    id.StartsWith(@"USB\", StringComparison.OrdinalIgnoreCase) || id.StartsWith(@"FTDIBUS\", StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        var candidate = ReadPort(set, ref info);
                        if (candidate is not null && Regex.IsMatch(candidate, @"^(COM|LPT)[1-9][0-9]*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                            port = candidate.ToUpperInvariant();
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException) { }
                }
                raw[info.DevInst] = new(node, name, port, problem, ReadDate(set, ref info, 102), ReadDate(set, ref info, 101),
                    IsHidKeyboard(set, ref info), ReadHardware(set, ref info, id));
            }
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
        var topology = raw.ToDictionary(p => p.Key, p => p.Value.Node);
        var result = new Dictionary<string, DiagnosticDevice>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in raw.Values)
        {
            var connection = PeripheralTopology.Resolve(row.Node, topology, row.Port);
            if (connection is null) continue;
            result[row.Node.Id] = new DiagnosticDevice(row.Node.Id, row.Name, row.Node.DeviceClass, row.Port,
                row.Problem, row.Arrival, row.First, row.HidKeyboard, connection, row.Hardware);
        }
        return result.Values.ToArray();
    }

    [DllImport("cfgmgr32.dll", ExactSpelling = true)]
    private static extern uint CM_Get_Parent(out uint parent, uint child, uint flags);

    private static uint? ReadDword(IntPtr set, ref DeviceInfo info, uint property)
    {
        var bytes = new byte[4];
        return SetupDiGetDeviceRegistryPropertyW(set, ref info, property, out var type, bytes, 4, out var size)
            && type == 4 && size == 4 ? BitConverter.ToUInt32(bytes) : null;
    }

    [DllImport("setupapi.dll", EntryPoint = "SetupDiGetClassDevsW", ExactSpelling = true, SetLastError = true)]
    private static extern IntPtr SetupDiGetClassDevsAll(IntPtr guid, IntPtr enumerator, IntPtr hwnd, uint flags);
    [DllImport("cfgmgr32.dll", ExactSpelling = true)]
    private static extern uint CM_Get_DevNode_Status(out uint status, out uint problem, uint devInst, uint flags);

    private static HashSet<string> ReadOsPorts()
    {
        using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DEVICEMAP\SERIALCOMM", false);
        var values = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (key is not null)
            foreach (var name in key.GetValueNames())
                if (key.GetValue(name) is string port && ComPattern.IsMatch(port))
                    values.Add(port.ToUpperInvariant());
        return values;
    }

    private static IEnumerable<Raw> Enumerate(Guid guid, uint flags)
    {
        var set = SetupDiGetClassDevsW(ref guid, IntPtr.Zero, IntPtr.Zero, flags);
        if (set == Invalid) throw new Win32Exception(Marshal.GetLastWin32Error());
        try
        {
            for (uint i = 0; ; i++)
            {
                var info = new DeviceInfo { Size = (uint)Marshal.SizeOf<DeviceInfo>() };
                if (!SetupDiEnumDeviceInfo(set, i, ref info))
                {
                    int error = Marshal.GetLastWin32Error();
                    if (error == 259) yield break;
                    throw new Win32Exception(error);
                }
                var id = new StringBuilder(1024);
                if (!SetupDiGetDeviceInstanceIdW(set, ref info, id, (uint)id.Capacity, out _))
                    throw new Win32Exception(Marshal.GetLastWin32Error());
                var name = ReadText(set, ref info, 12) ?? ReadText(set, ref info, 0) ?? "Serial device";
                var port = ReadPort(set, ref info);
                string source = "Device registry";
                if (port is null)
                {
                    var match = NamePattern.Match(name);
                    if (!match.Success) continue;
                    port = match.Groups[1].Value;
                    source = "Friendly name hint";
                }
                if (!ComPattern.IsMatch(port)) continue;
                yield return new Raw(id.ToString(), port.ToUpperInvariant(), name,
                    ReadDate(set, ref info, 101), ReadDate(set, ref info, 102),
                    ReadDate(set, ref info, 100), ReadDate(set, ref info, 103), source, ReadHardware(set, ref info, id.ToString()));
            }
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
    }

    private static string? ReadPort(IntPtr set, ref DeviceInfo info)
    {
        var handle = SetupDiOpenDevRegKey(set, ref info, 1, 0, 1, 1);
        if (handle == Invalid || handle == IntPtr.Zero) return null;
        using var safe = new SafeRegistryHandle(handle, true);
        using var key = RegistryKey.FromHandle(safe);
        return key.GetValue("PortName") as string;
    }

    private static string? ReadText(IntPtr set, ref DeviceInfo info, uint property)
    {
        var buffer = new byte[4096];
        return SetupDiGetDeviceRegistryPropertyW(set, ref info, property, out var type, buffer, (uint)buffer.Length, out var size)
            && type == 1 && size <= buffer.Length
            ? Encoding.Unicode.GetString(buffer, 0, (int)size).TrimEnd('\0') : null;
    }

    private static HardwareMetadata ReadHardware(IntPtr set, ref DeviceInfo info, string id)
    {
        var bus = ReadPropertyString(set, ref info, BusFormat, 4);
        var key = new PropertyKey { Format = new Guid("8c7ed206-3f8a-4827-b3ab-ae9e1faefc6c"), Id = 2 };
        var bytes = new byte[16];
        string? container = null;
        if (SetupDiGetDevicePropertyW(set, ref info, ref key, out var type, bytes, 16, out var length, 0) &&
            type == 13 && length == 16 && new Guid(bytes) != Guid.Empty)
            container = new Guid(bytes).ToString();
        string? parentId = null;
        if (CM_Get_Parent(out var parent, info.DevInst, 0) == 0)
        {
            var buffer = new StringBuilder(1024);
            if (CM_Get_Device_IDW(parent, buffer, (uint)buffer.Capacity, 0) == 0) parentId = buffer.ToString();
        }
        string? serial = null;
        // USB instance suffix is a serial candidate only when Windows marks it globally unique and this is not an interface node.
        var segments = id.Split('\\');
        if (segments.Length == 3 && segments[0].Equals("USB", StringComparison.OrdinalIgnoreCase) &&
            segments[1].StartsWith("VID_", StringComparison.OrdinalIgnoreCase) &&
            !segments[1].Contains("&MI_", StringComparison.OrdinalIgnoreCase) &&
            (ReadDword(set,ref info,15).GetValueOrDefault() & 0x10) != 0 && !segments[2].Contains('&'))
            serial = segments[2];
        return new(ReadText(set,ref info,11), ReadMulti(set,ref info,1), bus, ReadText(set,ref info,7),
            container, ReadMulti(set,ref info,35), parentId, serial, ReadUsbProductName(info.DevInst, id));
    }
    // Interface nodes often have generic names; the owning USB device reports the product string.
    private static string? ReadUsbProductName(uint node, string id)
    {
        for (var depth = 0; depth < 8 && PeripheralTopology.IsUsbFunction(id); depth++)
        {
            if (CM_Get_Parent(out var parent, node, 0) != 0) return null;
            var parentId = new StringBuilder(1024);
            if (CM_Get_Device_IDW(parent, parentId, (uint)parentId.Capacity, 0) != 0) return null;
            node = parent;
            id = parentId.ToString();
            if (!PeripheralTopology.IsPhysicalUsbDevice(id)) continue;
            var key = new PropertyKey { Format = BusFormat, Id = 4 };
            var buffer = new byte[4096];
            var size = (uint)buffer.Length;
            return CM_Get_DevNode_PropertyW(node, ref key, out var type, buffer, ref size, 0) == 0 &&
                type == 18 && size <= buffer.Length && size % 2 == 0 ? Encoding.Unicode.GetString(buffer, 0, (int)size).TrimEnd('\0') : null;
        }
        return null;
    }
    private static string? ReadMulti(IntPtr set, ref DeviceInfo info, uint property)
    {
        var buffer = new byte[8192];
        return SetupDiGetDeviceRegistryPropertyW(set,ref info,property,out var type,buffer,(uint)buffer.Length,out var size) &&
            type == 7 && size <= buffer.Length && size % 2 == 0 ?
            string.Join(" | ",Encoding.Unicode.GetString(buffer,0,(int)size).Split('\0',StringSplitOptions.RemoveEmptyEntries)) : null;
    }
    private static string? ReadPropertyString(IntPtr set, ref DeviceInfo info, Guid format, uint pid)
    {
        var key = new PropertyKey { Format=format, Id=pid };
        var buffer = new byte[4096];
        return SetupDiGetDevicePropertyW(set,ref info,ref key,out var type,buffer,(uint)buffer.Length,out var size,0) &&
            type == 18 && size <= buffer.Length && size % 2 == 0 ? Encoding.Unicode.GetString(buffer,0,(int)size).TrimEnd('\0') : null;
    }
    [DllImport("cfgmgr32.dll", ExactSpelling=true, CharSet=CharSet.Unicode)]
    private static extern uint CM_Get_Device_IDW(uint devInst, StringBuilder buffer, uint length, uint flags);
    [DllImport("cfgmgr32.dll", ExactSpelling=true)]
    private static extern uint CM_Get_DevNode_PropertyW(uint devInst, ref PropertyKey key, out uint type, [Out] byte[] buffer, ref uint size, uint flags);

    // SPDRP_HARDWAREID is REG_MULTI_SZ. Read metadata only; never open HID input handles.
    private static bool IsHidKeyboard(IntPtr set, ref DeviceInfo info)
    {
        var buffer = new byte[8192];
        if (!SetupDiGetDeviceRegistryPropertyW(set, ref info, 1, out var type, buffer, (uint)buffer.Length, out var size)
            || type != 7 || size > buffer.Length || size % 2 != 0) return false;
        return Encoding.Unicode.GetString(buffer, 0, (int)size).Split('\0', StringSplitOptions.RemoveEmptyEntries)
            .Any(id => id.Equals("HID_DEVICE_SYSTEM_KEYBOARD", StringComparison.OrdinalIgnoreCase) ||
                       id.Equals("HID_DEVICE_UP:0001_U:0006", StringComparison.OrdinalIgnoreCase));
    }

    private static DateTimeOffset? ReadDate(IntPtr set, ref DeviceInfo info, uint pid)
    {
        var key = new PropertyKey { Format = DateFormat, Id = pid };
        var buffer = new byte[8];
        if (!SetupDiGetDevicePropertyW(set, ref info, ref key, out var type, buffer, 8, out var size, 0)
            || type != 0x10 || size != 8) return null;
        var ticks = BitConverter.ToInt64(buffer);
        if (ticks <= 0) return null;
        try { return new DateTimeOffset(DateTime.FromFileTimeUtc(ticks)); }
        catch (ArgumentOutOfRangeException) { return null; }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DeviceInfo { public uint Size; public Guid ClassGuid; public uint DevInst; public UIntPtr Reserved; }
    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyKey { public Guid Format; public uint Id; }

    [DllImport("setupapi.dll", ExactSpelling = true, SetLastError = true)]
    private static extern IntPtr SetupDiGetClassDevsW(ref Guid guid, IntPtr enumerator, IntPtr hwnd, uint flags);
    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiEnumDeviceInfo(IntPtr set, uint index, ref DeviceInfo data);
    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
    [DllImport("setupapi.dll", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetupDiGetDeviceInstanceIdW(IntPtr set, ref DeviceInfo data, StringBuilder id, uint size, out uint required);
    [DllImport("setupapi.dll", ExactSpelling = true, SetLastError = true)]
    private static extern IntPtr SetupDiOpenDevRegKey(IntPtr set, ref DeviceInfo data, uint scope, uint profile, uint keyType, uint access);
    [DllImport("setupapi.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool SetupDiGetDeviceRegistryPropertyW(IntPtr set, ref DeviceInfo data, uint property, out uint type, [Out] byte[] buffer, uint length, out uint required);
    [DllImport("setupapi.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool SetupDiGetDevicePropertyW(IntPtr set, ref DeviceInfo data, ref PropertyKey key, out uint type, [Out] byte[] buffer, uint size, out uint required, uint flags);
}
