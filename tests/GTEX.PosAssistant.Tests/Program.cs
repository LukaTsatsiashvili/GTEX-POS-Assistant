using GTEX.PosAssistant.Core;

var today = new DateOnly(2026, 12, 18);
var time = new DateTimeOffset(2026, 12, 18, 0, 30, 0, TimeSpan.Zero);
var old = time.AddDays(-1);
var a = new PortDevice("a", "COM10", "USB Serial", true, true, time, time, null, null, "registry");
var b = new PortDevice("b", "COM2", "Scanner", false, false, old, time, null, null, "registry");
var c = new PortDevice("c", "COM3", "Unknown", null, true, null, null, null, null, "OS registry");
PortDevice[] rows = [a,b,c];
PortDevice[] Query(PortFilter filter, PortSort sort = PortSort.Port, string? search = null) =>
    PortQuery.Apply(rows, filter, sort, search, today, TimeZoneInfo.Utc);
void Check(bool result, string name)
{
    if (!result) throw new Exception("FAIL: " + name);
    Console.WriteLine("PASS: " + name);
}
Check(Query(PortFilter.All).Select(d => d.Port).SequenceEqual(new[]{"COM2","COM3","COM10"}), "numeric port sort");
Check(Query(PortFilter.Connected).SequenceEqual(new[]{c,a}), "connected includes explicitly unmapped OS port");
Check(Query(PortFilter.Disconnected).SequenceEqual(new[]{b}), "offline filter");
Check(Query(PortFilter.TodayInstalled).SequenceEqual(new[]{a}), "first installation day");
Check(Query(PortFilter.TodayArrived).SequenceEqual(new[]{b,a}), "arrival day separate from installation");
Check(Query(PortFilter.All, PortSort.FirstInstall).SequenceEqual(new[]{a,b,c}), "unknown dates last");
Check(Query(PortFilter.All, search:"scanner").SequenceEqual(new[]{b}), "case-insensitive search");
Check(PortQuery.Changes(new[]{a}, new[]{a,b}).Length == 0, "offline history not a connection event");
Check(PortQuery.Changes(new[]{a}, new[]{a with { Present=false }}).Single().StartsWith("Disconnected"), "removal event");
Check(PortQuery.Changes(Array.Empty<PortDevice>(), new[]{a}).Single().StartsWith("Connected"), "addition event");
var zone = TimeZoneInfo.CreateCustomTimeZone("test", TimeSpan.FromHours(-4), "test", "test");
Check(PortQuery.Apply(rows, PortFilter.TodayInstalled, PortSort.Port, null, today, zone).Length == 0, "local date boundary");
Console.WriteLine("11 checks passed.");
