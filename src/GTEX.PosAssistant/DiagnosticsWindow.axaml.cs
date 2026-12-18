using Avalonia.Controls;
using Avalonia.Threading;
using GTEX.PosAssistant.Core;
using GTEX.PosAssistant.Controls;

namespace GTEX.PosAssistant;

public partial class DiagnosticsWindow : Window
{
    private readonly WindowsPortDiscovery _discovery = new();
    private readonly DeviceCatalog _catalog;
    private readonly WindowsDeviceNotifications _notifications = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private readonly DiagnosticActivity _changes = new();
    private readonly Queue<string> _activity = new();
    private readonly Dictionary<string, DiagnosticCard> _cards = new(StringComparer.OrdinalIgnoreCase);
    private DiagnosticDevice[] _devices = [];
    private bool _busy, _closed, _scanned;
    private string? _error;
    private long _nextPoll, _settleDue = long.MaxValue;
    private static long Clock => Environment.TickCount64;
    private const int PollMilliseconds = 3000;
    public DiagnosticSort SelectedSort => (DiagnosticSort)Math.Max(0, SortBox.SelectedIndex);
    public bool AutomaticRefresh => AutoRefresh.IsChecked == true;
    public DiagnosticsWindow() : this(DiagnosticSort.LastArrivalNewest, true) { }
    public DiagnosticsWindow(DiagnosticSort sort, bool automaticRefresh = true, DeviceCatalog? catalog = null)
    {
        InitializeComponent();
        _catalog = catalog ?? new DeviceCatalog(DeviceCatalog.DefaultPath);
        IdentifyButton.Click += async (_, _) => await Identify(null);
        SortBox.SelectedIndex = (int)sort;
        AutoRefresh.IsChecked = automaticRefresh;
        Shell.Margin = OffScreenMargin;
        PropertyChanged += (_, e) => { if (e.Property == OffScreenMarginProperty) Shell.Margin = OffScreenMargin; };
        Search.TextChanged += (_, _) => Apply();
        SortBox.SelectionChanged += (_, _) => Apply();
        IssuesOnly.IsCheckedChanged += (_, _) => Apply();
        IncludeUncertain.IsCheckedChanged += (_, _) => Apply();
        RefreshButton.Click += async (_, _) => await Refresh();
        AutoRefresh.IsCheckedChanged += async (_, _) =>
        {
            _notifications.Consume();
            _settleDue = long.MaxValue;
            UpdateMonitoringLabel();
            if (AutomaticRefresh) { _nextPoll = Clock; await Refresh(); }
        };
        _timer.Tick += async (_, _) =>
        {
            UpdateHighlights();
            if (!AutomaticRefresh || _busy || _closed) return;
            var signal = _notifications.Consume();
            if (signal) _settleDue = Clock + 1500;
            var settle = Clock >= _settleDue;
            if (settle) _settleDue = long.MaxValue;
            if (signal || settle || Clock >= _nextPoll) await Refresh();
        };
        Opened += async (_, _) =>
        {
            _notifications.TryStart(allInterfaces: true);
            UpdateMonitoringLabel();
            await Refresh();
            if (!_closed) _timer.Start();
        };
        Closed += (_, _) =>
        {
            _closed = true;
            _timer.Stop();
            _notifications.Dispose();
        };
    }

    private void UpdateMonitoringLabel()
    {
        AutoRefresh.Content = !AutomaticRefresh ? "Auto refresh (off)" :
            _notifications.Active ? "Auto refresh (live)" : "Auto refresh (3 s)";
        ToolTip.SetTip(AutoRefresh, _notifications.Active ? "Windows interface events; 3-second backup scan." : "Windows notifications unavailable; 3-second scanning.");
    }

