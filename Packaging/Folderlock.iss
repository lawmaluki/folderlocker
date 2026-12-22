#ifndef AppVersion
  #define AppVersion "0.2.0-preview.5"
#endif
#ifndef FileVersion
  #define FileVersion "0.2.0.5"
#endif
#ifndef PayloadDir
  #error PayloadDir must identify the self-contained publish directory
#endif
#ifndef OutputDir
  #error OutputDir must identify the installer output directory
#endif

[Setup]
#ifdef LifecycleFixture
; Test identity only: payload, guards and install/uninstall code stay identical.
AppId={{A73BAA4B-D91C-4F16-89B3-BEC2E70FD270}
#else
AppId={{6CC97C8D-FA1A-4C44-897B-53921F390DB4}
#endif
AppName=Folden
AppVersion={#AppVersion}
AppVerName=Folden {#AppVersion} (Test Preview)
AppPublisher=Folden Project
VersionInfoVersion={#FileVersion}
VersionInfoDescription=Folden test-preview installer
DefaultDirName={localappdata}\Programs\Folden
UsePreviousAppDir=yes
DisableDirPage=yes
DefaultGroupName=Folden
DisableProgramGroupPage=yes
UsePreviousGroup=no
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.22621
OutputDir={#OutputDir}
#ifdef LifecycleFixture
OutputBaseFilename=Folden-Setup-{#AppVersion}-win-x64-lifecycle
#else
OutputBaseFilename=Folden-Setup-{#AppVersion}-win-x64
#endif
SetupIconFile=..\Folderlock\Assets\Folderlock.ico
UninstallDisplayIcon={app}\Folden.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
InfoBeforeFile=TESTING-NOTICE.txt
AppMutex=Local\Folderlock.InstallerGuard
CloseApplications=no
RestartApplications=no
ChangesAssociations=yes
DisableWelcomePage=no
Uninstallable=yes

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: unchecked
Name: "explorer"; Description: "Add Folden to File Explorer (Show more options)"

[Files]
Source: "{#PayloadDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "*.pdb"
Source: "install-marker.txt"; DestDir: "{app}"; DestName: ".folderlock-explorer-install"; Flags: ignoreversion

[Icons]
Name: "{group}\Folden"; Filename: "{app}\Folden.exe"
Name: "{group}\Folden Beginner Guide"; Filename: "{app}\Folden-Beginners-Guide.pdf"
Name: "{group}\Folden Testing Guide"; Filename: "{app}\TESTER-GUIDE.txt"
Name: "{group}\Enable Folden in File Explorer"; Filename: "{app}\Enable-ExplorerIntegration.cmd"
Name: "{autodesktop}\Folden"; Filename: "{app}\Folden.exe"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Classes\Directory\shell\Folderlock.Command"; ValueType: string; ValueName: "FolderlockOwner"; ValueData: "Folderlock.ExplorerIntegration.v1"; Tasks: explorer
Root: HKCU; Subkey: "Software\Classes\Directory\shell\Folderlock.Command"; ValueType: string; ValueName: "MUIVerb"; ValueData: "Open / protect with Folden"; Tasks: explorer
Root: HKCU; Subkey: "Software\Classes\Directory\shell\Folderlock.Command"; ValueType: string; ValueName: "Icon"; ValueData: """{app}\Folderlock.ico"",0"; Tasks: explorer
Root: HKCU; Subkey: "Software\Classes\Directory\shell\Folderlock.Command"; ValueType: string; ValueName: "MultiSelectModel"; ValueData: "Single"; Tasks: explorer
Root: HKCU; Subkey: "Software\Classes\Directory\shell\Folderlock.Command\command"; ValueType: string; ValueName: ""; ValueData: """{app}\Folden.exe"" --explorer ""%1"""; Tasks: explorer

[Run]
Filename: "{app}\Folden.exe"; Description: "Open Folden"; Flags: nowait postinstall skipifsilent unchecked

[Code]
const
  MenuKey = 'Software\Classes\Directory\shell\Folderlock.Command';
  Owner = 'Folderlock.ExplorerIntegration.v1';

function AppRunning: Boolean;
var Locator, Service, Processes: Variant;
begin
  Result := True;
  try
    Locator := CreateOleObject('WbemScripting.SWbemLocator');
    Service := Locator.ConnectServer('', 'root\CIMV2');
    Processes := Service.ExecQuery('SELECT ProcessId FROM Win32_Process WHERE Name = ''Folderlock.exe'' OR Name = ''Folden.exe''');
    Result := Processes.Count > 0;
  except
    Log('Could not establish that all Folderlock processes are closed.');
  end;
end;

function OwnedMenu: Boolean;
var RegisteredOwner, Command: String;
begin
  Result := RegQueryStringValue(HKCU, MenuKey, 'FolderlockOwner', RegisteredOwner)
    and (RegisteredOwner = Owner)
    and RegQueryStringValue(HKCU, MenuKey + '\command', '', Command)
    and ((CompareText(Command, '"' + ExpandConstant('{app}\Folderlock.exe') + '" --explorer "%1"') = 0)
      or (CompareText(Command, '"' + ExpandConstant('{app}\Folden.exe') + '" --explorer "%1"') = 0));
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var Marker: AnsiString;
    RegisteredOwner: String;
    FindRec: TFindRec;
    HasFiles: Boolean;
begin
  Result := '';
  if AppRunning then begin
    Result := 'Close Folden normally before continuing. Complete its lock prompt if files are open. Setup will not force-close it.';
    Exit;
  end;
  HasFiles := False;
  if FindFirst(ExpandConstant('{app}\*'), FindRec) then begin
    try
      repeat
        if (FindRec.Name <> '.') and (FindRec.Name <> '..') then HasFiles := True;
      until not FindNext(FindRec);
    finally
      FindClose(FindRec);
    end;
  end;
  if HasFiles and (not LoadStringFromFile(ExpandConstant('{app}\.folderlock-explorer-install'), Marker)
      or (Trim(Marker) <> Owner)) then begin
    Result := 'The installation folder contains unrecognized files. Choose a clean installation location; no files have been overwritten.';
    Exit;
  end;
  if RegKeyExists(HKCU, MenuKey) and
     (not RegQueryStringValue(HKCU, MenuKey, 'FolderlockOwner', RegisteredOwner) or (RegisteredOwner <> Owner)) then
    Result := 'An unrecognized Explorer registration occupies the Folden command. No registration has been overwritten.';
end;

procedure RemoveOwnedLegacyLink(const Path, Target: String);
var Shell, Link: Variant;
begin
  if not FileExists(Path) then Exit;
  try
    Shell := CreateOleObject('WScript.Shell');
    Link := Shell.CreateShortcut(Path);
    if CompareText(Link.TargetPath, Target) = 0 then DeleteFile(Path);
  except
    Log('Preserved a legacy shortcut that could not be inspected.');
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then begin
    RemoveOwnedLegacyLink(ExpandConstant('{userprograms}\Folderlock\Folderlock.lnk'), ExpandConstant('{app}\Folderlock.exe'));
    RemoveOwnedLegacyLink(ExpandConstant('{userprograms}\Folderlock\Folderlock Testing Guide.lnk'), ExpandConstant('{app}\TESTER-GUIDE.txt'));
    RemoveOwnedLegacyLink(ExpandConstant('{userprograms}\Folderlock\Enable Folderlock in File Explorer.lnk'), ExpandConstant('{app}\Enable-ExplorerIntegration.cmd'));
    RemoveOwnedLegacyLink(ExpandConstant('{userdesktop}\Folderlock.lnk'), ExpandConstant('{app}\Folderlock.exe'));
    RemoveDir(ExpandConstant('{userprograms}\Folderlock'));
  end;
  if (CurStep = ssPostInstall) and not WizardIsTaskSelected('explorer') and OwnedMenu then
    RegDeleteKeyIncludingSubkeys(HKCU, MenuKey);
end;

function InitializeUninstall: Boolean;
begin
  Result := not AppRunning;
  if not Result then
    MsgBox('Close Folden normally before uninstalling. Vaults and recovery data will be retained.', mbInformation, MB_OK);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if (CurUninstallStep = usPostUninstall) and OwnedMenu then
    RegDeleteKeyIncludingSubkeys(HKCU, MenuKey);
end;
