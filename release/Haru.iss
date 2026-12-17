#define AppVersion ReadIni(SourcePath + "\..\.pack\version.ini", "Build", "Version")
[Setup]
AppId={{17F74195-282A-4C18-90F8-17412BF1484E}
AppName=Six Apples
AppVersion={#AppVersion}
AppPublisher=haruzitz
AppPublisherURL=https://github.com/haruzitz/six-apples-launcher
DefaultDirName={localappdata}\Programs\Six Apples Launcher
DefaultGroupName=Six Apples
DisableDirPage=no
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
WizardStyle=modern
ShowLanguageDialog=yes
LanguageDetectionMethod=none
OutputDir=..
OutputBaseFilename=SixApplesLauncherSetup
SetupIconFile=..\web\assets\haru.ico
UninstallDisplayIcon={app}\Haru Launcher.exe
Compression=lzma2
SolidCompression=yes
VersionInfoVersion={#AppVersion}
CloseApplications=yes
RestartApplications=no
[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"
[Files]
Source: "..\.pack\payload\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs
[Icons]
Name: "{userprograms}\Six Apples"; Filename: "{app}\Haru Launcher.exe"; WorkingDir: "{app}"
Name: "{userdesktop}\Six Apples"; Filename: "{app}\Haru Launcher.exe"; WorkingDir: "{app}"; Tasks: desktopicon
[Run]
Filename: "{app}\Haru Launcher.exe"; Description: "{cm:LaunchProgram,Six Apples}"; Flags: nowait postinstall skipifsilent
