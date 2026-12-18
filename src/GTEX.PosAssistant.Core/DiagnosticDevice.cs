namespace GTEX.PosAssistant.Core;

public enum DiagnosticSort { LastArrivalNewest, LastArrivalOldest, Name, IssuesFirst, FirstInstallNewest, FirstInstallOldest }

public sealed record DiagnosticDevice(string Id, string Name, string DeviceClass, string? Port, uint? ProblemCode, DateTimeOffset? LastArrival, DateTimeOffset? FirstInstall = null)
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

    public static DiagnosticDevice[] Query(IEnumerable<DiagnosticDevice> rows, bool issuesOnly, string? search, DiagnosticSort sort = DiagnosticSort.IssuesFirst)
    {
        var query = rows.Where(d => (!issuesOnly || d.HasProblem) &&
            (string.IsNullOrWhiteSpace(search) || d.Name.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) ||
             d.DeviceClass.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) ||
             (d.Port?.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) ?? false)));
        var ordered = sort switch
        {
            DiagnosticSort.LastArrivalNewest => query.OrderByDescending(d => d.LastArrival),
            DiagnosticSort.LastArrivalOldest => query.OrderBy(d => !d.LastArrival.HasValue).ThenBy(d => d.LastArrival),
            DiagnosticSort.Name => query.OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase),
            DiagnosticSort.FirstInstallNewest => query.OrderByDescending(d => d.FirstInstall),
            DiagnosticSort.FirstInstallOldest => query.OrderBy(d => !d.FirstInstall.HasValue).ThenBy(d => d.FirstInstall),
            _ => query.OrderByDescending(d => d.HasProblem).ThenByDescending(d => d.LastArrival)
        };
        return ordered.ThenBy(d => d.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(d => d.Id, StringComparer.OrdinalIgnoreCase).ToArray();
    }
}
