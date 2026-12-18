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
Check(PortDateRange.TryParse("17.12.2026", "18.12.2026", out var range, out _), "valid date range");
Check(PortQuery.Apply(rows, PortFilter.InstalledRange, PortSort.Port, null, today, TimeZoneInfo.Utc, range).SequenceEqual(new[]{b,a}), "inclusive first install range");
Check(PortQuery.Apply(rows, PortFilter.ArrivedRange, PortSort.Port, null, today, TimeZoneInfo.Utc, new(today,today)).SequenceEqual(new[]{b,a}), "arrival range independent");
Check(PortDateRange.TryParse("", "17.12.2026", out var until, out _) && until!.Contains(old,TimeZoneInfo.Utc) && !until.Contains(time,TimeZoneInfo.Utc), "open end range");
Check(PortDateRange.TryParse("18.12.2026", "", out var since, out _) && since!.Contains(time,TimeZoneInfo.Utc) && !since.Contains(old,TimeZoneInfo.Utc), "open start range");
Check(!PortDateRange.TryParse("19.12.2026","18.12.2026",out _,out _), "inverted range rejected");
Check(!PortDateRange.TryParse("31.02.2026","",out _,out _) && !PortDateRange.TryParse("","",out _,out _), "invalid and empty range rejected");
Check(!range!.Contains(null,TimeZoneInfo.Utc) && !new PortDateRange(today,today).Contains(time,zone), "unknown and local boundary");
Check(Query(PortFilter.All, PortSort.FirstInstallOldest).SequenceEqual(new[]{b,a,c}), "oldest first with unknown last");
var d1 = new DiagnosticDevice("usb", "USB serial", "Ports", "COM10", 0, time);
var d2 = new DiagnosticDevice("hid", "Scanner", "HIDClass", null, 0, time);
var d3 = new DiagnosticDevice("bad", "Unknown USB", "USB", null, 28, null);
var d4 = new DiagnosticDevice("unknown", "Printer", "Printer", null, null, null);
Check(!d2.HasProblem && d2.Port is null && !d4.HasProblem && d3.HasProblem, "no COM and unknown status are not driver faults");
Check(DiagnosticDevice.Query(new[]{d1,d2,d3,d4},true,null).SequenceEqual(new[]{d3}), "diagnostic problem filter");
Check(DiagnosticDevice.Query(new[]{d1,d2,d3,d4},false,"com10").SequenceEqual(new[]{d1}), "diagnostic COM search");
Check(DiagnosticDevice.IsCandidate(@"USB\VID_X","Unknown") && DiagnosticDevice.IsCandidate("ROOT","Printer") && !DiagnosticDevice.IsCandidate("ACPI","System"), "diagnostic scope");
var recent = d1 with { FirstInstall = time, LastArrival = time };
var older = d2 with { FirstInstall = old, LastArrival = old };
var fault = d3 with { FirstInstall = null, LastArrival = null };
DiagnosticDevice[] diagnosticRows = [fault, older, recent];
Check(DiagnosticDevice.Query(diagnosticRows, false, null, DiagnosticSort.LastArrivalNewest).SequenceEqual(new[]{recent,older,fault}), "diagnostics latest arrival first");
Check(DiagnosticDevice.Query(diagnosticRows, false, null, DiagnosticSort.LastArrivalOldest).SequenceEqual(new[]{older,recent,fault}), "diagnostics oldest arrival, unknown last");
Check(DiagnosticDevice.Query(diagnosticRows, false, null, DiagnosticSort.Name).SequenceEqual(new[]{older,fault,recent}), "diagnostics name ordering");
Check(DiagnosticDevice.Query(diagnosticRows, false, null, DiagnosticSort.IssuesFirst).First() == fault, "diagnostics issues first");
Check(DiagnosticDevice.Query(diagnosticRows, false, null, DiagnosticSort.FirstInstallNewest).SequenceEqual(new[]{recent,older,fault}), "diagnostics latest first install");
Check(DiagnosticDevice.Query(diagnosticRows, false, null, DiagnosticSort.FirstInstallOldest).SequenceEqual(new[]{older,recent,fault}), "diagnostics oldest first install");
Check(DiagnosticDevice.Query(diagnosticRows, true, "USB", DiagnosticSort.LastArrivalNewest).SequenceEqual(new[]{fault}), "diagnostic filters compose with sorting");
var tracker = new RecentConnections();
tracker.Observe(new[]{a}, new[]{a,c}, time);
Check(!tracker.IsRecent(a,time) && !tracker.IsRecent(c,time), "existing and unmapped ports not recent");
tracker.Observe(new[]{b}, new[]{b with { Present=true }}, time);
Check(tracker.IsRecent(b with { Present=true },time.AddSeconds(11)), "new confirmed port highlight");
Check(!tracker.IsRecent(b with { Present=true },time.AddSeconds(12)), "highlight expires");
tracker.Observe(new[]{b with { Present=true }}, new[]{b}, time.AddSeconds(2));
Check(!tracker.IsRecent(b with { Present=true },time.AddSeconds(3)), "removal clears highlight");
tracker.Observe(new[]{b}, new[]{b with { Present=true }}, time.AddSeconds(4));
Check(tracker.IsRecent(b with { Present=true },time.AddSeconds(5)), "reconnect highlights again");
tracker.Clear();
Check(!tracker.IsRecent(b with { Present=true },time.AddSeconds(5)), "clear highlight");
var prefs = new UserPreferences { Filter=PortFilter.ArrivedRange, FromDate="18.12.2026", Sort=PortSort.LastArrivalOldest, AutoRefresh=false, Maximized=true, DiagnosticsSort=DiagnosticSort.Name };
var directory = Path.Combine(Path.GetTempPath(), "gtex-tests-" + Guid.NewGuid().ToString("N"));
try
{
    var path = Path.Combine(directory, "settings.json");
    Check(PreferencesStore.Load(path,out _) == new UserPreferences(), "missing settings defaults");
    Check(PreferencesStore.Save(path,prefs,out _), "save preferences");
    Check(PreferencesStore.Load(path,out _) == prefs, "preferences round trip");
    File.WriteAllText(path,"invalid json");
    Check(PreferencesStore.Load(path,out var err) == new UserPreferences() && err is not null, "malformed settings defaults");
    var invalid = new UserPreferences { Filter=(PortFilter)999, Sort=(PortSort)999, DiagnosticsSort=(DiagnosticSort)999, Width=-10, Height=double.NaN };
    var normalized = invalid.Normalize();
    Check(normalized.Filter == PortFilter.Connected && normalized.Sort == PortSort.FirstInstall && normalized.DiagnosticsSort == DiagnosticSort.LastArrivalNewest && normalized.Width == 780 && normalized.Height == 720, "invalid preferences normalized");
    Check(new UserPreferences { Filter=PortFilter.InstalledRange, FromDate="bad" }.Normalize().Filter == PortFilter.Connected, "invalid saved date range reset");
}
finally { if (Directory.Exists(directory)) Directory.Delete(directory,true); }
Console.WriteLine("43 checks passed.");
