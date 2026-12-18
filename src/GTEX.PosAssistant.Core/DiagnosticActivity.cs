namespace GTEX.PosAssistant.Core;

// Session-only comparison of observed PnP nodes. Multiple nodes may belong to one physical device.
public sealed record DiagnosticChange(string Id, string Text, bool Highlight);
public sealed class DiagnosticActivity
{
    private readonly Dictionary<string, DateTimeOffset> _recent = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DateTimeOffset> _observed = new(StringComparer.OrdinalIgnoreCase);
    public DateTimeOffset? ObservedAt(string id) => _observed.TryGetValue(id, out var value) ? value : null;
    public DiagnosticChange[] Observe(IEnumerable<DiagnosticDevice> previous, IEnumerable<DiagnosticDevice> current, DateTimeOffset now)
    {
        var before = previous.ToDictionary(d => d.Id, StringComparer.OrdinalIgnoreCase);
        var after = current.ToDictionary(d => d.Id, StringComparer.OrdinalIgnoreCase);
        foreach (var key in _observed.Keys.Where(k => !after.ContainsKey(k)).ToArray()) _observed.Remove(key);
        foreach (var key in _recent.Keys.Where(k => !after.ContainsKey(k) || _recent[k] <= now).ToArray()) _recent.Remove(key);
        var changes = new List<DiagnosticChange>();
        foreach (var device in after.Values)
        {
            string? reason = null;
            if (!before.TryGetValue(device.Id, out var old)) reason = "Detected";
            else if (old.InterfaceLabel != device.InterfaceLabel || !string.Equals(old.Port, device.Port, StringComparison.OrdinalIgnoreCase))
                reason = "Interface changed";
            else if (old.LastArrival.HasValue && device.LastArrival.HasValue && device.LastArrival.Value > old.LastArrival.Value)
                reason = "New arrival reported";
            if (reason is null) continue;
            _recent[device.Id] = now.AddSeconds(12);
            _observed[device.Id] = now;
            changes.Add(new(device.Id, $"{reason}: {device.Name} — {device.InterfaceLabel}", true));
        }
        foreach (var device in before.Values.Where(d => !after.ContainsKey(d.Id)))
            changes.Add(new(device.Id, $"Removed: {device.Name} — {device.InterfaceLabel}", false));
        return changes.ToArray();
    }
    public bool IsRecent(string id, DateTimeOffset now) => _recent.TryGetValue(id, out var expires) && now < expires;
    public void Clear() { _recent.Clear(); _observed.Clear(); }
}
