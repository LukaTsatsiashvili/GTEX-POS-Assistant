namespace GTEX.PosAssistant.Core;

public sealed record DiagnosticDevice(string Id, string Name, string DeviceClass, string? Port, uint? ProblemCode, DateTimeOffset? LastArrival)
{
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
        : Port is null
            ? "This node may use USB/HID or be part of a composite device. A COM port is not necessarily required."
            : "COM mapping found; this does not test communication with the peripheral.";

    public static bool IsCandidate(string id, string deviceClass) =>
        id.StartsWith("USB", StringComparison.OrdinalIgnoreCase) ||
        id.StartsWith("HID", StringComparison.OrdinalIgnoreCase) ||
        id.StartsWith("FTDIBUS", StringComparison.OrdinalIgnoreCase) ||
        new[] { "Ports", "Modem", "Printer", "PrintQueue" }.Contains(deviceClass, StringComparer.OrdinalIgnoreCase);

    public static DiagnosticDevice[] Query(IEnumerable<DiagnosticDevice> rows, bool issuesOnly, string? search)
    {
        var query = rows.Where(d => (!issuesOnly || d.HasProblem) &&
            (string.IsNullOrWhiteSpace(search) || d.Name.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) ||
             d.DeviceClass.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) ||
             (d.Port?.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) ?? false)));
        return query.OrderByDescending(d => d.HasProblem).ThenByDescending(d => d.LastArrival)
            .ThenBy(d => d.Name, StringComparer.OrdinalIgnoreCase).ThenBy(d => d.Id, StringComparer.OrdinalIgnoreCase).ToArray();
    }
}
