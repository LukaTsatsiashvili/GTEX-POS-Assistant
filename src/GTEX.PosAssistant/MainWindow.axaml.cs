using Avalonia.Controls;
using Avalonia.Threading;
using GTEX.PosAssistant.Core;
using GTEX.PosAssistant.Controls;

namespace GTEX.PosAssistant;

public partial class MainWindow : Window
{
    private readonly WindowsPortDiscovery _discovery = new();
    private readonly DeviceCatalog _catalog = new(DeviceCatalog.DefaultPath);
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private readonly WindowsDeviceNotifications _notifications = new();
    private readonly RecentConnections _recent = new();
    private UserPreferences _preferences;
    private long _nextPoll, _settleDue = long.MaxValue;
    private bool _maximized;
    private double _normalWidth, _normalHeight;
    private string? _settingsNotice;
    private static long Clock => Environment.TickCount64;
    private int PollMilliseconds => _notifications.Active ? 30000 : 3000;
    private PortDevice[] _snapshot = [];
    private bool _busy, _closed, _hasSnapshot;
    private readonly Queue<string> _activity = new();
    private readonly Dictionary<string, DeviceCard> _cards = new(StringComparer.OrdinalIgnoreCase);
    private string? _lastScanError;
    private DateTime _copyNoticeUntil;

    public MainWindow()
    {
        InitializeComponent();
        _preferences = PreferencesStore.Load(PreferencesStore.DefaultPath, out _settingsNotice);
        _normalWidth = _preferences.Width;
        _normalHeight = _preferences.Height;
        if (Screens.Primary is { } screen)
        {
            _normalWidth = Math.Min(_normalWidth, Math.Max(MinWidth, screen.WorkingArea.Width / screen.Scaling));
            _normalHeight = Math.Min(_normalHeight, Math.Max(MinHeight, screen.WorkingArea.Height / screen.Scaling));
        }
        Width = _normalWidth;
        Height = _normalHeight;
        FilterBox.SelectedIndex = (int)_preferences.Filter;
        SortBox.SelectedIndex = (int)_preferences.Sort;
        FromDate.Text = _preferences.FromDate;
        ToDate.Text = _preferences.ToDate;
        AutoRefresh.IsChecked = _preferences.AutoRefresh;
        _maximized = _preferences.Maximized;
        if (_maximized) WindowState = WindowState.Maximized;
        SizeChanged += (_, _) =>
        {
            if (WindowState == WindowState.Normal && ClientSize.Width >= MinWidth && ClientSize.Height >= MinHeight)
            { _normalWidth = Width; _normalHeight = Height; }
        };
        PropertyChanged += (_, e) =>
        {
            if (e.Property == WindowStateProperty && WindowState != WindowState.Minimized)
                _maximized = WindowState == WindowState.Maximized;
        };
        // Retain the native resize frame while keeping the custom chrome within visible bounds.
        ShellLayout.Margin = OffScreenMargin;
        PropertyChanged += (_, e) =>
        {
            if (e.Property == OffScreenMarginProperty) ShellLayout.Margin = OffScreenMargin;
        };
        SearchBox.TextChanged += (_, _) => Apply();
        FilterBox.SelectionChanged += (_, _) => Apply();
        SortBox.SelectionChanged += (_, _) => Apply();
        FromDate.TextChanged += (_, _) => Apply();
        ToDate.TextChanged += (_, _) => Apply();
        ResetDates.Click += (_, _) => { FromDate.Text = ""; ToDate.Text = ""; };
        DiagnosticsButton.Click += async (_, _) =>
        {
            var dialog = new DiagnosticsWindow(_preferences.DiagnosticsSort, _preferences.DiagnosticsAutoRefresh, _catalog);
            await dialog.ShowDialog(this);
            _preferences = _preferences with { DiagnosticsSort = dialog.SelectedSort, DiagnosticsAutoRefresh = dialog.AutomaticRefresh };
            Reclassify();
        };
        IdentifyButton.Click += async (_, _) => await Identify(null);
        RefreshButton.Click += async (_, _) => await Refresh();
        ShowAllButton.Click += (_, _) => { SearchBox.Text = ""; FilterBox.SelectedIndex = (int)PortFilter.All; };
        AutoRefresh.IsCheckedChanged += async (_, _) =>
        {
            _notifications.Consume();
            _settleDue = long.MaxValue;
            if (AutoRefresh.IsChecked == true) { _nextPoll = Clock; await Refresh(); }
            else { _recent.Clear(); UpdateHighlights(); }
            UpdateMonitoringLabel();
        };
        _timer.Tick += async (_, _) =>
        {
            UpdateHighlights();
            if (_lastFilterDate != DateOnly.FromDateTime(DateTime.Today)) Apply();
            if (AutoRefresh.IsChecked != true || _busy || _closed) return;
            var signal = _notifications.Consume();
            if (signal) _settleDue = Clock + 1500;
            var settle = Clock >= _settleDue;
            if (settle) _settleDue = long.MaxValue;
            if (signal || settle || Clock >= _nextPoll) await Refresh();
        };
        Opened += async (_, _) =>
        {
            _notifications.TryStart();
            UpdateMonitoringLabel();
            await Refresh();
            if (!_closed) _timer.Start();
        };
        Closed += (_, _) =>
        {
            _closed = true;
            _timer.Stop();
            _notifications.Dispose();
            SavePreferences();
        };
    }

