#ifndef ReleaseVersion
  #error ReleaseVersion must be supplied by Build-Beta.ps1
#endif
#ifndef PublishDir
  #error PublishDir must be supplied by Build-Beta.ps1
#endif

#ifdef QaPackage
  #define ProductName "NexShell Installer QA"
  #define ProductFolder "NexShell-Installer-QA"
  #define ProductId "{{770F28C3-C798-41B4-8E5C-3BB3CD2D2DE9}"
#else
  #define ProductName "NexShell"
  #define ProductFolder "NexShell"
  #define ProductId "{{749965E4-B256-4B86-85F1-09F889905145}"
#endif

[Setup]
AppId={#ProductId}
AppName={#ProductName}
AppVersion={#ReleaseVersion}
AppPublisher=PhanDev Studios
AppPublisherURL=https://github.com/Phantom-35/NexShell
AppUpdatesURL=https://github.com/Phantom-35/NexShell/releases
DefaultDirName={localappdata}\Programs\{#ProductFolder}
DisableDirPage=yes
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64os
ArchitecturesInstallIn64BitMode=x64os
MinVersion=10.0.26100
OutputBaseFilename=NexShell-Setup-{#ReleaseVersion}-x64
VersionInfoVersion={#ReleaseVersion}
VersionInfoDescription=NexShell Setup
SetupIconFile={#PublishDir}\Assets\NexShell.ico
UninstallDisplayName={#ProductName}
UninstallDisplayIcon={app}\NexShell.exe
SetupMutex=NexShell.Setup
CloseApplications=yes
RestartApplications=no
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
SetupLogging=no
AllowNetworkDrive=no
AllowUNCPath=no
UsePreviousTasks=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "german"; MessagesFile: "compiler:Languages\German.isl"

[CustomMessages]
english.DesktopIcon=Create a desktop shortcut
german.DesktopIcon=Desktop-Verknüpfung erstellen
english.StartApp=Start NexShell
german.StartApp=NexShell öffnen
english.KeepData=Also delete your NexShell settings, notes, tasks and saved credentials?%n%nChoose No if you want to install NexShell again later. Received files and your own files stay in place either way.
german.KeepData=Auch deine NexShell-Einstellungen, Notizen, Aufgaben und gespeicherten Zugangsdaten löschen?%n%nWähle „Nein“, wenn du NexShell später wieder installieren möchtest. Empfangene Dateien und deine eigenen Dateien bleiben in jedem Fall erhalten.
english.NewerVersion=A newer version of NexShell is installed. Close Setup to keep the current version.
german.NewerVersion=Eine neuere Version von NexShell ist installiert. Beende das Setup, um die aktuelle Version zu behalten.
english.AppStillRunning=NexShell did not close. Choose Settings → System → Quit NexShell and try again.
german.AppStillRunning=NexShell ließ sich nicht schließen. Wähle in NexShell Einstellungen → System → NexShell beenden und versuche es erneut.

[Tasks]
Name: "desktopicon"; Description: "{cm:DesktopIcon}"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Excludes: "*.pdb"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{userprograms}\{#ProductName}"; Filename: "{app}\NexShell.exe"; IconFilename: "{app}\NexShell.exe"
Name: "{userdesktop}\{#ProductName}"; Filename: "{app}\NexShell.exe"; IconFilename: "{app}\NexShell.exe"; Tasks: desktopicon

[Run]
#ifndef QaPackage
Filename: "{app}\NexShell.exe"; Description: "{cm:StartApp}"; Flags: postinstall nowait skipifsilent unchecked
Filename: "{app}\NexShell.exe"; Flags: nowait skipifnotsilent; Check: IsInAppUpdate
#endif

[UninstallDelete]
; Setup only removes folders it created itself. An empty one from an earlier installation would stay.
Type: dirifempty; Name: "{app}"

[Code]
const
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';
  ApprovedKey = 'Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run';
  FileAttributeDirectory = $10;
  FileAttributeReparsePoint = $400;
  InvalidFileAttributes = $FFFFFFFF;

function GetFileAttributes(Path: String): LongWord;
  external 'GetFileAttributesW@kernel32.dll stdcall';

function IsInAppUpdate: Boolean;
var
  I: Integer;
begin
  Result := False;
  for I := 1 to ParamCount do
    if CompareText(ParamStr(I), '/NEXSHELLUPDATE') = 0 then
    begin
      Result := True;
      Exit;
    end;
end;

function StillRunning: Boolean;
begin
  Result := CheckForMutexes('NexShell.SetupGuard') or CheckForMutexes('NexShell.Taskbar.SetupGuard');
end;

{ The tray icon hides together with the Windows taskbar. NexShell therefore closes on request instead of sending people there. }
function CloseRunning: Boolean;
var
  Code, Attempts: Integer;
begin
  if StillRunning then
  begin
    Exec(ExpandConstant('{app}\NexShell.exe'), '--quit', '', SW_HIDE, ewWaitUntilTerminated, Code);
    for Attempts := 1 to 150 do
      if StillRunning then Sleep(100);
  end;
  Result := not StillRunning;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Existing, Candidate: Int64;
  Attempts: Integer;
begin
  Result := '';
  Attempts := 0;
  while IsInAppUpdate and (CheckForMutexes('NexShell.SetupGuard') or CheckForMutexes('NexShell.Taskbar.SetupGuard')) and (Attempts < 300) do
  begin
    Sleep(100);
    Attempts := Attempts + 1;
  end;
  { Versions before 0.33.1 do not know the request and would open their settings. }
  if StillRunning and GetPackedVersion(ExpandConstant('{app}\NexShell.exe'), Existing) and
     StrToVersion('0.33.1.0', Candidate) and (ComparePackedVersion(Existing, Candidate) >= 0) then
    CloseRunning;
  if StillRunning then
  begin
    Result := CustomMessage('AppStillRunning');
    Exit;
  end;
  if GetPackedVersion(ExpandConstant('{app}\NexShell.exe'), Existing) and
     StrToVersion('{#ReleaseVersion}.0', Candidate) and (ComparePackedVersion(Existing, Candidate) > 0) then
    Result := CustomMessage('NewerVersion');
end;

function SafeDirectory(const Path: String): Boolean;
var
  Attr: LongWord;
begin
  Attr := GetFileAttributes(Path);
  Result := (Attr <> InvalidFileAttributes) and
    ((Attr and FileAttributeDirectory) <> 0) and ((Attr and FileAttributeReparsePoint) = 0);
end;

procedure RemoveFolder(const Path: String);
begin
  // A link instead of a folder leads somewhere else and stays.
  if SafeDirectory(Path) then DelTree(Path, True, True, True);
end;

function ProfilePath: String;
begin
#ifdef QaPackage
  Result := ExpandConstant('{localappdata}\NexShell-Installer-QA-Data');
#else
  Result := ExpandConstant('{localappdata}\NexShell');
#endif
end;

{ Downloaded updates, caches and logs are of no use without the program. They go in every case. }
procedure RemoveLeftovers;
var
  Profile: String;
begin
  Profile := ProfilePath;
  if not SafeDirectory(Profile) then Exit;
  RemoveFolder(Profile + '\update-staging');
  RemoveFolder(Profile + '\phone-staging');
  DeleteFile(Profile + '\icons.cache');
  DeleteFile(Profile + '\icons.cache.tmp');
  DeleteFile(Profile + '\weather-cache.json');
  DeleteFile(Profile + '\nexshell.log');
  DeleteFile(Profile + '\nexshell.log.old');
  { An open record of the taskbar guard is still needed to bring the taskbar back. }
  RemoveDir(Profile + '\Recovery');
  RemoveDir(Profile);
end;

procedure RemoveLocalData;
var
  Profile: String;
begin
  Profile := ProfilePath;
  if not SafeDirectory(Profile) then Exit;
  RemoveFolder(Profile + '\productivity');
  RemoveFolder(Profile + '\Recovery');
  DelTree(Profile + '\settings.*', False, True, False);
  DelTree(Profile + '\launcher.dpapi*', False, True, False);
  DelTree(Profile + '\obs-auth.dat*', False, True, False);
  DelTree(Profile + '\calendar-address.dat*', False, True, False);
  DelTree(Profile + '\weather-cache.json*', False, True, False);
  DelTree(Profile + '\focus.json*', False, True, False);
  RemoveDir(Profile);
end;

procedure CurUninstallStepChanged(Step: TUninstallStep);
var
  Command, OwnedCommand: String;
  Code: Integer;
begin
  { This step comes after the question whether to uninstall at all. }
  if (Step = usAppMutexCheck) and not CloseRunning then
  begin
    SuppressibleMsgBox(CustomMessage('AppStillRunning'), mbError, MB_OK, IDOK);
    Abort;
  end;
#ifndef QaPackage
  if Step = usUninstall then
  begin
    Command := '--remove-traces';
    if not UninstallSilent then Command := Command + ' --firewall';
    Exec(ExpandConstant('{app}\NexShell.exe'), Command, '', SW_HIDE, ewWaitUntilTerminated, Code);
  end;
#endif
  if Step <> usPostUninstall then Exit;
  OwnedCommand := '"' + ExpandConstant('{app}\NexShell.exe') + '" --background';
  if RegQueryStringValue(HKCU, RunKey, '{#ProductFolder}', Command) and
     (CompareText(Command, OwnedCommand) = 0) then
    RegDeleteValue(HKCU, RunKey, '{#ProductFolder}');
#ifndef QaPackage
  if not RegValueExists(HKCU, RunKey, '{#ProductFolder}') then RegDeleteValue(HKCU, ApprovedKey, '{#ProductFolder}');
#endif
  RemoveLeftovers;
  if not UninstallSilent and
     (MsgBox(CustomMessage('KeepData'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES) then
    RemoveLocalData;
end;
