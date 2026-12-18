# GTEX POS Assistant

A Windows desktop utility for discovering COM ports during POS setup.

## Scope
- C# / .NET 10 / Avalonia UI.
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

## Portable build (Windows x64)

From the repository root with the .NET 10 SDK:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Publish-Portable.ps1
```

Run artifacts/portable/win-x64/GTEX POS Assistant.exe. ZIP and SHA256 checksums are in artifacts/release. No .NET runtime installation is required on target PCs. Native libraries may extract into the user temporary directory.

Optional Inno Setup 6.3+ / 7 installer:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Publish-Portable.ps1 -Installer
```

If detection fails, pass -InnoCompiler with the full ISCC.exe path, or open installer/GTEX.PosAssistant.iss after publishing and compile in Inno Setup. Per-user install, no admin elevation requested. Version 0.9.0 is an unsigned validation build, not a stable release. Test on target hardware before approval. GitHub Actions Portable Windows Build uploads the ZIP artifact.
