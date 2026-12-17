; Traffic Wonder - PC Edition :: Inno Setup 6 installer script
;
; Build (from the repo root, after build.ps1 has published dist\TrafficWonder):
;   iscc /DMyAppVersion=1.0.0 installer\TrafficWonder.iss
; or simply:
;   build.cmd -Installer
;
; Output: dist\TrafficWonder-Setup-<version>.exe
;
; Per-user install by default (no admin prompt). The player's save file lives in
; %APPDATA%\TrafficWonder\save.json and is left untouched by uninstall.

#ifndef MyAppVersion
  #define MyAppVersion "1.0.0"
#endif

#define MyAppName "Traffic Wonder"
#define MyAppFullName "Traffic Wonder - PC Edition"
#define MyAppPublisher "Naitik Varshney"
#define MyAppURL "https://github.com/Naitik571/traffic-wonder-pc"
#define MyAppExeName "TrafficWonder.exe"
#define MyAppId "{{78723965-4B92-4AEC-BAAA-598C89BE2E7D}"

[Setup]
AppId={#MyAppId}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppFullName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}/releases
VersionInfoVersion={#MyAppVersion}
VersionInfoProductName={#MyAppFullName}
VersionInfoProductVersion={#MyAppVersion}
VersionInfoDescription={#MyAppFullName} Setup
VersionInfoCompany={#MyAppPublisher}
DefaultDirName={autopf}\TrafficWonder
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
DisableWelcomePage=no
AllowNoIcons=yes
LicenseFile=..\LICENSE
OutputDir=..\dist
OutputBaseFilename=TrafficWonder-Setup-{#MyAppVersion}
SetupIconFile=..\app\TrafficWonder\app.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppFullName}
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
MinVersion=10.0.17763

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
Name: "launchapp"; Description: "Launch {#MyAppName} when setup finishes"; GroupDescription: "After install:"

[Files]
; The self-contained published build (exe + bundled .NET 8 runtime + data\).
; A local "save" folder is never shipped, so a fresh install always starts clean.
Source: "..\dist\TrafficWonder\*"; DestDir: "{app}"; Excludes: "save,save\*,*.pdb"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; Comment: "{#MyAppFullName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; Comment: "{#MyAppFullName}"; Tasks: desktopicon
Name: "{autoprograms}\Uninstall {#MyAppName}"; Filename: "{uninstallexe}"; Comment: "Remove {#MyAppFullName}"

[Run]
Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; Description: "Launch {#MyAppName}"; Flags: nowait postinstall skipifsilent; Tasks: launchapp
