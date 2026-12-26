; Installeert Nano mixer voor de huidige gebruiker, zonder beheerdersrechten.
#ifndef AppVersion
  #error Geef de versie mee met /DAppVersion=
#endif

[Setup]
AppId={{6E0B6C0B-3B7B-4E0E-9C55-6B1B0A6F2C41}
AppName=Nano mixer
AppVersion={#AppVersion}
AppPublisher=Nano mixer
DefaultDirName={autopf}\Nano mixer
DisableDirPage=yes
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
SetupIconFile=..\src\NanoMixer.App\Assets\icon.ico
UninstallDisplayIcon={app}\NanoMixer.exe
OutputDir=..\publish
OutputBaseFilename=NanoMixer-Setup
WizardStyle=modern
; De app sluit zichzelf netjes af, zie SluitNanoMixer.
CloseApplications=no
; De exe is zelf al ingepakt.
Compression=none

[Languages]
Name: "nl"; MessagesFile: "compiler:Languages\Dutch.isl"

[Tasks]
Name: "autostart"; Description: "Starten met Windows"
Name: "bureaublad"; Description: "Snelkoppeling op het bureaublad"; Flags: unchecked

[Files]
Source: "..\publish\NanoMixer.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\Nano mixer"; Filename: "{app}\NanoMixer.exe"
Name: "{autodesktop}\Nano mixer"; Filename: "{app}\NanoMixer.exe"; Tasks: bureaublad

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "NanoMixer"; ValueData: """{app}\NanoMixer.exe"" --tray"; Tasks: autostart
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "NanoMixer"; Flags: uninsdeletevalue dontcreatekey

[Run]
Filename: "{app}\NanoMixer.exe"; Description: "Nano mixer starten"; Flags: postinstall nowait skipifsilent

[Code]
procedure SluitNanoMixer(Exe: String);
var
  Code: Integer;
begin
  { Eerst netjes, zodat gedempte apps weer geluid krijgen en de instellingen bewaard zijn. }
  if FileExists(Exe) then
    Exec(Exe, '--quit', '', SW_HIDE, ewWaitUntilTerminated, Code);
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM NanoMixer.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  { De nieuwe exe gebruiken: een oudere versie kent --quit niet en zou gewoon starten. }
  ExtractTemporaryFile('NanoMixer.exe');
  SluitNanoMixer(ExpandConstant('{tmp}\NanoMixer.exe'));
  Result := '';
end;

procedure CurUninstallStepChanged(Step: TUninstallStep);
begin
  if Step = usUninstall then
    SluitNanoMixer(ExpandConstant('{app}\NanoMixer.exe'));
end;
