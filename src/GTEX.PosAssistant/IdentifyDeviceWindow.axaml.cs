using Avalonia.Controls;
using GTEX.PosAssistant.Core;
using GTEX.PosAssistant.Controls;

namespace GTEX.PosAssistant;

public partial class IdentifyDeviceWindow : Window
{
    private readonly Func<IdentificationTarget[]> _scan;
    private readonly DeviceCatalog _catalog;
    private readonly DeviceKind[] _kinds = Enum.GetValues<DeviceKind>().Where(k=>k!=DeviceKind.Unknown).ToArray();
    private IdentificationTarget[] _baseline = [], _removed = [], _candidates = [];
    private int _step;
    private bool _busy, _closed;
    public bool Changed { get; private set; }
    public IdentifyDeviceWindow() : this(new DeviceCatalog(DeviceCatalog.DefaultPath), () => []) { }
    public IdentifyDeviceWindow(DeviceCatalog catalog, Func<IdentificationTarget[]> scan, IdentificationTarget? manual = null)
    {
        InitializeComponent();
        _catalog = catalog; _scan = scan;
        foreach (var kind in _kinds) Category.Items.Add(new PosMenuItem { Content=DeviceIdentification.Label(kind) });
        Category.SelectionChanged += (_,_) => {
            if (Category.SelectedIndex >= 0 && string.IsNullOrWhiteSpace(Alias.Text))
                Alias.Text = DeviceIdentification.Label(_kinds[Category.SelectedIndex]);
            UpdateButtons();
        };
        Alias.TextChanged += (_,_)=>UpdateButtons();
        Candidates.SelectionChanged += (_,_)=>UpdateSelection();
        StartButton.Click += async (_,_)=>await Capture(0);
        CaptureButton.Click += async (_,_)=>await Capture(_step);
        SaveButton.Click += (_,_)=>{
            if (Selected is not { } selected || Category.SelectedIndex < 0) return;
            if (!_catalog.Save(selected,_kinds[Category.SelectedIndex],Alias.Text ?? "",ModelRule.IsChecked==true,out var error))
            { Notice.Text=error; return; }
            Changed=true; Close();
        };
        ForgetButton.Click += (_,_)=>{
            if (Selected is not { } selected) return;
            if (!_catalog.Forget(selected,out var error)) { Notice.Text=error; return; }
            Changed=true; Close();
        };
        CancelButton.Click += (_,_)=>Close();
        Closed += (_,_)=>_closed=true;
        Instructions.Text = "1. Keep the equipment connected and capture a baseline.";
        Notice.Text = _catalog.Error ?? "Catalog: " + _catalog.Path;
        if (manual is not null)
        {
            _step=3; SetCandidates([manual]);
            Instructions.Text="Manual identification of selected Windows node. Verify which physical device it represents before saving.";
        }
    }
    private IdentificationTarget? Selected => Candidates.SelectedIndex >= 0 && Candidates.SelectedIndex < _candidates.Length ? _candidates[Candidates.SelectedIndex] : null;
    private void SetCandidates(IdentificationTarget[] candidates)
    {
        _candidates=candidates; Candidates.Items.Clear();
        foreach(var candidate in candidates) Candidates.Items.Add(new PosMenuItem { Content=candidate.Display });
        Candidates.IsEnabled=candidates.Length>0;
        Candidates.SelectedIndex=candidates.Length==1 ? 0 : -1;
        UpdateSelection();
    }
    private void UpdateSelection()
    {
        var selected=Selected;
        Details.Text=selected is null ? "" : selected.Display + "\n" + (selected.Hardware?.UsbIdentity(selected.Id) ?? "USB identity unavailable");
        ModelRule.IsChecked=false;
        ModelRule.IsEnabled=selected is not null && DeviceIdentification.ModelKey(selected) is not null;
        if(selected is not null)
        {
            var known=_catalog.Resolve(selected);
            Category.SelectedIndex=Array.IndexOf(_kinds,known.Kind);
            Alias.Text=known.Kind==DeviceKind.Unknown ? "" : known.Name;
        }
        else { Category.SelectedIndex=-1; Alias.Text=""; }
        UpdateButtons();
    }
    private void UpdateButtons()
    {
        SaveButton.IsEnabled=!_busy && _step==3 && Selected is not null && Category.SelectedIndex>=0 && !string.IsNullOrWhiteSpace(Alias.Text) && _catalog.Error is null;
        ForgetButton.IsEnabled=!_busy && _step==3 && Selected is { } t &&
            _catalog.Resolve(t).Status is IdentificationStatus.Confirmed or IdentificationStatus.Suggested && _catalog.Error is null;
    }
    private async Task Capture(int step)
    {
        if (_busy || _closed) return;
        _busy=true; StartButton.IsEnabled=false; CaptureButton.IsEnabled=false; UpdateButtons();
        try
        {
            var current=await Task.Run(_scan);
            if(_closed) return;
            if(step==0)
            {
                _baseline=current; _removed=[]; _step=1; SetCandidates([]);
                Instructions.Text="2. Unplug one device, wait for Windows to update, then select Detect removal.";
                CaptureButton.Content="Detect removal";
            }
            else if(step==1)
            {
                var removed=GuidedIdentification.Removed(_baseline,current);
                if(removed.Length==0) { Notice.Text="No removal detected. Wait, then retry. An RS232 device may not disappear from Windows."; return; }
                _removed=removed; _step=2; SetCandidates([]);
                Instructions.Text=$"3. {removed.Length} Windows node(s) disappeared. Reconnect the same device to the same USB socket, wait for Windows, then detect return.";
                CaptureButton.Content="Detect return";
            }
            else if(step==2)
            {
                var returned=GuidedIdentification.Returned(_removed,current);
                if(returned.Length==0) { Notice.Text="No exact removed instance returned. Retry or capture a new baseline; no guessed mapping will be saved."; return; }
                _step=3; SetCandidates(returned);
                Instructions.Text=returned.Length==1 ? "4. Confirm the returned device, choose category and name." :
                    "4. Several nodes returned. Choose the correct COM or peripheral interface, then confirm. No automatic selection was made.";
            }
            Notice.Text=_catalog.Error ?? "Catalog: "+_catalog.Path;
        }
        catch(Exception ex) { if(!_closed) Notice.Text="Scan failed: "+ex.Message; }
        finally
        {
            _busy=false;
            if(!_closed) { StartButton.IsEnabled=true; CaptureButton.IsEnabled=_step is 1 or 2; UpdateButtons(); }
        }
    }
}
