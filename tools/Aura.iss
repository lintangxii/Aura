[Setup]
AppId=lintangxii.Aura
AppName=Aura
AppVersion={#ReleaseVersion}
AppPublisher=lintangxii
AppPublisherURL=https://github.com/lintangxii/Aura
DefaultDirName={localappdata}\Programs\Aura
DefaultGroupName=Aura
DisableProgramGroupPage=yes
AllowNoIcons=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
UninstallDisplayIcon={app}\Aura.exe
OutputDir={#Output}
OutputBaseFilename=Aura-{#ReleaseVersion}-Setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=no
RestartApplications=no
DisableWelcomePage=no

[Messages]
WelcomeLabel2=Install Aura for this Windows account. Exit Aura before upgrading. New profiles start at sign-in after the first launch. Change this in Settings > Desktop.

[Files]
Source: "{#Payload}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{userprograms}\Aura"; Filename: "{app}\Aura.exe"; WorkingDir: "{app}"

[Run]
Filename: "{app}\Aura.exe"; WorkingDir: "{app}"; Description: "Open Aura"; Flags: postinstall nowait skipifsilent

[Code]
procedure CurUninstallStepChanged(Step: TUninstallStep);
var
  Cmd, Expected: String;
begin
  if Step = usPostUninstall then begin
    Expected := '"' + ExpandConstant('{app}\Aura.exe') + '" --startup';
    if RegQueryStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'AuraWall', Cmd) then
      if CompareText(Cmd, Expected) = 0 then
        RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'AuraWall');
  end;
end;
