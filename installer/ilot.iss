; Built by build-setup.ps1, which passes AppVersion.
#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif

[Setup]
AppId={{6E0B5F0C-6B1B-4C2E-9C55-0F1D7A6B31E4}
AppName=Ilot
AppVersion={#AppVersion}
AppVerName=Ilot {#AppVersion}
AppPublisher=Ilot
VersionInfoVersion={#AppVersion}
DefaultDirName={autopf}\Ilot
DisableProgramGroupPage=yes
; System-wide by default; the first screen also offers "just for me", without admin rights.
PrivilegesRequired=admin
PrivilegesRequiredOverridesAllowed=dialog commandline
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.22000
OutputDir=..\dist
OutputBaseFilename=Ilot-Setup-{#AppVersion}
SetupIconFile=..\assets\ilot.ico
UninstallDisplayIcon={app}\Ilot.exe
WizardStyle=modern
WizardImageFile=..\assets\wizard-side.bmp
WizardSmallImageFile=..\assets\wizard-top.bmp
DisableWelcomePage=no
Compression=lzma2/max
SolidCompression=yes
CloseApplications=no

[Languages]
Name: "fr"; MessagesFile: "compiler:Languages\French.isl"

[Tasks]
Name: "startup"; Description: "Lancer Ilot au démarrage de Windows"
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked

[InstallDelete]
; Drop files of a previous version that the new one no longer ships.
Type: files; Name: "{app}\*.dll"

[Files]
Source: "..\dist\app\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{autoprograms}\Ilot"; Filename: "{app}\Ilot.exe"; Comment: "Île dynamique et barre des tâches stylisée"
Name: "{autodesktop}\Ilot"; Filename: "{app}\Ilot.exe"; Tasks: desktopicon

[Run]
; As the real user, not as the administrator who approved the setup.
Filename: "{app}\Ilot.exe"; Parameters: "--enable-startup"; Flags: runasoriginaluser runhidden; Tasks: startup
Filename: "{app}\Ilot.exe"; Description: "{cm:LaunchProgram,Ilot}"; Flags: runasoriginaluser nowait postinstall skipifsilent

[Code]
const
  EVENT_MODIFY_STATE = 2;
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';

function OpenEvent(Access: LongWord; Inherit: BOOL; Name: String): THandle;
  external 'OpenEventW@kernel32.dll stdcall';
function SetEvent(Event: THandle): BOOL;
  external 'SetEvent@kernel32.dll stdcall';
function CloseHandle(Handle: THandle): BOOL;
  external 'CloseHandle@kernel32.dll stdcall';

// Asks the running app to quit, so that it restores the taskbar itself. Never kills it.
function QuitIlot(): Boolean;
var
  Event: THandle;
  I: Integer;
begin
  Event := OpenEvent(EVENT_MODIFY_STATE, False, 'Local\Ilot.Quit');
  if Event <> 0 then
  begin
    SetEvent(Event);
    CloseHandle(Event);
  end;
  for I := 1 to 50 do
  begin
    if not CheckForMutexes('Local\Ilot.Instance') then Break;
    Sleep(200);
  end;
  Result := not CheckForMutexes('Local\Ilot.Instance');
  if Result and (Event <> 0) then Sleep(500); // let the process release its files
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  if not QuitIlot() then
    Result := 'Ilot est en cours d''exécution. Fermez-le (clic droit sur l''île, puis « Quitter Ilot ») et relancez l''installation.';
end;

function InitializeUninstall(): Boolean;
begin
  Result := QuitIlot();
  if not Result then
    SuppressibleMsgBox('Fermez Ilot (clic droit sur l''île, puis « Quitter Ilot ») et relancez la désinstallation.', mbError, MB_OK, IDOK);
end;

procedure CurUninstallStepChanged(Step: TUninstallStep);
var
  Command: String;
begin
  if Step <> usPostUninstall then Exit;
  // Only our own startup entry, not the one of another copy.
  if RegQueryStringValue(HKCU, RunKey, 'Ilot', Command) and (Pos(Lowercase(ExpandConstant('{app}\')), Lowercase(Command)) > 0) then
    RegDeleteValue(HKCU, RunKey, 'Ilot');
  if DirExists(ExpandConstant('{userappdata}\Ilot')) then
    if SuppressibleMsgBox('Supprimer aussi vos réglages Ilot ?', mbConfirmation, MB_YESNO or MB_DEFBUTTON2, IDNO) = IDYES then
      DelTree(ExpandConstant('{userappdata}\Ilot'), True, True, True);
end;
