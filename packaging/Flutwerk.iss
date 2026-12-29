; Installationsprogramm für Windows, gebaut mit Inno Setup 6. Braucht keine Administratorrechte.
[Setup]
AppId={{6E0C3A52-7F41-4B1D-9C55-FA2C8E3B7D10}
AppName=Flutwerk
AppVersion={#Version}
AppPublisher=Flutwerk
DefaultDirName={autopf}\Flutwerk
DefaultGroupName=Flutwerk
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputBaseFilename=Flutwerk-Windows-Setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\Flutwerk.exe

[Languages]
Name: "de"; MessagesFile: "compiler:Languages\German.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"

[Files]
Source: "{#Quelle}\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion

[Icons]
Name: "{autoprograms}\Flutwerk"; Filename: "{app}\Flutwerk.exe"
Name: "{autodesktop}\Flutwerk"; Filename: "{app}\Flutwerk.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\Flutwerk.exe"; Description: "{cm:LaunchProgram,Flutwerk}"; Flags: nowait postinstall skipifsilent
