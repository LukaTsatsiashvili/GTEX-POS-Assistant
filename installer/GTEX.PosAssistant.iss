#ifndef AppVersion
  #define AppVersion "0.9.0"
#endif
#define AppName "GTEX POS Assistant"
#define AppExe "GTEX POS Assistant.exe"

[Setup]
AppId={{974A9F78-4ECF-4DF1-9286-7E9F0AD3423E}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=GTEX
DefaultDirName={localappdata}\Programs\GTEX POS Assistant
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
MinVersion=10.0
OutputDir=..\artifacts\release
OutputBaseFilename=GTEX-POS-Assistant-{#AppVersion}-win-x64-setup
SetupIconFile=..\src\GTEX.PosAssistant\Assets\pos-assistant.ico
UninstallDisplayIcon={app}\{#AppExe}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: unchecked

[Files]
Source: "..\artifacts\portable\win-x64\{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\artifacts\portable\win-x64\*.txt"; DestDir: "{app}"; Flags: ignoreversion skipifsourcedoesntexist

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "Launch {#AppName}"; Flags: nowait postinstall skipifsilent
