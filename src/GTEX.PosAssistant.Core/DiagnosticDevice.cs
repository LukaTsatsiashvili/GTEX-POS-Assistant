namespace GTEX.PosAssistant.Core;

public enum DiagnosticSort { LastArrivalNewest, LastArrivalOldest, Name, IssuesFirst, FirstInstallNewest, FirstInstallOldest }

public sealed record DiagnosticDevice(string Id, string Name, string DeviceClass, string? Port, uint? ProblemCode, DateTimeOffset? LastArrival, DateTimeOffset? FirstInstall = null, bool HidKeyboard = false, PeripheralConnection? Connection = null, HardwareMetadata? Hardware = null, DeviceIdentity? Identity = null)
{
    public IdentificationTarget Target => new(Id, Name, Port, Hardware);
    public string DisplayName => Identity?.Name ?? Name;
    public string InterfaceLabel => Port?.StartsWith("LPT", StringComparison.OrdinalIgnoreCase) == true ? "LPT / Parallel" : Port is not null ? "COM / Serial" :
        HidKeyboard || (DeviceClass.Equals("Keyboard", StringComparison.OrdinalIgnoreCase) && Id.StartsWith("HID", StringComparison.OrdinalIgnoreCase)) ? "HID Keyboard" :
        DeviceClass.Equals("Keyboard", StringComparison.OrdinalIgnoreCase) ? "Keyboard input" :
        DeviceClass.Equals("Mouse", StringComparison.OrdinalIgnoreCase) ? "Mouse / pointing device" :
        DeviceClass.Equals("DiskDrive", StringComparison.OrdinalIgnoreCase) || Id.StartsWith("USBSTOR", StringComparison.OrdinalIgnoreCase) ? "Storage" :
        DeviceClass.Equals("Monitor", StringComparison.OrdinalIgnoreCase) ? "Display" :
        DeviceClass.Equals("MEDIA", StringComparison.OrdinalIgnoreCase) || DeviceClass.Equals("AudioEndpoint", StringComparison.OrdinalIgnoreCase) ? "Audio / media" :
        DeviceClass.Equals("Net", StringComparison.OrdinalIgnoreCase) ? "Network adapter" :
        DeviceClass.Equals("Camera", StringComparison.OrdinalIgnoreCase) || DeviceClass.Equals("Image", StringComparison.OrdinalIgnoreCase) ? "Camera / imaging" :
        DeviceClass.Equals("WPD", StringComparison.OrdinalIgnoreCase) ? "Portable device" :
        Id.StartsWith("HID", StringComparison.OrdinalIgnoreCase) || DeviceClass.Equals("HIDClass", StringComparison.OrdinalIgnoreCase) ? "HID" :
        DeviceClass.Equals("Ports", StringComparison.OrdinalIgnoreCase) || DeviceClass.Equals("Modem", StringComparison.OrdinalIgnoreCase) || Id.StartsWith("FTDIBUS", StringComparison.OrdinalIgnoreCase) ? "Serial / COM not mapped" :
        DeviceClass.Equals("Printer", StringComparison.OrdinalIgnoreCase) || DeviceClass.Equals("PrintQueue", StringComparison.OrdinalIgnoreCase) ? "Printer" :
        Id.StartsWith("USB", StringComparison.OrdinalIgnoreCase) ? "USB" : "Other / unknown";
    public string? UsbIdentity
    {
        get
        {
            var match = System.Text.RegularExpressions.Regex.Match(Id, @"VID_([0-9A-F]{4})&PID_([0-9A-F]{4})", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            return match.Success ? $"VID_{match.Groups[1].Value.ToUpperInvariant()} / PID_{match.Groups[2].Value.ToUpperInvariant()}" : null;
        }
    }
    public bool HasProblem => ProblemCode is > 0;
    public string Mapping => Port is null ? "No COM mapped to this node" : Port;
    public string Status => ProblemCode switch
    {
        null => "Windows status unavailable",
        0 => "No reported PnP problem",
        28 => "Code 28 — Driver not installed",
        10 => "Code 10 — Device cannot start",
        22 => "Code 22 — Device disabled",
        43 => "Code 43 — Windows stopped the device",
        _ => $"Windows problem code {ProblemCode}"
    };
    public string Guidance => HasProblem
        ? "Check this device in Device Manager and use the manufacturer-supported driver or connection mode."
        : InterfaceLabel == "HID Keyboard"
            ? "Windows reports a keyboard interface. A barcode scanner in keyboard mode can type without a COM port."
            : Port is null
            ? "A COM port is not required for every peripheral. Windows connection metadata does not test device functionality."
            : "COM mapping found; this does not test communication with the peripheral.";

    public static bool IsCandidate(string id, string deviceClass) =>
        id.StartsWith("USB", StringComparison.OrdinalIgnoreCase) ||
        id.StartsWith("HID", StringComparison.OrdinalIgnoreCase) ||
        id.StartsWith("FTDIBUS", StringComparison.OrdinalIgnoreCase) ||
        new[] { "Ports", "Modem", "Printer", "PrintQueue", "Keyboard", "HIDClass" }.Contains(deviceClass, StringComparer.OrdinalIgnoreCase);

    public static DiagnosticDevice[] Query(IEnumerable<DiagnosticDevice> rows, bool issuesOnly, string? search, DiagnosticSort sort = DiagnosticSort.IssuesFirst)
    {
        var query = rows.Where(d => (!issuesOnly || d.HasProblem) &&
            (string.IsNullOrWhiteSpace(search) || d.Name.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) ||
             d.DisplayName.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) ||
             (d.Identity?.Label.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) ?? false) ||
             d.DeviceClass.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) ||
             d.InterfaceLabel.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) ||
             (d.Connection?.Text.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) ?? false) ||
             (d.UsbIdentity?.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) ?? false) ||
             (d.Port?.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) ?? false)));
        var ordered = sort switch
        {
            DiagnosticSort.LastArrivalNewest => query.OrderByDescending(d => d.LastArrival),
            DiagnosticSort.LastArrivalOldest => query.OrderBy(d => !d.LastArrival.HasValue).ThenBy(d => d.LastArrival),
            DiagnosticSort.Name => query.OrderBy(d => d.DisplayName, StringComparer.OrdinalIgnoreCase),
            DiagnosticSort.FirstInstallNewest => query.OrderByDescending(d => d.FirstInstall),
            DiagnosticSort.FirstInstallOldest => query.OrderBy(d => !d.FirstInstall.HasValue).ThenBy(d => d.FirstInstall),
            _ => query.OrderByDescending(d => d.HasProblem).ThenByDescending(d => d.LastArrival)
        };
        return ordered.ThenBy(d => d.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(d => d.Id, StringComparer.OrdinalIgnoreCase).ToArray();
    }
}
