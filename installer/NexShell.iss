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
english.KeepData=Remove NexShell settings, saved credentials and local module data for this Windows account? Received files, original files and developer profiles stay in place.
german.KeepData=NexShell-Einstellungen, gespeicherte Zugangsdaten und lokale Moduldaten für dieses Windows-Konto löschen? Empfangene Dateien, Originaldateien und Entwicklerprofile bleiben erhalten.
english.NewerVersion=A newer version of NexShell is installed. Close Setup to keep the current version.
german.NewerVersion=Eine neuere Version von NexShell ist installiert. Beende das Setup, um die aktuelle Version zu behalten.
english.AppStillRunning=Close NexShell from its tray menu and try again.
german.AppStillRunning=Beende NexShell im Infobereich und versuche es erneut.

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

#ifndef QaPackage
[UninstallRun]
Filename: "{app}\NexShell.exe"; Parameters: "--remove-startup"; Flags: waituntilterminated; RunOnceId: "NexShellStartup"
#endif

[Code]
const
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';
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

function InitializeUninstall: Boolean;
begin
  Result := not (CheckForMutexes('NexShell.SetupGuard') or CheckForMutexes('NexShell.Taskbar.SetupGuard'));
  if not Result then SuppressibleMsgBox(CustomMessage('AppStillRunning'), mbError, MB_OK, IDOK);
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
  if CheckForMutexes('NexShell.SetupGuard') or CheckForMutexes('NexShell.Taskbar.SetupGuard') then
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

procedure RemoveLocalData;
var
  Profile, Productivity: String;
begin
#ifdef QaPackage
  Profile := ExpandConstant('{localappdata}\NexShell-Installer-QA-Data');
#else
  Profile := ExpandConstant('{localappdata}\NexShell');
#endif
  if not SafeDirectory(Profile) then Exit;
  DeleteFile(Profile + '\settings.json');
  DeleteFile(Profile + '\settings.json.bak');
  DeleteFile(Profile + '\launcher.dpapi');
  DeleteFile(Profile + '\obs-auth.dat');
  DeleteFile(Profile + '\weather-cache.json');
  DeleteFile(Profile + '\focus.json');
  DeleteFile(Profile + '\icons.cache');
  DeleteFile(Profile + '\icons.cache.tmp');
  DeleteFile(Profile + '\nexshell.log');
  DeleteFile(Profile + '\nexshell.log.old');
  Productivity := Profile + '\productivity';
  if SafeDirectory(Productivity) then
  begin
    DeleteFile(Productivity + '\shelf.json');
    DeleteFile(Productivity + '\clipboard.dpapi');
    DeleteFile(Productivity + '\notes.json');
    DeleteFile(Productivity + '\tasks.json');
    RemoveDir(Productivity);
  end;
  RemoveDir(Profile);
end;

procedure CurUninstallStepChanged(Step: TUninstallStep);
var
  Command, OwnedCommand: String;
begin
  if Step <> usPostUninstall then Exit;
  OwnedCommand := '"' + ExpandConstant('{app}\NexShell.exe') + '" --background';
  if RegQueryStringValue(HKCU, RunKey, '{#ProductFolder}', Command) and
     (CompareText(Command, OwnedCommand) = 0) then
    RegDeleteValue(HKCU, RunKey, '{#ProductFolder}');
  if not UninstallSilent and
     (MsgBox(CustomMessage('KeepData'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES) then
    RemoveLocalData;
end;
