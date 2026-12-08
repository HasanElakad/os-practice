; Inno Setup script for OS Practice. Built by windows/build.ps1 from the self-contained publish output.
; Installs per user (no administrator prompt) into %LOCALAPPDATA%\Programs\OS Practice.

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef PublishDir
  #define PublishDir "..\..\dist\windows\publish"
#endif
#ifndef OutputDir
  #define OutputDir "..\..\dist\windows"
#endif

[Setup]
AppId={{6F0B8E3A-4C1D-4B8E-9C55-2E7A0D3F1A42}
AppName=OS Practice
AppVersion={#AppVersion}
AppPublisher=OS Practice course project
AppComments=Interactive Operating Systems practice exercises.
DefaultDirName={localappdata}\Programs\OS Practice
DefaultGroupName=OS Practice
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir={#OutputDir}
OutputBaseFilename=OS Practice Setup
SetupIconFile=..\OSPractice.App\Assets\AppIcon.ico
UninstallDisplayIcon={app}\OSPractice.exe
UninstallDisplayName=OS Practice
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
MinVersion=10.0.17763

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\OS Practice"; Filename: "{app}\OSPractice.exe"
Name: "{autodesktop}\OS Practice"; Filename: "{app}\OSPractice.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\OSPractice.exe"; Description: "{cm:LaunchProgram,OS Practice}"; Flags: nowait postinstall skipifsilent
