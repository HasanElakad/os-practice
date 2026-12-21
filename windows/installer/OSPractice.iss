; Inno Setup script for KernelLab. Built by windows/build.ps1 from the self-contained publish output.
; Installs per user (no administrator prompt) into %LOCALAPPDATA%\Programs\KernelLab.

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
AppName=KernelLab
AppVersion={#AppVersion}
AppPublisher=Hasan Mohamed Othman and Kamal Fathalla
AppPublisherURL=https://github.com/HasanElakad/os-practice
AppSupportURL=https://github.com/HasanElakad/os-practice/issues
DisableWelcomePage=no
DisableDirPage=no
DisableReadyPage=no
AppComments=Interactive Operating Systems practice exercises.
DefaultDirName={localappdata}\Programs\KernelLab
DefaultGroupName=KernelLab
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir={#OutputDir}
OutputBaseFilename=KernelLab-Setup
SetupIconFile=..\OSPractice.App\Assets\AppIcon.ico
UninstallDisplayIcon={app}\KernelLab.exe
UninstallDisplayName=KernelLab
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
MinVersion=10.0.17763

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\KernelLab"; Filename: "{app}\KernelLab.exe"
Name: "{autodesktop}\KernelLab"; Filename: "{app}\KernelLab.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\KernelLab.exe"; Description: "{cm:LaunchProgram,KernelLab}"; Flags: nowait postinstall skipifsilent
