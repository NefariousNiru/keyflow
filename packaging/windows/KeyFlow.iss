#ifndef AppVersion
  #define AppVersion "0.0.1"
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
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
SetupLogging=no
VersionInfoDescription=KeyFlow per-user Windows x64 setup
VersionInfoVersion={#AppVersion}

[Tasks]
Name: startup; Description: "Start KeyFlow when I sign in"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\..\docs\THIRD-PARTY-NOTICES.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\KeyFlow"; Filename: "{app}\RemoteKeyboard.Windows.exe"
Name: "{group}\Uninstall KeyFlow"; Filename: "{uninstallexe}"

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "KeyFlow"; ValueData: """{app}\RemoteKeyboard.Windows.exe"""; Tasks: startup; Flags: uninsdeletevalue

[Run]
Filename: "{app}\RemoteKeyboard.Windows.exe"; Description: "Open KeyFlow in the notification area"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{app}\RemoteKeyboard.Windows.exe"; Parameters: "--exit"; Flags: runhidden waituntilterminated skipifdoesntexist; RunOnceId: "ExitKeyFlow"

[Code]
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  ResultCode: Integer;
begin
  Result := '';
  if FileExists(ExpandConstant('{app}\RemoteKeyboard.Windows.exe')) then begin
    Exec(ExpandConstant('{app}\RemoteKeyboard.Windows.exe'), '--exit', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Sleep(500);
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  ResultCode: Integer;
  Arguments, DataRoot: String;
  RemoveData: Boolean;
begin
  if CurUninstallStep = usUninstall then begin
    if FileExists(ExpandConstant('{app}\RemoteKeyboard.Windows.exe')) then begin
      Exec(ExpandConstant('{app}\RemoteKeyboard.Windows.exe'), '--exit', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
      Sleep(500);
    end;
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
      DeleteFile(DataRoot + '\identity.bin');
      DeleteFile(DataRoot + '\peer.bin');
      DeleteFile(DataRoot + '\wifi.json');
      DeleteFile(DataRoot + '\excluded.json');
      RemoveDir(DataRoot);
    end;
  end;
end;
