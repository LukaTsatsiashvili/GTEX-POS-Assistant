# Stages 02–05 — Desktop MVP

Windows 10/11 (supported OS/architecture) and .NET 10 SDK for development. No administrator elevation expected for normal reads; validate on target hardware.

From repository root:
```powershell
dotnet --version
dotnet run --project src/GTEX.PosAssistant/GTEX.PosAssistant.csproj
dotnet run --project tests/GTEX.PosAssistant.Tests/GTEX.PosAssistant.Tests.csproj
dotnet build src/GTEX.PosAssistant/GTEX.PosAssistant.csproj -c Release
```

## Validation
- On the laptop: connected view empty when no ports; All devices shows historical ports; compare dates against Stage 01 probe.
- Search by COM or friendly name, numeric sort, unknown date ordering, today filters, selection and Copy COM.
- On test POS hardware: attach/remove/reconnect a USB serial device; verify automatic refresh, session activity and APEX unaffected.
- Disable auto refresh, verify manual refresh works. Never unplug equipment from an active register.

## Boundaries
Native SetupAPI device-info sets cover the Ports setup class and COM interface class; port names come from read-only device registry (friendly-name hint fallback). OS SERIALCOMM listing is a secondary cross-check and may contain stale or unmapped entries; these are explicitly labelled, not claimed present. No port handles are opened. Device dates are optional UTC FILETIME values displayed in local time. No physical peripheral identity is inferred from an existing RS232 connector.

This MVP polls snapshots every three seconds after the preceding scan finishes; intermediate changes may be missed and events reflect observation time. Native notifications, other-device/driver diagnostics, packaging, full MVVM binding and hardware acceptance are follow-ups. Session activity is not persisted. The UI uses a small code-behind controller and a separate pure query model to minimize dependencies.

Avalonia 11.3.9 is pinned for reproducible restore. No Windows execution is claimed until tested locally.
