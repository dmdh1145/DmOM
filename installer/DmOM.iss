#define AppName "DmOM"
#define AppVersion "2.6.0"
#define AppPublisher "DmDh"
#define AppExe "DmOM.exe"

[Setup]
AppId={{8E1B5C7A-3F2D-4A61-9C1E-7B0D5A2F9C34}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#AppPublisher}
DefaultDirName={localappdata}\Programs\DmOM
DefaultGroupName=DmOM
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=I:\DmOM-Release
OutputBaseFilename=DmOM-Setup-{#AppVersion}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\{#AppExe}
LicenseFile=I:\DmOM\LICENSE
SetupLogging=yes

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional tasks:"; Flags: unchecked
Name: "autostart"; Description: "Start DmOM when Windows starts"; GroupDescription: "Additional tasks:"; Flags: unchecked

[Files]
Source: "I:\DmOM\dist\DmOM-win-x64\*"; DestDir: "{app}"; Flags: recursesubdirs createallsubdirs ignoreversion
Source: "I:\DmOM\runtime\tor\*"; DestDir: "{app}\runtime\tor"; Flags: recursesubdirs createallsubdirs ignoreversion
Source: "I:\DmOM\runtime\caddy\*"; DestDir: "{app}\runtime\caddy"; Flags: recursesubdirs createallsubdirs ignoreversion
Source: "I:\DmOM\tools\mkp224o\*"; DestDir: "{app}\runtime\mkp224o"; Flags: recursesubdirs createallsubdirs ignoreversion
Source: "I:\DmOM\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "I:\DmOM\README.md"; DestDir: "{app}"; Flags: ignoreversion isreadme

[Icons]
Name: "{group}\DmOM"; Filename: "{app}\{#AppExe}"
Name: "{userdesktop}\DmOM"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "DmOM"; ValueData: """{app}\{#AppExe}"""; Flags: uninsdeletevalue; Tasks: autostart

[Run]
Filename: "{app}\{#AppExe}"; Description: "Launch DmOM"; Flags: nowait postinstall skipifsilent