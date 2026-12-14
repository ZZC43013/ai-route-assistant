[Setup]
AppId=ZZC43013.AIRoute
AppName=AI Route
AppVersion={#BuildVersion}
AppPublisher=ZZC43013
AppPublisherURL=https://github.com/ZZC43013/ai-route-assistant
DefaultDirName={localappdata}\Programs\AIRoute
DefaultGroupName=AI Route
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
DisableProgramGroupPage=yes
OutputDir={#OutputRoot}
OutputBaseFilename=AIRoute-{#BuildVersion}-win-x64-Setup
SetupIconFile=..\ui\logo.ico
UninstallDisplayIcon={app}\AIRoute.exe
WizardStyle=modern
Compression=zip
SolidCompression=no
CloseApplications=no
AppMutex=Local\AI_Router_Codex_Antigravity
[Tasks]
Name: desktopicon; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked
[Files]
Source: "{#SourceRoot}\AIRoute.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SourceRoot}\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SourceRoot}\README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SourceRoot}\CHANGELOG.md"; DestDir: "{app}"; Flags: ignoreversion
[Icons]
Name: "{group}\AI Route"; Filename: "{app}\AIRoute.exe"
Name: "{userdesktop}\AI Route"; Filename: "{app}\AIRoute.exe"; Tasks: desktopicon
[Run]
Filename: "{app}\AIRoute.exe"; Description: "Launch AI Route"; Flags: postinstall skipifsilent nowait
[Code]
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var S: String;
begin
 if CurUninstallStep = usUninstall then
 if RegQueryStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run','AIRoute',S) then
 if CompareText(S, '"' + ExpandConstant('{app}\AIRoute.exe') + '"') = 0 then
 RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run','AIRoute');
end;

