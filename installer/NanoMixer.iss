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
ShowLanguageDialog=yes
; Op de eerste pagina staat dat de app met AI gemaakt is.
DisableWelcomePage=no
; De app sluit zichzelf netjes af, zie SluitNanoMixer.
CloseApplications=no
; De exe is zelf al ingepakt.
Compression=none

[Languages]
; Engels staat voorop: dat krijgt iedereen van wie de taal hier niet bij staat.
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "nl"; MessagesFile: "compiler:Languages\Dutch.isl"

[Messages]
en.WelcomeLabel2=This will install [name/ver] on your computer.%n%nThis app was made with AI: Claude, by Anthropic, wrote the code. It comes without any warranty.%n%nNano mixer closes by itself during an update. Your settings are kept.
nl.WelcomeLabel2=Hiermee installeer je [name/ver] op je computer.%n%nDeze app is met AI gemaakt: Claude, van Anthropic, schreef de code. Je krijgt er geen garantie op.%n%nBij het bijwerken sluit Nano mixer vanzelf. Je instellingen blijven bewaard.

[CustomMessages]
en.Autostart=Start with Windows
nl.Autostart=Starten met Windows
en.Bureaublad=Desktop shortcut
nl.Bureaublad=Snelkoppeling op het bureaublad
en.Starten=Start Nano mixer
nl.Starten=Nano mixer starten

[Tasks]
Name: "autostart"; Description: "{cm:Autostart}"
Name: "bureaublad"; Description: "{cm:Bureaublad}"; Flags: unchecked

[Files]
Source: "..\publish\NanoMixer.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion
Source: "..\THIRD-PARTY-NOTICES.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\Nano mixer"; Filename: "{app}\NanoMixer.exe"
Name: "{autodesktop}\Nano mixer"; Filename: "{app}\NanoMixer.exe"; Tasks: bureaublad

[Registry]
; De app leest hier de gekozen taal, zie AppLanguage.
Root: HKCU; Subkey: "Software\Nano mixer"; ValueType: string; ValueName: "Language"; ValueData: "{language}"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "NanoMixer"; ValueData: """{app}\NanoMixer.exe"" --tray"; Tasks: autostart
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "NanoMixer"; Flags: uninsdeletevalue dontcreatekey

[Run]
Filename: "{app}\NanoMixer.exe"; Description: "{cm:Starten}"; Flags: postinstall nowait skipifsilent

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
