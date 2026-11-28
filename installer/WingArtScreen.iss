; WingArt Screen - Windows installer (Inno Setup 6)
; Build:  iscc /DAppVersion=1.0.7 /DArch=x64 installer\WingArtScreen.iss
#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef Arch
  #define Arch "x64"
#endif

[Setup]
AppId={{B7C0E5D2-5A4E-4F7B-9C55-2D1D6C4B7A11}
AppName=WingArt Screen
AppVersion={#AppVersion}
AppPublisher=WingArt Studio
AppPublisherURL=https://t.me/wingartstudio
AppSupportURL=https://t.me/wingartstudio
DefaultDirName={autopf}\WingArt Screen
DefaultGroupName=WingArt Screen
DisableProgramGroupPage=yes
OutputDir=..\dist
OutputBaseFilename=WingArtScreen-Setup-{#Arch}
SetupIconFile=..\host\Assets\wingart.ico
UninstallDisplayIcon={app}\WingArtScreen.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=admin
CloseApplications=force
RestartApplications=no
#if Arch == "x64"
ArchitecturesAllowed=x64
ArchitecturesInstallIn64BitMode=x64
#endif

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: unchecked
Name: "autostart"; Description: "Start WingArt Screen with Windows (in the tray)"; Flags: unchecked

[Files]
Source: "..\stage\{#Arch}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\WingArt Screen"; Filename: "{app}\WingArtScreen.exe"
Name: "{autodesktop}\WingArt Screen"; Filename: "{app}\WingArtScreen.exe"; Tasks: desktopicon

[Registry]
Root: HKLM; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "WingArtScreen"; ValueData: """{app}\WingArtScreen.exe"" --tray"; Flags: uninsdeletevalue; Tasks: autostart

[Run]
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""WingArt Screen"""; Flags: runhidden; StatusMsg: "Preparing firewall..."
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall add rule name=""WingArt Screen"" dir=in action=allow program=""{app}\WingArtScreen.exe"" enable=yes profile=any"; Flags: runhidden; StatusMsg: "Allowing WingArt Screen through the firewall..."
Filename: "{app}\WingArtScreen.exe"; Description: "Launch WingArt Screen"; Flags: nowait postinstall skipifsilent runasoriginaluser

[UninstallRun]
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""WingArt Screen"""; Flags: runhidden; RunOnceId: "DelFirewallRule"
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM WingArtScreen.exe"; Flags: runhidden; RunOnceId: "KillApp"

[Code]
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  rc: Integer;
begin
  // close any copy that is still running (also in the tray) so files can be replaced
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM WingArtScreen.exe', '', SW_HIDE, ewWaitUntilTerminated, rc);
  Result := '';
end;

function InitializeSetup(): Boolean;
var
  Rel: Cardinal;
begin
  Result := True;
  if (not RegQueryDWordValue(HKLM, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', Rel)) or (Rel < 528040) then
    Result := MsgBox('WingArt Screen needs Microsoft .NET Framework 4.8 (built into Windows 10/11 updates, but missing on this PC).' + #13#10 +
                     'You can install it from microsoft.com/net/download. Continue anyway?', mbConfirmation, MB_YESNO) = IDYES;
end;
