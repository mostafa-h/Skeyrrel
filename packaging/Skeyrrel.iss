#ifndef AppVersion
  #define AppVersion "0.2.0"
#endif
#ifndef PublishDir
  #error PublishDir must point to the published application directory
#endif
#ifndef ArtifactDir
  #define ArtifactDir "..\artifacts"
#endif

[Setup]
AppId={{25722ADC-6B8E-491B-B265-53F1FC35685E}
AppName=Skeyrrel
AppVersion={#AppVersion}
AppPublisher=mostafa-h
AppPublisherURL=https://github.com/mostafa-h/Skeyrrel
AppSupportURL=https://github.com/mostafa-h/Skeyrrel/issues
DefaultDirName={localappdata}\Programs\Skeyrrel
DefaultGroupName=Skeyrrel
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.14393
DisableProgramGroupPage=yes
OutputDir={#ArtifactDir}
OutputBaseFilename=Skeyrrel-Setup-v{#AppVersion}
SetupIconFile=..\src\Skeyrrel.App\Assets\skeyrrel.ico
UninstallDisplayIcon={app}\Skeyrrel.exe
LicenseFile=..\LICENSE
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
; Matches the name the app holds while it runs, so setup can ask to close it first.
AppMutex=Skeyrrel.Tray
CloseApplications=yes
RestartApplications=no

[Files]
Source: "{#PublishDir}\Skeyrrel.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "QUICKSTART.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\Skeyrrel"; Filename: "{app}\Skeyrrel.exe"

[Run]
Filename: "{app}\Skeyrrel.exe"; Description: "Launch Skeyrrel"; Flags: nowait postinstall skipifsilent

[Code]
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  RegisteredPath: String;
begin
  if (CurUninstallStep = usUninstall) and
     RegQueryStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'Skeyrrel', RegisteredPath) and
     (CompareText(RegisteredPath, '"' + ExpandConstant('{app}\Skeyrrel.exe') + '"') = 0) then
    RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'Skeyrrel');
end;
