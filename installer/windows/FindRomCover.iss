; Inno Setup script for the Windows installers.
;
; The release workflow passes the values with /D:
;   /DMyVersion=3.6.1 /DMyRid=win-x64 /DMyArch=x64compatible
;   /DMySource=<staged folder> /DMyOutput=<output folder> /DMyIcon=<icon.ico>
;
; ISCC does not expand relative OutputDir against the current directory, so the
; workflow always passes absolute paths.

#ifndef MyVersion
  #define MyVersion "0.0.0"
#endif
#ifndef MyRid
  #define MyRid "win-x64"
#endif
#ifndef MyArch
  #define MyArch "x64compatible"
#endif
#ifndef MySource
  #define MySource "."
#endif
#ifndef MyOutput
  #define MyOutput "."
#endif
#ifndef MyIcon
  #define MyIcon "icon.ico"
#endif

[Setup]
AppId={{A3F1C6D4-8F2B-4B7E-9C1D-6E5A0B3D7C21}
AppName=FindRomCover
AppVersion={#MyVersion}
AppVerName=FindRomCover {#MyVersion}
AppPublisher=Pure Logic Code
AppPublisherURL=https://www.purelogiccode.com
AppSupportURL=https://github.com/purelogiccode/FindRomCover
AppUpdatesURL=https://github.com/purelogiccode/FindRomCover/releases
DefaultDirName={autopf}\FindRomCover
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
OutputDir={#MyOutput}
OutputBaseFilename=release_{#MyVersion}_{#MyRid}_setup
SetupIconFile={#MyIcon}
UninstallDisplayIcon={app}\FindRomCover.exe
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed={#MyArch}
ArchitecturesInstallIn64BitMode={#MyArch}
MinVersion=10.0

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#MySource}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\FindRomCover"; Filename: "{app}\FindRomCover.exe"
Name: "{autodesktop}\FindRomCover"; Filename: "{app}\FindRomCover.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\FindRomCover.exe"; Description: "{cm:LaunchProgram,FindRomCover}"; Flags: nowait postinstall skipifsilent
