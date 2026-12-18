using Avalonia.Controls;
using GTEX.PosAssistant.Core;
using GTEX.PosAssistant.Controls;

namespace GTEX.PosAssistant;

public partial class DiagnosticsWindow : Window
{
    private DiagnosticDevice[] _devices = [];
    private bool _busy, _closed;
    private string? _error;
    private bool _scanned;
    public DiagnosticSort SelectedSort => (DiagnosticSort)Math.Max(0, SortBox.SelectedIndex);
    public DiagnosticsWindow() : this(DiagnosticSort.LastArrivalNewest) { }
    public DiagnosticsWindow(DiagnosticSort sort)
    {
        InitializeComponent();
        SortBox.SelectedIndex = (int)sort;
        Shell.Margin = OffScreenMargin;
        PropertyChanged += (_, e) => { if (e.Property == OffScreenMarginProperty) Shell.Margin = OffScreenMargin; };
        Opened += async (_, _) => await Refresh();
        Closed += (_, _) => _closed = true;
        Search.TextChanged += (_, _) => Apply();
        SortBox.SelectionChanged += (_, _) => Apply();
        IssuesOnly.IsCheckedChanged += (_, _) => Apply();
        RefreshButton.Click += async (_, _) => await Refresh();
    }

    private async Task Refresh()
    {
        if (_busy || _closed) return;
        _busy = true;
        RefreshButton.IsEnabled = false;
        Status.Text = "Scanning…";
        try
        {
            var next = await Task.Run(new WindowsPortDiscovery().ScanDiagnostics);
            if (_closed) return;
            _devices = next;
            _error = null;
            _scanned = true;
        }
        catch (Exception ex) { _error = ex.Message; }
        finally
        {
            _busy = false;
            if (!_closed) { RefreshButton.IsEnabled = true; Apply(); }
        }
    }

    private void Apply()
    {
        var rows = DiagnosticDevice.Query(_devices, IssuesOnly.IsChecked == true, Search.Text, (DiagnosticSort)Math.Max(0, SortBox.SelectedIndex));
        Cards.Children.Clear();
        foreach (var device in rows) Cards.Children.Add(new DiagnosticCard(device));
        Status.Text = _error is not null ? $"Scan failed; previous results retained. {_error}" :
            _busy || !_scanned ? "Scanning…" :
            $"{rows.Length} shown / {_devices.Length} nodes • {_devices.Count(d => d.HasProblem)} reported problems • {_devices.Count(d => d.ProblemCode is null)} status unavailable";
        if (_scanned && rows.Length == 0 && _error is null)
            Status.Text += " • No matching devices.";
    }
}
