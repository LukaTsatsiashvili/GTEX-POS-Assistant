namespace GTEX.PosAssistant.Core;

// Only confirmed present device instances can be highlighted, not registry-only ports.
public sealed class RecentConnections
{
    private readonly Dictionary<string, DateTimeOffset> _expires = new(StringComparer.OrdinalIgnoreCase);
    private static string Key(PortDevice device) => device.Id + "|" + device.Port;
    public void Observe(IEnumerable<PortDevice> previous, IEnumerable<PortDevice> current, DateTimeOffset now)
    {
        var before = previous.Where(d => d.Present == true).Select(Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var present = current.Where(d => d.Present == true).Select(Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var key in _expires.Keys.Where(k => !present.Contains(k) || _expires[k] <= now).ToArray()) _expires.Remove(key);
        foreach (var key in present.Where(k => !before.Contains(k))) _expires[key] = now.AddSeconds(12);
    }
    public bool IsRecent(PortDevice device, DateTimeOffset now) =>
        device.Present == true && _expires.TryGetValue(Key(device), out var expiry) && now < expiry;
    public void Clear() => _expires.Clear();
}