    private void UpdateHighlights()
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var card in _cards.Values)
            if (card.Device is { } device) card.SetRecent(_changes.IsRecent(device.Id, now));
    }

    private async Task Refresh()
    {
        if (_busy || _closed) return;
        _busy = true;
        RefreshButton.IsEnabled = false;
        if (!_scanned) Status.Text = "Scanning…";
        try
        {
            var raw = await Task.Run(_discovery.ScanDiagnostics);
            var next = raw.Select(d => d with { Identity = _catalog.Resolve(d.Target) }).ToArray();
            if (_closed) return;
            if (_scanned)
                foreach (var change in _changes.Observe(_devices, next, DateTimeOffset.UtcNow))
                {
                    _activity.Enqueue($"{DateTime.Now:HH:mm:ss}  {change.Text}");
                    while (_activity.Count > 3) _activity.Dequeue();
                }
            _devices = next;
            _error = null;
            _scanned = true;
            Activity.Text = _activity.Count == 0 ? "No changes observed in this session." :
                string.Join(Environment.NewLine, _activity.Reverse());
        }
        catch (Exception ex) { _error = ex.Message; }
        finally
        {
            _nextPoll = Clock + PollMilliseconds;
            _busy = false;
            if (!_closed) { RefreshButton.IsEnabled = true; Apply(); }
        }
    }

    private async Task Identify(IdentificationTarget? target)
    {
        var dialog = new IdentifyDeviceWindow(_catalog, () => _discovery.ScanDiagnostics().Select(d => d.Target).ToArray(), target);
        await dialog.ShowDialog(this);
        if (dialog.Changed)
        {
            _devices = _devices.Select(d => d with { Identity = _catalog.Resolve(d.Target) }).ToArray();
            Apply();
        }
    }
    private void Apply()
    {
        var scoped = _devices.Where(d => IncludeUncertain.IsChecked == true || d.Connection?.LikelyExternal == true ||
            _changes.ObservedAt(d.Id).HasValue).ToArray();
        var rows = DiagnosticDevice.Query(scoped, IssuesOnly.IsChecked == true, Search.Text, SelectedSort);
        if (SelectedSort == DiagnosticSort.LastArrivalNewest)
            rows = rows.OrderByDescending(d => _changes.ObservedAt(d.Id).HasValue)
                .ThenByDescending(d => _changes.ObservedAt(d.Id)).ToArray();
        var allIds = _devices.Select(d => d.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var id in _cards.Keys.Where(id => !allIds.Contains(id)).ToArray()) _cards.Remove(id);
        var desired = new List<DiagnosticCard>();
        foreach (var device in rows)
        {
            if (!_cards.TryGetValue(device.Id, out var card))
            {
                card = new DiagnosticCard();
                card.IdentifyRequested += async (sender, _) => { if (sender is DiagnosticCard { Device: { } current }) await Identify(current.Target); };
                _cards.Add(device.Id, card);
            }
            if (card.Device != device) card.SetDevice(device);
            card.SetObserved(_changes.ObservedAt(device.Id));
            card.SetRecent(_changes.IsRecent(device.Id, DateTimeOffset.UtcNow));
            desired.Add(card);
        }
        for (var i = Cards.Children.Count - 1; i >= 0; i--)
            if (Cards.Children[i] is DiagnosticCard card && !desired.Contains(card)) Cards.Children.RemoveAt(i);
        for (var i = 0; i < desired.Count; i++)
        {
            if (i < Cards.Children.Count && ReferenceEquals(Cards.Children[i], desired[i])) continue;
            Cards.Children.Remove(desired[i]);
            Cards.Children.Insert(i, desired[i]);
        }
        Status.Text = _error is not null ? $"Scan failed; previous results retained. {_error}" :
            _busy || !_scanned ? "Scanning…" :
            $"{rows.Length} shown / {scoped.Length} port nodes • {scoped.Count(d => d.HasProblem)} problems • {_devices.Length - scoped.Length} built-in / uncertain hidden";
        if (_scanned && rows.Length == 0 && _error is null) Status.Text += " • No matching devices.";
    }
}
