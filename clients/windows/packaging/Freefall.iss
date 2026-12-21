; Freefall for Windows: the desktop app (Freefall.exe), the Rust engine and the
; bundled brain, as an EXE installer (Inno Setup 6).
;
; build-msi.ps1 stages the engine, the brain and the launchers into out\stage.
; The desktop app is the published single-file build in dist\windows-ui.
; Build from this folder:  ISCC.exe Freefall.iss
; Output: out\Freefall-Setup-<version>-x64.exe

#define AppName "Freefall"
#define AppVersion "0.3.0"
#define AppPublisher "Freefall"
#define AppURL "https://github.com/walidboulanouar/freefall"

[Setup]
AppId={{8CE23E8A-4ACA-422D-93C7-FC73103F1D20}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL={#AppURL}
AppSupportURL={#AppURL}/issues
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=out
OutputBaseFilename=Freefall-Setup-{#AppVersion}-x64
SetupIconFile=..\..\windows-ui\Assets\freefall.ico
LicenseFile=..\..\..\LICENSE
UninstallDisplayIcon={app}\Freefall.exe
UninstallDisplayName={#AppName}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a &desktop shortcut"; GroupDescription: "Additional icons:"; Flags: unchecked

[Files]
; The desktop app: a self-contained single file, no .NET runtime needed.
Source: "..\..\..\dist\windows-ui\Freefall.exe"; DestDir: "{app}"; Flags: ignoreversion
; The engine (bin\freefall-windows.exe), the brain (brain\python\...), the
; launchers and LICENSE.txt, staged by build-msi.ps1.
Source: "out\stage\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\Freefall.exe"
Name: "{group}\Uninstall {#AppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\Freefall.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\Freefall.exe"; Description: "Launch {#AppName}"; Flags: nowait postinstall skipifsilent
