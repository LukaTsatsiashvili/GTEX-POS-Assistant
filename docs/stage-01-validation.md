# Stage 01 — Windows discovery proof of concept

Run from the repository root using Windows PowerShell 5.1 (not WSL):

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\Get-PosPorts.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\Get-PosPorts.ps1 -Today
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\Get-PosPorts.ps1 -SortBy LastArrival
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\Get-PosPorts.ps1 -IncludeDisconnected
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\Get-PosPorts.ps1 -Watch
```

Bypass applies only to the launched process; the script performs read-only queries. Do not change company-wide execution policy. Start without elevation; note any permission issue.

## Acceptance checklist
- [ ] Existing COM numbers match Device Manager.
- [ ] Plug in a USB virtual COM device: the new port appears; disconnect: removal appears.
- [ ] Reconnect: observe the port and last-arrival value separately from first-install date.
- [ ] Today filter selects first-install date in the workstation's local calendar day; unknown dates are excluded.
- [ ] Disconnected devices are not shown by default; history is opt-in.
- [ ] USB HID or printer without COM does not produce a fictitious COM number.
- [ ] APEX is unaffected; no serial handle is opened.
- [ ] Compare any OS-listed unmapped ports with Device Manager.

## Known boundaries
This is a diagnostic prototype, not the Avalonia application. It uses the Ports setup class, read-only device registry PortName, and a clearly marked friendly-name fallback. SerialPort.GetPortNames is a secondary registry-backed listing, not proof of a working port or a present peripheral; it can include stale entries. Ports published outside the Ports class may be unmapped. Missing/inaccessible dates stay null. The watcher compares snapshots; quick plug/unplug events can be missed. Physical RS232 port attachment might not change PnP inventory. No full device history is reconstructed.

Next implementation: native C# discovery using GUID_DEVINTERFACE_COMPORT, SetupAPI and configuration-manager notifications; preserve separate first-install and last-arrival timestamps. Other devices / driver issues are a later diagnostic feature. No private machine data should be committed or pasted without redaction.

References:
- https://learn.microsoft.com/windows-hardware/drivers/install/guid-devinterface-comport
- https://learn.microsoft.com/windows-hardware/drivers/install/devpkey-device-firstinstalldate
- https://learn.microsoft.com/windows-hardware/drivers/install/devpkey-device-installdate
