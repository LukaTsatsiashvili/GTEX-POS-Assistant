using Avalonia.Controls;
using Avalonia.Threading;
using GTEX.PosAssistant.Core;

namespace GTEX.PosAssistant;

public partial class MainWindow : Window
{
    private readonly WindowsPortDiscovery _discovery = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(3) };
    private PortDevice[] _snapshot = [];
    private bool _busy, _closed, _hasSnapshot;
    private readonly Queue<string> _activity = new();

    public MainWindow()
    {
        InitializeComponent();
        SearchBox.TextChanged += (_, _) => Apply();
        FilterBox.SelectionChanged += (_, _) => Apply();
        SortBox.SelectionChanged += (_, _) => Apply();
        PortGrid.SelectionChanged += (_, _) => ShowDetails();
        RefreshButton.Click += async (_, _) => await Refresh();
        CopyButton.Click += async (_, _) =>
        {
            if (PortGrid.SelectedItem is not PortDevice device || Clipboard is not { } clipboard) return;
            try { await clipboard.SetTextAsync(device.Port); Status.Text = $"Copied {device.Port}"; }
            catch (Exception ex) { Status.Text = $"Copy failed: {ex.Message}"; }
        };
        _timer.Tick += async (_, _) => { if (AutoRefresh.IsChecked == true) await Refresh(); };
        Opened += async (_, _) => { await Refresh(); if (!_closed) _timer.Start(); };
        Closed += (_, _) => { _closed = true; _timer.Stop(); };
    }

    private async Task Refresh()
    {
        if (_busy || _closed) return;
        _busy = true;
        RefreshButton.IsEnabled = false;
        try
        {
            var next = await Task.Run(_discovery.Scan);
            if (_closed) return;
            if (_hasSnapshot)
                foreach (var change in PortQuery.Changes(_snapshot, next))
                {
                    _activity.Enqueue($"{DateTime.Now:HH:mm:ss}  {change}");
                    while (_activity.Count > 3) _activity.Dequeue();
                }
            var changed = !_hasSnapshot || !_snapshot.OrderBy(d => d.Id).SequenceEqual(next.OrderBy(d => d.Id));
            _snapshot = next;
            _hasSnapshot = true;
            // Reapply even if unchanged when midnight rolls over, without resetting selection unnecessarily.
            if (changed || _lastFilterDate != DateOnly.FromDateTime(DateTime.Today)) Apply();
            Activity.Text = _activity.Count == 0 ? "No connection changes observed in this session." : string.Join(Environment.NewLine, _activity.Reverse());
            Status.Text = $"Last successful scan: {DateTime.Now:HH:mm:ss}  •  Read-only";
        }
        catch (Exception ex)
        {
            if (!_closed) Status.Text = $"Scan failed; previous results retained. {ex.Message}";
        }
        finally
        {
            _busy = false;
            if (!_closed) RefreshButton.IsEnabled = true;
        }
    }

    private DateOnly _lastFilterDate;
    private void Apply()
    {
        var selected = (PortGrid.SelectedItem as PortDevice)?.Id;
        _lastFilterDate = DateOnly.FromDateTime(DateTime.Today);
        var filter = (PortFilter)Math.Max(0, FilterBox.SelectedIndex);
        var sort = (PortSort)Math.Max(0, SortBox.SelectedIndex);
        var rows = PortQuery.Apply(_snapshot, filter, sort, SearchBox.Text, _lastFilterDate, TimeZoneInfo.Local);
        PortGrid.ItemsSource = rows;
        PortGrid.SelectedItem = rows.FirstOrDefault(d => d.Id == selected);
        Summary.Text = $"Connected: {_snapshot.Count(d => d.Present == true)}   |   Disconnected: {_snapshot.Count(d => d.Present == false)}   |   Unmapped: {_snapshot.Count(d => d.Present is null)}   |   Showing: {rows.Length}";
        ShowDetails();
    }

    private void ShowDetails()
    {
        var device = PortGrid.SelectedItem as PortDevice;
        CopyButton.IsEnabled = device is not null;
        Details.Text = device is null ? "Select a row to view details or copy its COM number." :
            $"Last installed: {device.LastInstallText}   |   Last removal: {device.LastRemovalText}   |   OS listed: {(device.OsListed ? "Yes" : "No")}   |   Source: {device.Source}";
    }
}
