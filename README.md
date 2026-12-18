# GTEX POS Assistant

A Windows desktop utility for discovering COM ports during POS setup.

## Scope
- C# / .NET 10 / Avalonia UI (planned).
- COM-first, offline, read-only discovery; never open serial ports or modify APEX configuration.
- Separate first installation, last arrival and observed session events. Missing timestamps remain unknown.
- Other USB devices and driver issues are secondary diagnostics; no synthetic COM ports or automatic driver installation.

## Development
1. Validate device discovery and timestamps on Windows with real hardware.
2. Build native C# discovery and monitoring services.
3. Add a minimal Avalonia UI with filtering, sorting and COM copy.
4. Validate on POS workstations and publish a portable build.

`main` is stable; `develop` is the integration branch; feature branches are reviewed via pull requests.

Do not commit workstation reports, credentials or device instance identifiers.
