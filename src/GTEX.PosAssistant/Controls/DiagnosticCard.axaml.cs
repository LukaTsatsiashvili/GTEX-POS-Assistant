using Avalonia.Controls;
using GTEX.PosAssistant.Core;

namespace GTEX.PosAssistant.Controls;

public partial class DiagnosticCard : UserControl
{
    public DiagnosticDevice? Device { get; private set; }
    public event EventHandler? IdentifyRequested;
    public DiagnosticCard()
    {
        InitializeComponent();
        IdentifyButton.Click += (_, _) => IdentifyRequested?.Invoke(this, EventArgs.Empty);
        DetailsButton.Click += (_, _) => HardwareDetails.IsVisible = !HardwareDetails.IsVisible;
    }
    public DiagnosticCard(DiagnosticDevice device) : this() => SetDevice(device);
    public void SetDevice(DiagnosticDevice device)
    {
        Device = device;
        DeviceName.Text = device.DisplayName;
        IdentificationLabel.Text = device.Identity?.Label + "  •  Windows: " + device.Name;
        HardwareDetails.Text = $"Instance: {device.Id}\nVID/PID: {device.Hardware?.UsbIdentity(device.Id) ?? "Unknown"}\n{device.Hardware?.Details}\nIdentification: {device.Identity?.Evidence}";
        DeviceClass.Text = $"{device.InterfaceLabel}  •  {device.DeviceClass}" + (device.UsbIdentity is { } identity ? "  •  " + identity : "");
        ConnectionLabel.Text = device.Connection?.Text ?? "Connection type not verified";
        DeviceStatus.Text = device.Status;
        DeviceStatus.Classes.Set("warning", device.HasProblem || device.ProblemCode is null);
        Guidance.Text = device.Guidance;
        Mapping.Text = device.Mapping;
        Arrival.Text = "Last arrival: " + (device.LastArrival?.ToLocalTime().ToString("dd.MM.yyyy HH:mm") ?? "Unknown");
        Installed.Text = "First installed: " + (device.FirstInstall?.ToLocalTime().ToString("dd.MM.yyyy HH:mm") ?? "Unknown");
    }
    public void SetObserved(DateTimeOffset? time)
    {
        Observed.IsVisible = time.HasValue;
        Observed.Text = time.HasValue ? "Observed this session: " + time.Value.ToLocalTime().ToString("HH:mm:ss") : "";
    }
    public void SetRecent(bool recent)
    {
        CardSurface.Classes.Set("recent", recent);
        RecentLabel.IsVisible = recent;
    }
}
