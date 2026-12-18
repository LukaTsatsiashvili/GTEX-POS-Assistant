# Stage 06–07 — Advanced filters and diagnostics

- Existing COM discovery and polling unchanged. The date-range filters use inclusive workstation-local dates; first install and arrival are independent. Format DD.MM.YYYY, either bound optional, at least one required, unknown dates excluded. Both date sorts support oldest/newest with unknown dates last.
- Diagnostics is an on-demand read-only modal window using shared UI. It enumerates present USB/HID/FTDIBUS nodes and Ports, Modem, Printer, PrintQueue classes, including composite components. Windows CM_Get_DevNode_Status supplies problem codes; unknown status remains unknown. No COM mapped to a node is not an error or proof of lack of serial support. COM mappings are exact device-instance matches from the registry-based scan, not inherited from parents. No port communication or device configuration changes.
- Diagnostics refresh is manual; normal COM polling remains unchanged. Native event notifications and physical hardware acceptance still pending.

## Validation
1. Run core checks and desktop build. Open the app, All devices, newest/oldest date sort.
2. Select Installed date range; try 01.01.2025 to 31.12.2026, single-ended range, reversed dates, invalid date and empty inputs. Compare Arrival date range.
3. Open Diagnostics; search, Issues only, Refresh and close. No-COM devices must not count as problems unless Windows reports one. On target hardware compare with Device Manager, including a known driver issue if available. No driver installation or communication test.
4. Check UI at minimum width, modal title bar, normal COM screen state retained on close. Use spare hardware rather than disconnecting an active register.

API reference: https://learn.microsoft.com/windows/win32/api/cfgmgr32/nf-cfgmgr32-cm_get_devnode_status
