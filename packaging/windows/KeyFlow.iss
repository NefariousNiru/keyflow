#ifndef AppVersion
  #define AppVersion "0.0.2"
#endif
#ifndef PublishDir
  #define PublishDir "..\..\artifacts\windows"
#endif
#ifndef ReleaseDir
  #define ReleaseDir "..\..\artifacts\release"
#endif

[Setup]
AppId={{584B6B8F-78EF-4B9C-A698-B58497AA993F}
AppName=KeyFlow
AppVerName=KeyFlow {#AppVersion}
AppVersion={#AppVersion}
AppPublisher=KeyFlow
AppPublisherURL=https://github.com/NefariousNiru/keyflow
AppSupportURL=https://github.com/NefariousNiru/keyflow/issues
DefaultDirName={localappdata}\Programs\KeyFlow
DefaultGroupName=KeyFlow
DisableProgramGroupPage=yes
DisableWelcomePage=no
PrivilegesRequired=lowest
ArchitecturesAllowed=x64os
ArchitecturesInstallIn64BitMode=x64os
MinVersion=10.0.19045
OutputDir={#ReleaseDir}
OutputBaseFilename=KeyFlow-{#AppVersion}-windows-x64-setup
SetupIconFile=..\..\desktop\RemoteKeyboard.Windows\KeyFlow.ico
UninstallDisplayIcon={app}\RemoteKeyboard.Windows.exe
UninstallDisplayName=KeyFlow
#if FileExists("..\..\LICENSE")
LicenseFile=..\..\LICENSE
#endif
InfoAfterFile=..\..\docs\THIRD-PARTY-NOTICES.txt
#ifdef RequireSignedWindows
SignTool=KeyFlowSign
SignedUninstaller=yes
SignedUninstallerDir={#SignedCacheDir}
#else
SignedUninstaller=no
#endif
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
SetupLogging=no
VersionInfoDescription=KeyFlow per-user Windows x64 setup
VersionInfoVersion={#AppVersion}
VersionInfoProductName=KeyFlow

[Tasks]
Name: startup; Description: "Start KeyFlow when I sign in"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\..\docs\THIRD-PARTY-NOTICES.txt"; DestDir: "{app}"; Flags: ignoreversion
#if FileExists("..\..\LICENSE")
Source: "..\..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion
#endif

[Icons]
Name: "{group}\KeyFlow"; Filename: "{app}\RemoteKeyboard.Windows.exe"
Name: "{group}\Uninstall KeyFlow"; Filename: "{uninstallexe}"

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "KeyFlow"; ValueData: """{app}\RemoteKeyboard.Windows.exe"""; Tasks: startup; Flags: uninsdeletevalue

[Run]
Filename: "{app}\RemoteKeyboard.Windows.exe"; Description: "Open KeyFlow in the notification area"; Flags: nowait postinstall skipifsilent
Filename: "{app}\RemoteKeyboard.Windows.exe"; Parameters: "{code:UpdateRestartParameters}"; Flags: nowait runhidden; Check: IsUpdateRestart

[Code]
var
  CleanupFailures: String;

procedure RemoveOwnedDataFile(FileName: String);
begin
  if FileExists(FileName) and (not DeleteFile(FileName)) then
    CleanupFailures := CleanupFailures + #13#10 + FileName;
end;

function InitializeUninstall(): Boolean;
var
  ResultCode: Integer;
begin
  Result := True;
  if FileExists(ExpandConstant('{app}\RemoteKeyboard.Windows.exe')) then
    Result := Exec(ExpandConstant('{app}\RemoteKeyboard.Windows.exe'), '--exit', '', SW_HIDE, ewWaitUntilTerminated, ResultCode) and (ResultCode = 0);
  if (not Result) and (not UninstallSilent) then
    MsgBox('KeyFlow could not finish shutting down. Close it and retry uninstall. Application files have been kept.', mbError, MB_OK);
end;

function IsUpdateRestart(): Boolean;
begin
  Result := WizardSilent and (ExpandConstant('{param:RESTARTKEYFLOW|0}') = '1');
end;

function UpdateRestartParameters(Param: String): String;
begin
  Result := '';
  if ExpandConstant('{param:STARTPAUSED|0}') = '1' then Result := '--start-paused';
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  ResultCode: Integer;
begin
  Result := '';
  if FileExists(ExpandConstant('{app}\RemoteKeyboard.Windows.exe')) then begin
    if (not Exec(ExpandConstant('{app}\RemoteKeyboard.Windows.exe'), '--exit', '', SW_HIDE, ewWaitUntilTerminated, ResultCode)) or (ResultCode <> 0) then
      Result := 'KeyFlow could not finish shutting down. Close it and try the upgrade again.';
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  ResultCode: Integer;
  Arguments, DataRoot: String;
  RemoveData: Boolean;
begin
  if CurUninstallStep = usUninstall then begin
    DataRoot := ExpandConstant('{localappdata}\Keyflow');
    if FileExists(DataRoot + '\firewall-configured') then begin
      Arguments := '-NoProfile -ExecutionPolicy RemoteSigned -File "' +
        ExpandConstant('{app}\Remove-KeyFlowFirewall.ps1') + '" -Program "' +
        ExpandConstant('{app}\RemoteKeyboard.Windows.exe') + '"';
      if ShellExec('runas', ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'),
        Arguments, '', SW_HIDE, ewWaitUntilTerminated, ResultCode) and (ResultCode = 0) then
        DeleteFile(DataRoot + '\firewall-configured')
      else if not UninstallSilent then
        MsgBox('Windows could not remove the scoped firewall rule. An administrator can run Remove-KeyFlowFirewall.ps1 with the installed executable path before continuing.', mbInformation, MB_OK);
    end;
    RemoveData := False;
    if not UninstallSilent then
      RemoveData := MsgBox('Remove the paired phone identity, authorization and saved KeyFlow settings? Keeping them allows a later reinstall to reconnect within the original authorization period.',
        mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES;
    if RemoveData then begin
      RemoveOwnedDataFile(DataRoot + '\peer.bin');
      RemoveOwnedDataFile(DataRoot + '\identity.bin');
      RemoveOwnedDataFile(DataRoot + '\wifi.json');
      RemoveOwnedDataFile(DataRoot + '\excluded.json');
      RemoveOwnedDataFile(DataRoot + '\updates.json');
      RemoveDir(DataRoot);
      if CleanupFailures <> '' then
        MsgBox('These saved KeyFlow files could not be removed. Close other processes using them and delete these exact paths manually:' + CleanupFailures, mbInformation, MB_OK);
    end;
  end;
end;
