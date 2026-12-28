; Inno Setup 6 Script for "How the Rabbit Lost Its Long Tail" (No GodKeys Release Build)
; Generated for GAME_rabbit_Build_NoGodKeys

#define MyAppName "How the Rabbit Lost Its Long Tail"
#define MyAppShortName "HowTheRabbitLostItsLongTail"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "GAME_rabbit Team"
#define MyAppExeName "GAME_rabbit.exe"
#define BuildSourceDir "..\..\GAME_rabbit_Build_NoGodKeys"

[Setup]
AppId={{B8F4E9A1-6C3D-4F2A-9B1E-7A5C8D2E3F41}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
AllowNoIcons=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=output
OutputBaseFilename={#MyAppShortName}_NoGodKeys_Setup_v{#MyAppVersion}
SetupIconFile=assets\app_icon.ico
UninstallDisplayIcon={app}\app_icon.ico
WizardStyle=modern
WizardImageFile=assets\wizard_large.bmp
WizardSmallImageFile=assets\wizard_small.bmp
WizardImageStretch=yes
Compression=lzma2/fast
LZMANumBlockThreads=4
SolidCompression=no
DisableProgramGroupPage=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
; Game build files (excluding Unity debug backup folder)
Source: "{#BuildSourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "*BackUpThisFolder_ButDontShipItWithYourGame*,*BackUpThisFolder_ButDontShipItWithYourGame*\*"
; Custom application icon for shortcuts and Add/Remove Programs
Source: "assets\app_icon.ico"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; IconFilename: "{app}\app_icon.ico"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; IconFilename: "{app}\app_icon.ico"; Tasks: desktopicon
Name: "{autoprograms}\Uninstall {#MyAppName}"; Filename: "{uninstallexe}"

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent
