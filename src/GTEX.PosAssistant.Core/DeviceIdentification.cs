using System.Text.Json;
using System.Text.RegularExpressions;

namespace GTEX.PosAssistant.Core;

public enum DeviceKind { Unknown, FiscalRegister, ThermalPrinter, BarcodeScanner, PaymentTerminal, CashDrawer, Scale, CustomerDisplay, Keyboard, Mouse, Printer, SerialAdapter, Storage, Display, Camera, Audio, Network, Other }
public enum IdentificationStatus { Unknown, Suggested, Identified, Confirmed }

public sealed record HardwareMetadata(string? Manufacturer = null, string? HardwareIds = null,
    string? BusDescription = null, string? DeviceClass = null, string? ContainerId = null,
    string? LocationPaths = null, string? ParentId = null, string? SerialNumber = null)
{
    public string Details => $"Manufacturer: {Manufacturer ?? "Unknown"}\nBus description: {BusDescription ?? "Unknown"}\nClass: {DeviceClass ?? "Unknown"}\nHardware IDs: {HardwareIds ?? "Unknown"}\nContainer: {ContainerId ?? "Unknown"}\nLocation: {LocationPaths ?? "Unknown"}\nParent: {ParentId ?? "Unknown"}\nUSB serial: {SerialNumber ?? "Unknown"}";
    public string? UsbIdentity(string id)
    {
        var match = Regex.Match(id + " " + HardwareIds + " " + ParentId, @"VID_([0-9A-F]{4})&PID_([0-9A-F]{4})", RegexOptions.IgnoreCase);
        return match.Success ? match.Value.ToUpperInvariant() : null;
    }
}
public sealed record DeviceIdentity(DeviceKind Kind, IdentificationStatus Status, string Name, string Evidence)
{
    public string Label => $"{Status} — {DeviceIdentification.Label(Kind)}";
}
public sealed record IdentificationTarget(string Id, string Name, string? Port, HardwareMetadata? Hardware)
{
    public string Display => $"{Port ?? "No COM"} — {Name} [{Id}]";
}
public sealed record DeviceRule(string Key, DeviceKind Kind, string Name, bool Model);
public static class DeviceIdentification
{
    public static string Label(DeviceKind kind) => kind switch
    {
        DeviceKind.FiscalRegister => "Fiscal cash register", DeviceKind.ThermalPrinter => "Thermal printer",
        DeviceKind.BarcodeScanner => "Barcode scanner", DeviceKind.PaymentTerminal => "Payment terminal",
        DeviceKind.CashDrawer => "Cash drawer", DeviceKind.CustomerDisplay => "Customer display",
        DeviceKind.SerialAdapter => "USB / serial adapter", DeviceKind.Unknown => "Unknown device",
        _ => kind.ToString()
    };
    private static bool Has(string value, string pattern) => Regex.IsMatch(value, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static DeviceKind ExplicitKind(string text)
    {
        if (Has(text, @"\b(fiscal (printer|register|device)|cash register)\b")) return DeviceKind.FiscalRegister;
        if (Has(text, @"\b(thermal|receipt|pos) printer\b|\bEPSON TM[- ]|\bStar TSP")) return DeviceKind.ThermalPrinter;
        if (Has(text, @"\b(barcode|bar code) (scanner|reader)\b")) return DeviceKind.BarcodeScanner;
        if (Has(text, @"\b(payment|banking|eftpos|pin pad|pinpad) terminal\b|\bPIN[ -]?PAD\b")) return DeviceKind.PaymentTerminal;
        if (Has(text, @"\bcash drawer\b")) return DeviceKind.CashDrawer;
        if (Has(text, @"\b(weighing scale|electronic scale|pos scale)\b")) return DeviceKind.Scale;
        if (Has(text, @"\b(customer|pole) display\b")) return DeviceKind.CustomerDisplay;
        return DeviceKind.Unknown;
    }
    public static DeviceIdentity Infer(IdentificationTarget target)
    {
        var h = target.Hardware;
        var description = h?.BusDescription ?? "";
        var raw = target.Name + " " + description;
        var cls = h?.DeviceClass ?? "";
        var explicitKind = ExplicitKind(raw);
        if (explicitKind != DeviceKind.Unknown)
            return new(explicitKind, IdentificationStatus.Suggested, Label(explicitKind), "Windows name or bus description; verify the physical device.");
        if (Has(raw + " " + h?.HardwareIds, @"\b(FTDI|CH340|CH341|CP210[0-9X]?|PL2303|USB[- ]to[- ]serial|USB Serial (Port|Device))\b"))
            return new(DeviceKind.SerialAdapter, IdentificationStatus.Suggested, Label(DeviceKind.SerialAdapter), "Serial interface only; the connected POS equipment is unknown.");
        var kind = cls.ToUpperInvariant() switch
        {
            "MOUSE" => DeviceKind.Mouse, "PRINTER" or "PRINTQUEUE" => DeviceKind.Printer,
            "DISKDRIVE" => DeviceKind.Storage, "MONITOR" => DeviceKind.Display,
            "CAMERA" or "IMAGE" => DeviceKind.Camera, "MEDIA" or "AUDIOENDPOINT" => DeviceKind.Audio,
            "NET" => DeviceKind.Network, _ => DeviceKind.Unknown
        };
        if (kind != DeviceKind.Unknown)
            return new(kind, IdentificationStatus.Identified, Label(kind), "Windows device class; not a verified POS model.");
        if (cls.Equals("Keyboard", StringComparison.OrdinalIgnoreCase) || Has(raw, @"\bHID Keyboard\b"))
            return new(DeviceKind.Unknown, IdentificationStatus.Unknown, "Keyboard interface / unknown device", "Could be a keyboard or a scanner in keyboard mode.");
        return new(DeviceKind.Unknown, IdentificationStatus.Unknown, Label(DeviceKind.Unknown), "No reliable evidence; use Identify device.");
    }
    // A portable model rule must describe actual equipment, not a shared USB bridge or a generic name.
    public static string? ModelKey(IdentificationTarget t)
    {
        var h = t.Hardware;
        var bus = h?.BusDescription?.Trim();
        var usb = h?.UsbIdentity(t.Id);
        if (string.IsNullOrWhiteSpace(bus) || usb is null || ExplicitKind(bus) == DeviceKind.Unknown ||
            Has(bus, @"adapter|converter|USB Serial|FTDI|CH340|CP210|PL2303")) return null;
        return "model:" + usb + "|" + bus.ToUpperInvariant();
    }
    public static string InstanceKey(string machine, string id) => "instance:" + machine + "|" + id;
}
public sealed class DeviceCatalog
{
    private readonly Dictionary<string, DeviceRule> _rules = new(StringComparer.OrdinalIgnoreCase);
    public string Path { get; }
    public string Machine { get; }
    public string? Error { get; private set; }
    public static string DefaultPath
    {
        get
        {
            var portable = System.IO.Path.Combine(AppContext.BaseDirectory, "devices.json");
            return File.Exists(portable) ? portable : System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GTEX", "POS Assistant", "devices.json");
        }
    }
    public DeviceCatalog(string path, string? machine = null)
    {
        Path = path; Machine = machine ?? Environment.MachineName;
        try
        {
            if (!File.Exists(path)) return;
            foreach (var rule in JsonSerializer.Deserialize<DeviceRule[]>(File.ReadAllText(path)) ?? [])
                if (rule is not null && !string.IsNullOrWhiteSpace(rule.Key) && !string.IsNullOrWhiteSpace(rule.Name) &&
                    Enum.IsDefined(rule.Kind) && rule.Kind != DeviceKind.Unknown &&
                    rule.Key.StartsWith(rule.Model ? "model:" : "instance:", StringComparison.OrdinalIgnoreCase))
                    _rules[rule.Key] = rule;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        { Error = "Device catalog could not be read; existing file will not be overwritten."; }
    }
    public DeviceIdentity Resolve(IdentificationTarget t)
    {
        if (_rules.TryGetValue(DeviceIdentification.InstanceKey(Machine,t.Id), out var instance))
            return new(instance.Kind, IdentificationStatus.Confirmed, instance.Name, "User-confirmed Windows instance on this PC; reverify if equipment changes.");
        if (DeviceIdentification.ModelKey(t) is { } key && _rules.TryGetValue(key, out var model))
            return new(model.Kind, IdentificationStatus.Suggested, model.Name, "Matches a saved model rule; verify this physical unit.");
        return DeviceIdentification.Infer(t);
    }
    public bool Save(IdentificationTarget t, DeviceKind kind, string name, bool model, out string? error)
    {
        error = Error;
        if (error is not null) return false;
        if (t.Id.StartsWith("os:", StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(t.Id) ||
            !Enum.IsDefined(kind) || kind == DeviceKind.Unknown || string.IsNullOrWhiteSpace(name) || name.Trim().Length > 120)
        { error = "Select a mapped device, category and name (1–120 characters)."; return false; }
        var modelKey = DeviceIdentification.ModelKey(t);
        if (model && modelKey is null) { error = "This device has no safe model fingerprint."; return false; }
        var copy = new Dictionary<string, DeviceRule>(_rules, StringComparer.OrdinalIgnoreCase);
        var key = DeviceIdentification.InstanceKey(Machine,t.Id);
        copy[key] = new(key,kind,name.Trim(),false);
        if (model && modelKey is not null) copy[modelKey] = new(modelKey,kind,DeviceIdentification.Label(kind),true);
        return Write(copy,out error);
    }
    public bool Forget(IdentificationTarget t, out string? error)
    {
        error = Error;
        if (error is not null) return false;
        var copy = new Dictionary<string, DeviceRule>(_rules,StringComparer.OrdinalIgnoreCase);
        copy.Remove(DeviceIdentification.InstanceKey(Machine,t.Id));
        if (DeviceIdentification.ModelKey(t) is { } model) copy.Remove(model);
        return Write(copy,out error);
    }
    private bool Write(Dictionary<string,DeviceRule> copy,out string? error)
    {
        error = null;
        var temp = Path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(Path))!);
            File.WriteAllText(temp,JsonSerializer.Serialize(copy.Values.ToArray(),new JsonSerializerOptions { WriteIndented=true }));
            File.Move(temp,Path,true);
            _rules.Clear(); foreach(var pair in copy) _rules[pair.Key]=pair.Value;
            return true;
        }
        catch (Exception ex) when(ex is IOException or UnauthorizedAccessException or NotSupportedException)
        { error = "Device catalog could not be saved: " + ex.Message; return false; }
        finally { try { File.Delete(temp); } catch(IOException) {} catch(UnauthorizedAccessException) {} }
    }
}
public static class GuidedIdentification
{
    public static IdentificationTarget[] Removed(IEnumerable<IdentificationTarget> baseline, IEnumerable<IdentificationTarget> current)
    {
        var ids = current.Select(x=>x.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return baseline.Where(x=>!ids.Contains(x.Id)).ToArray();
    }
    public static IdentificationTarget[] Returned(IEnumerable<IdentificationTarget> removed, IEnumerable<IdentificationTarget> current)
    {
        var ids = removed.Select(x=>x.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return current.Where(x=>ids.Contains(x.Id)).ToArray();
    }
}
