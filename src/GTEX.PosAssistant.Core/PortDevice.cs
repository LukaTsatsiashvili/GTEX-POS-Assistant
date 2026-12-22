namespace GTEX.PosAssistant.Core;

public sealed record PortDevice(string Id, string Port, string Name, bool? Present,
    bool OsListed, DateTimeOffset? FirstInstall, DateTimeOffset? LastArrival,
    DateTimeOffset? LastInstall, DateTimeOffset? LastRemoval, string Source, HardwareMetadata? Hardware = null, DeviceIdentity? Identity = null)
{
    public IdentificationTarget Target => new(Id, Name, Port, Hardware);
    public string DisplayName => Identity?.Name ?? Name;
    public string Status => Present switch { true => "Connected", false => "Disconnected", _ => "OS listed / unmapped" };
    public string FirstInstallText => Format(FirstInstall);
    public string LastArrivalText => Format(LastArrival);
    public string LastInstallText => Format(LastInstall);
    public string LastRemovalText => Format(LastRemoval);
    private static string Format(DateTimeOffset? value) => value?.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss") ?? "Unknown";
}

public enum PortFilter { Connected, TodayInstalled, TodayArrived, All, Disconnected, InstalledRange, ArrivedRange }
public enum PortSort { FirstInstall, LastArrival, Port, Name, FirstInstallOldest, LastArrivalOldest }

public static class PortQuery
{
    public static PortDevice[] Apply(IEnumerable<PortDevice> devices, PortFilter filter,
        PortSort sort, string? search, DateOnly today, TimeZoneInfo zone, PortDateRange? range = null)
    {
        bool IsToday(DateTimeOffset? date) => date.HasValue &&
            DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(date.Value, zone).DateTime) == today;
        var rows = devices.Where(d => filter switch {
            PortFilter.Connected => d.Present == true || (d.Present is null && d.OsListed),
            PortFilter.TodayInstalled => IsToday(d.FirstInstall),
            PortFilter.TodayArrived => IsToday(d.LastArrival),
            PortFilter.Disconnected => d.Present == false,
            PortFilter.InstalledRange => range is not null && range.Contains(d.FirstInstall, zone),
            PortFilter.ArrivedRange => range is not null && range.Contains(d.LastArrival, zone),
            _ => true
        });
        if (!string.IsNullOrWhiteSpace(search))
            rows = rows.Where(d => d.Port.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) ||
                d.Name.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) || d.DisplayName.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) ||
                (d.Identity?.Label.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) ?? false) ||
                (d.Hardware?.UsbIdentity(d.Id)?.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) ?? false));
        static long Number(PortDevice d) => long.TryParse(d.Port.AsSpan(3), out var n) ? n : long.MaxValue;
        var ordered = sort switch {
            PortSort.FirstInstall => rows.OrderByDescending(d => d.FirstInstall).ThenBy(Number),
            PortSort.LastArrival => rows.OrderByDescending(d => d.LastArrival).ThenBy(Number),
            PortSort.FirstInstallOldest => rows.OrderBy(d => !d.FirstInstall.HasValue).ThenBy(d => d.FirstInstall).ThenBy(Number),
            PortSort.LastArrivalOldest => rows.OrderBy(d => !d.LastArrival.HasValue).ThenBy(d => d.LastArrival).ThenBy(Number),
            PortSort.Name => rows.OrderBy(d => d.DisplayName, StringComparer.OrdinalIgnoreCase).ThenBy(Number),
            _ => rows.OrderBy(Number).ThenBy(d => d.Port, StringComparer.OrdinalIgnoreCase)
        };
        return ordered.ThenBy(d => d.Id, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public static string[] Changes(IEnumerable<PortDevice> previous, IEnumerable<PortDevice> current)
    {
        static Dictionary<string, PortDevice> Present(IEnumerable<PortDevice> rows) => rows
            .Where(d => d.Present == true).ToDictionary(d => d.Id + "|" + d.Port, StringComparer.OrdinalIgnoreCase);
        var before = Present(previous);
        var after = Present(current);
        return after.Where(p => !before.ContainsKey(p.Key)).Select(p => $"Connected: {p.Value.Port} — {p.Value.Name}")
            .Concat(before.Where(p => !after.ContainsKey(p.Key)).Select(p => $"Disconnected: {p.Value.Port} — {p.Value.Name}")).ToArray();
    }
}
