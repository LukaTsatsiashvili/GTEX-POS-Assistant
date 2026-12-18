using Avalonia.Controls;
using GTEX.PosAssistant.Core;

namespace GTEX.PosAssistant.Controls;

public partial class DeviceCard : UserControl
{
    public PortDevice? Device { get; private set; }
    public bool Expanded => DetailsPanel.IsVisible;
    public event EventHandler? CopyRequested;

    public DeviceCard()
    {
        InitializeComponent();
        CopyButton.Click += (_, _) => CopyRequested?.Invoke(this, EventArgs.Empty);
        DetailsButton.Click += (_, _) => SetExpanded(!Expanded);
    }

    public void SetDevice(PortDevice device)
    {
        Device = device;
        DeviceName.Text = device.Name;
        PortName.Text = device.Port;
        DeviceDates.Text = $"First installed: {device.FirstInstallText}   •   Last arrival: {device.LastArrivalText}";
        DeviceStatus.Text = "● " + device.Status;
        DeviceStatus.Classes.Set("connected", device.Present == true);
        DeviceStatus.Classes.Set("warning", device.Present is null);
        DetailsText.Text = $"Last installed: {device.LastInstallText}\nLast removal: {device.LastRemovalText}\nOS listed: {(device.OsListed ? "Yes" : "No")}   •   Source: {device.Source}";
        ToolTip.SetTip(CopyButton, $"Copy {device.Port}");
    }

    public void SetRecent(bool recent)
    {
        CardSurface.Classes.Set("recent", recent);
        if (Device is { } device)
        {
            var text = recent ? "● Just connected" : "● " + device.Status;
            if (DeviceStatus.Text != text) DeviceStatus.Text = text;
        }
    }

    public void SetExpanded(bool expanded)
    {
        DetailsPanel.IsVisible = expanded;
        DetailsButton.Content = expanded ? "Hide details" : "Details";
    }
}
