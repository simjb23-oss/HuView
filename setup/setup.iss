; 휴뷰 설치 마법사 (Inno Setup 6) — ISCC setup.iss   (한국어 · English · 中文)
#define Ver "1.2"

[Setup]
AppId={{3F9A6C1D-72B4-4E58-A1D0-6B5E0C8D4A17}
AppName={cm:AppTitle}
AppVersion={#Ver}
AppVerName={cm:AppTitle} {#Ver}
AppPublisher=Hurom
VersionInfoVersion={#Ver}.0.0
VersionInfoCompany=Hurom
VersionInfoDescription=HuView Setup
DefaultDirName={localappdata}\Programs\HuView
DefaultGroupName={cm:AppTitle}
PrivilegesRequired=lowest
OutputDir=out
OutputBaseFilename=HuView_Setup
SetupIconFile=..\icon\huview.ico
UninstallDisplayIcon={app}\HuView.exe
UninstallDisplayName={cm:AppTitle}
WizardStyle=modern
Compression=lzma2
SolidCompression=yes
CloseApplications=force
DisableProgramGroupPage=yes
ShowLanguageDialog=auto

[Languages]
Name: "ko"; MessagesFile: "compiler:Languages\Korean.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "zh"; MessagesFile: "i18n\zh.isl"

[CustomMessages]
ko.AppTitle=휴뷰
en.AppTitle=HuView
zh.AppTitle=休看图
ko.TaskDesktop=바탕화면에 바로가기 만들기
en.TaskDesktop=Create a desktop shortcut
zh.TaskDesktop=创建桌面快捷方式
ko.RunNow=휴뷰 바로 실행
en.RunNow=Launch HuView now
zh.RunNow=立即运行休看图

[Tasks]
Name: "desktopicon"; Description: "{cm:TaskDesktop}"

[Files]
Source: "..\HuView.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\HuView3D.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\step2stl.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{cm:AppTitle}"; Filename: "{app}\HuView.exe"
Name: "{autodesktop}\{cm:AppTitle}"; Filename: "{app}\HuView.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\HuView.exe"; Description: "{cm:RunNow}"; Flags: nowait postinstall skipifsilent
