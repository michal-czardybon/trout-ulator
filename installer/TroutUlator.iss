; Inno Setup script for Trout-ulator.
; Build with build-installer.ps1, which publishes (and signs) the app before running ISCC.

#define AppName "Trout-ulator"
#define AppAuthor "Michał Czardybon"
#define AppExe "TroutUlator.exe"
#define AppUrl "https://github.com/michal-czardybon/trout-ulator"
#define SourceExe "..\publish\win-x64\" + AppExe
#define FileVersion GetFileVersion(SourceExe)
#if FileVersion == ""
  #error Publish the application first (publish\win-x64\TroutUlator.exe is missing).
#endif
; Three-part version (1.0.0): the fourth part of the file version is dropped.
#define AppVersion Copy(FileVersion, 1, RPos(".", FileVersion) - 1)

[Setup]
AppId={{840D02D5-02FA-48CC-A914-910AD13B513D}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppAuthor}
AppPublisherURL={#AppUrl}
VersionInfoCompany={#AppAuthor}
VersionInfoCopyright=© {#AppAuthor}
VersionInfoVersion={#AppVersion}
DefaultDirName={autopf}\{#AppName}
DisableProgramGroupPage=yes
; Per-user install by default (no administrator rights needed); the user can choose "for all users".
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\artifacts\installer
OutputBaseFilename=TroutUlator-{#AppVersion}-setup
SetupIconFile=..\src\TroutUlator.App\Assets\app.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
CloseApplicationsFilter={#AppExe}
#ifdef SIGN
; build-installer.ps1 passes /DSIGN and the "troutsign" tool (/Stroutsign=…): Inno Setup signs the uninstaller and the
; setup program with it. The packed TroutUlator.exe is signed by the script before compiling.
SignTool=troutsign
SignedUninstaller=yes
#endif

[Languages]
Name: "polish"; MessagesFile: "compiler:Languages\Polish.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SourceExe}"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Registry]
; "TroutUlator" from Win+R and other programs.
Root: HKA; Subkey: "Software\Microsoft\Windows\CurrentVersion\App Paths\{#AppExe}"; ValueType: string; ValueName: ""; ValueData: "{app}\{#AppExe}"; Flags: uninsdeletekey

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent
