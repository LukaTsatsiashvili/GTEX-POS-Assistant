namespace GTEX.PosAssistant.Core;

public sealed record PeripheralNode(uint Key, uint? Parent, string Id, string DeviceClass, uint? Capabilities, uint? RemovalPolicy);
public sealed record PeripheralConnection(string Bus, bool LikelyExternal)
{
    public string Text => Bus + (LikelyExternal ? " • Removable / port device" : " • Built-in or external not verified");
}

// Work from PnP topology, not a whitelist of USB device classes. Only present nodes are supplied.
public static class PeripheralTopology
{
    private static bool IsUsb(string id) => id.StartsWith(@"USB\", StringComparison.OrdinalIgnoreCase) &&
        !id.StartsWith(@"USB\ROOT_HUB", StringComparison.OrdinalIgnoreCase);
    private static bool RootHub(string id) => id.StartsWith(@"USB\ROOT_HUB", StringComparison.OrdinalIgnoreCase);
    private static bool ClassIs(PeripheralNode node, string value) => node.DeviceClass.Equals(value, StringComparison.OrdinalIgnoreCase);
    private static bool Removable(PeripheralNode node) => (node.Capabilities.GetValueOrDefault() & 4u) != 0 || node.RemovalPolicy is 2 or 3;
    // The USB device itself, not one interface of a composite device.
    public static bool IsPhysicalUsbDevice(string id) => id.StartsWith(@"USB\VID_", StringComparison.OrdinalIgnoreCase) &&
        !id.Contains("&MI_", StringComparison.OrdinalIgnoreCase);
    // Child nodes that belong to one USB device. Other buses (e.g. Bluetooth) must not inherit their adapter's name.
    public static bool IsUsbFunction(string id) => id.StartsWith(@"USB\VID_", StringComparison.OrdinalIgnoreCase) && !IsPhysicalUsbDevice(id) ||
        new[] { @"HID\", @"USBSTOR\", @"USBPRINT\", @"FTDIBUS\" }.Any(prefix => id.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
    public static PeripheralConnection? Resolve(PeripheralNode node, IReadOnlyDictionary<uint, PeripheralNode> nodes, string? port)
    {
        if (RootHub(node.Id)) return null;
        if (port is not null) return new("COM / LPT", true);
        var visited = new HashSet<uint>();
        PeripheralNode? current = node;
        bool usb = false, removable = false;
        while (current is not null && visited.Add(current.Key))
        {
            if (RootHub(current.Id)) break;
            if (IsUsb(current.Id) || current.Id.StartsWith(@"USBSTOR\", StringComparison.OrdinalIgnoreCase) ||
                current.Id.StartsWith(@"FTDIBUS\", StringComparison.OrdinalIgnoreCase))
            {
                usb = true;
                removable |= Removable(current);
            }
            // A removable USB function or child can be evidence as well.
            if (usb && Removable(current)) removable = true;
            current = current.Parent is uint key && nodes.TryGetValue(key, out var next) ? next : null;
        }
        if (usb) return new("USB", removable || Removable(node));
        if (ClassIs(node,"Monitor") || node.Id.StartsWith(@"DISPLAY\",StringComparison.OrdinalIgnoreCase))
            return new("Display", Removable(node));
        if (ClassIs(node,"Ports") || ClassIs(node,"Modem"))
            return new("Serial / legacy port", Removable(node));
        // Some hot-plug devices (e.g. Thunderbolt) are enumerated on PCI.
        if (node.Id.StartsWith(@"PCI\",StringComparison.OrdinalIgnoreCase) && Removable(node))
            return new("Hot-plug bus", true);
        // Without USB ancestry, a HID or keyboard/mouse may be I2C, Bluetooth or internal.
        if (node.Id.StartsWith(@"HID\",StringComparison.OrdinalIgnoreCase) || ClassIs(node,"HIDClass") ||
            ClassIs(node,"Keyboard") || ClassIs(node,"Mouse"))
            return new("Input / transport uncertain", false);
        return null;
    }
}
