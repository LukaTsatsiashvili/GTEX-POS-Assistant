using Avalonia.Controls;
using GTEX.PosAssistant.Core;

namespace GTEX.PosAssistant.Controls;

public partial class DiagnosticCard : UserControl
{
    public DiagnosticCard() => InitializeComponent();
    public DiagnosticCard(DiagnosticDevice device) : this()
    {
        DeviceName.Text = device.Name;
        DeviceClass.Text = device.DeviceClass;
        DeviceStatus.Text = device.Status;
        DeviceStatus.Classes.Set("warning", device.HasProblem || device.ProblemCode is null);
        Guidance.Text = device.Guidance;
        Mapping.Text = device.Mapping;
        Arrival.Text = "Last arrival: " + (device.LastArrival?.ToLocalTime().ToString("dd.MM.yyyy HH:mm") ?? "Unknown");
        Installed.Text = "First installed: " + (device.FirstInstall?.ToLocalTime().ToString("dd.MM.yyyy HH:mm") ?? "Unknown");
    }
}
