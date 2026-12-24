[Setup]
AppId=DeskPartitions.User
AppName=DeskPartitions
AppVersion={#AppVer}
AppPublisher=billowssun
AppPublisherURL=https://github.com/billowssun/DeskPartitions
DefaultDirName={localappdata}\Programs\DeskPartitions
PrivilegesRequired=lowest
DisableProgramGroupPage=yes
WizardStyle=modern
SetupIconFile=build\app.ico
UninstallDisplayIcon={app}\DeskPartitions.exe
OutputDir=dist
OutputBaseFilename=DeskPartitions-v{#AppVer}-Setup
Compression=lzma2
SolidCompression=yes
AppMutex=Local\DeskPartitions.Main
CloseApplications=no
ChangesAssociations=no

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: unchecked

[Files]
Source: "build\DeskPartitions.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"
Source: "README.md"; DestDir: "{app}"

[Icons]
Name: "{userprograms}\DeskPartitions"; Filename: "{app}\DeskPartitions.exe"
Name: "{userdesktop}\DeskPartitions"; Filename: "{app}\DeskPartitions.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\DeskPartitions.exe"; Description: "Launch DeskPartitions"; Flags: postinstall nowait skipifsilent

[Code]
procedure CurUninstallStepChanged(Step: TUninstallStep);
var
  Key, Entry, Value: String;
begin
  if Step <> usUninstall then Exit;
  Key := 'Software\Microsoft\Windows\CurrentVersion\Run';
  Entry := #26700#38754#20998#21306;
  if RegQueryStringValue(HKCU, Key, Entry, Value) then
    if CompareText(Value, '"' + ExpandConstant('{app}\DeskPartitions.exe') + '"') = 0 then
      RegDeleteValue(HKCU, Key, Entry);
end;
