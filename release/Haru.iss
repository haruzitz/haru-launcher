#define AppVersion ReadIni(SourcePath + "\..\.pack\version.ini", "Build", "Version")
[Setup]
AppId={{17F74195-282A-4C18-90F8-17412BF1484E}
AppName=Haru Launcher
AppVersion={#AppVersion}
AppPublisher=haruzitz
AppPublisherURL=https://github.com/haruzitz/haru-launcher
DefaultDirName={localappdata}\Programs\Haru Launcher
DefaultGroupName=Haru Launcher
DisableDirPage=no
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
WizardStyle=modern
ShowLanguageDialog=yes
LanguageDetectionMethod=none
OutputDir=..\distribution
OutputBaseFilename=HaruLauncherSetup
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
Name: "{userprograms}\Haru Launcher"; Filename: "{app}\Haru Launcher.exe"; WorkingDir: "{app}"
Name: "{userdesktop}\Haru Launcher"; Filename: "{app}\Haru Launcher.exe"; WorkingDir: "{app}"; Tasks: desktopicon
[Run]
Filename: "{app}\Haru Launcher.exe"; Description: "{cm:LaunchProgram,Haru Launcher}"; Flags: nowait postinstall skipifsilent