    private void UpdateMonitoringLabel()
    {
        AutoRefresh.Content = AutoRefresh.IsChecked != true ? "Auto refresh (off)" :
            _notifications.Active ? "Auto refresh (live)" : "Auto refresh (3 s)";
        ToolTip.SetTip(AutoRefresh, _notifications.Active ? "Windows notifications; 30-second backup scan." : "Windows notifications unavailable; 3-second scanning.");
    }

    private void UpdateHighlights()
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var card in _cards.Values)
            if (card.Device is { } device) card.SetRecent(_recent.IsRecent(device, now));
    }

    private void SavePreferences()
    {
        var next = _preferences with {
            Filter = (PortFilter)Math.Max(0, FilterBox.SelectedIndex),
            Sort = (PortSort)Math.Max(0, SortBox.SelectedIndex),
            AutoRefresh = AutoRefresh.IsChecked == true,
            Width = _normalWidth, Height = _normalHeight, Maximized = _maximized,
            FromDate = FromDate.Text ?? "", ToDate = ToDate.Text ?? ""
        };
        if (!PreferencesStore.Save(PreferencesStore.DefaultPath, next, out var error))
            System.Diagnostics.Trace.TraceWarning(error);
    }

    private async Task Copy(PortDevice device)
    {
        try
        {
            if (Clipboard is not { } clipboard) throw new InvalidOperationException("Clipboard unavailable.");
            await clipboard.SetTextAsync(device.Port);
            _copyNoticeUntil = DateTime.Now.AddSeconds(5);
            Status.Text = $"Copied {device.Port}";
        }
        catch (Exception ex) { Status.Text = $"Copy failed: {ex.Message}"; }
    }

    private async Task Refresh()
    {
        if (_busy || _closed) return;
        _busy = true;
        RefreshButton.IsEnabled = false;
        try
        {
            var raw = await Task.Run(_discovery.Scan);
            var next = raw.Select(d => d with { Identity = _catalog.Resolve(d.Target) }).ToArray();
            if (_closed) return;
            if (_hasSnapshot) _recent.Observe(_snapshot, next, DateTimeOffset.UtcNow);
            if (_hasSnapshot)
                foreach (var change in PortQuery.Changes(_snapshot, next))
                {
                    _activity.Enqueue($"{DateTime.Now:HH:mm:ss}  {change}");
                    while (_activity.Count > 3) _activity.Dequeue();
                }
            var changed = !_hasSnapshot || !_snapshot.OrderBy(d => d.Id).SequenceEqual(next.OrderBy(d => d.Id));
            _snapshot = next;
            _hasSnapshot = true;
            _lastScanError = null;
            if (changed || _lastFilterDate != DateOnly.FromDateTime(DateTime.Today)) Apply();
            UpdateHighlights();
            Activity.Text = _activity.Count == 0 ? "No connection changes observed in this session." : string.Join(Environment.NewLine, _activity.Reverse());
            if (DateTime.Now >= _copyNoticeUntil)
                Status.Text = $"Last successful scan: {DateTime.Now:HH:mm:ss}  •  Read-only" + (_settingsNotice is null ? "" : "  •  " + _settingsNotice);
        }
        catch (Exception ex)
        {
            if (!_closed)
            {
                _lastScanError = ex.Message;
                Status.Text = $"Scan failed; previous results retained. {ex.Message}";
                if (!_hasSnapshot) Apply();
            }
        }
        finally
        {
            _nextPoll = Clock + PollMilliseconds;
            _busy = false;
            if (!_closed) RefreshButton.IsEnabled = true;
        }
    }

    private void Reclassify()
    {
        _snapshot = _snapshot.Select(d => d with { Identity = _catalog.Resolve(d.Target) }).ToArray();
        Apply();
    }
    private async Task Identify(IdentificationTarget? target)
    {
        var dialog = new IdentifyDeviceWindow(_catalog, () => _discovery.Scan().Where(d => d.Present == true).Select(d => d.Target).ToArray(), target);
        await dialog.ShowDialog(this);
        if (dialog.Changed) Reclassify();
    }
    private DateOnly _lastFilterDate;
    private void Apply()
    {
        _lastFilterDate = DateOnly.FromDateTime(DateTime.Today);
        var filter = (PortFilter)Math.Max(0, FilterBox.SelectedIndex);
        var sort = (PortSort)Math.Max(0, SortBox.SelectedIndex);
        var useRange = filter is PortFilter.InstalledRange or PortFilter.ArrivedRange;
        DateRangePanel.IsVisible = useRange;
        PortDateRange? range = null;
        string? dateError = null;
        if (useRange)
        {
            PortDateRange.TryParse(FromDate.Text, ToDate.Text, out range, out dateError);
            DateHint.Text = dateError ?? "Inclusive dates in local time. Leave either boundary blank for an open range.";
            DateHint.Classes.Set("warning", dateError is not null);
        }
        var rows = PortQuery.Apply(_snapshot, filter, sort, SearchBox.Text, _lastFilterDate, TimeZoneInfo.Local, range);

        // Retain card instances (including expanded details) across scans and filters.
        var allIds = _snapshot.Select(d => d.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var id in _cards.Keys.Where(id => !allIds.Contains(id)).ToArray()) _cards.Remove(id);
        var desired = new List<DeviceCard>();
        foreach (var device in rows)
        {
            if (!_cards.TryGetValue(device.Id, out var card))
            {
                card = new DeviceCard();
                card.CopyRequested += async (sender, _) =>
                {
                    if (sender is DeviceCard { Device: { } current }) await Copy(current);
                };
                card.IdentifyRequested += async (sender, _) => { if (sender is DeviceCard { Device: { Present: true } current }) await Identify(current.Target); };
                _cards.Add(device.Id, card);
            }
            if (card.Device != device) card.SetDevice(device);
            card.SetRecent(_recent.IsRecent(device, DateTimeOffset.UtcNow));
            desired.Add(card);
        }
        // Update only changed positions; unchanged controls keep focus and expanded state.
        for (var i = DeviceList.Children.Count - 1; i >= 0; i--)
            if (DeviceList.Children[i] is DeviceCard child && !desired.Contains(child)) DeviceList.Children.RemoveAt(i);
        for (var i = 0; i < desired.Count; i++)
        {
            if (i < DeviceList.Children.Count && ReferenceEquals(DeviceList.Children[i], desired[i])) continue;
            DeviceList.Children.Remove(desired[i]);
            DeviceList.Children.Insert(i, desired[i]);
        }
        ConnectedCount.Text = _snapshot.Count(d => d.Present == true).ToString();
        DisconnectedCount.Text = _snapshot.Count(d => d.Present == false).ToString();
        UnmappedCount.Text = _snapshot.Count(d => d.Present is null).ToString();
        ShowingCount.Text = rows.Length.ToString();
        EmptyState.IsVisible = rows.Length == 0;
        ShowAllButton.IsVisible = _hasSnapshot && _snapshot.Length > 0 && (filter != PortFilter.All || !string.IsNullOrWhiteSpace(SearchBox.Text));
        EmptyTitle.Text = useRange && dateError is not null && _hasSnapshot ? "Choose a valid date range" : !_hasSnapshot ? (_lastScanError is null ? "Scanning devices…" : "Unable to scan devices") : "No matching COM devices";
        EmptyHint.Text = useRange && dateError is not null && _hasSnapshot ? dateError : !_hasSnapshot ? (_lastScanError is null ? "Reading Windows device information." : "Use Refresh to try again.") :
            _snapshot.Length == 0 ? "No COM ports found. Open Diagnostics to check USB/HID devices or driver issues." :
            "Change the filter or search, or open Diagnostics to check USB/HID devices.";
    }
}
