using Avalonia.Controls;
using GTEX.PosAssistant.Core;

namespace GTEX.PosAssistant.Controls;

public partial class DiagnosticCard : UserControl
{
    public DiagnosticDevice? Device { get; private set; }
    public DiagnosticCard() => InitializeComponent();
    public DiagnosticCard(DiagnosticDevice device) : this() => SetDevice(device);
    public void SetDevice(DiagnosticDevice device)
    {
        Device = device;
        DeviceName.Text = device.Name;
        DeviceClass.Text = $"{device.InterfaceLabel}  •  {device.DeviceClass}" + (device.UsbIdentity is { } identity ? "  •  " + identity : "");
        DeviceStatus.Text = device.Status;
        DeviceStatus.Classes.Set("warning", device.HasProblem || device.ProblemCode is null);
        Guidance.Text = device.Guidance;
        Mapping.Text = device.Mapping;
        Arrival.Text = "Last arrival: " + (device.LastArrival?.ToLocalTime().ToString("dd.MM.yyyy HH:mm") ?? "Unknown");
        Installed.Text = "First installed: " + (device.FirstInstall?.ToLocalTime().ToString("dd.MM.yyyy HH:mm") ?? "Unknown");
    }
    public void SetRecent(bool recent)
    {
        CardSurface.Classes.Set("recent", recent);
        RecentLabel.IsVisible = recent;
    }
}
