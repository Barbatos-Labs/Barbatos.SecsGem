; The installer of SecsGemStudio. build.ps1 calls the compiler with these:
;   Version   such as 0.1.0
;   Source    the folder with the published program
;   Output    where the installer goes

#define Name "SecsGemStudio"
#define Publisher "Barbatos Labs"
#define Site "https://github.com/Barbatos-Labs/Barbatos.SecsGem"

[Setup]
; Windows knows by this that a newer one is the same program. It stays for good.
AppId={{6B0C7C5E-4E0B-4B59-9C53-1F5D0E7A2B94}
AppName={#Name}
AppVersion={#Version}
AppVerName={#Name} {#Version}
AppPublisher={#Publisher}
AppPublisherURL={#Site}
AppSupportURL={#Site}/issues
AppUpdatesURL={#Site}/releases
VersionInfoVersion={#Version}

; For whoever is at the computer, without an administrator. With /ALLUSERS it is for all, and then one is needed.
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=commandline
DefaultDirName={autopf}\{#Name}
SetupArchitecture=x64
MinVersion=10.0.17763

; What everybody would only click away is not asked.
DisableProgramGroupPage=yes
DisableReadyPage=yes
ShowLanguageDialog=yes
UsePreviousLanguage=yes

; A Studio that is open is asked to close, and asks in turn about what is not saved.
CloseApplications=yes
RestartApplications=no
ChangesAssociations=yes

Compression=lzma2/max
SolidCompression=yes
OutputDir={#Output}
OutputBaseFilename={#Name}-{#Version}-setup
SetupIconFile=..\packaging\branding\barbatos.ico
UninstallDisplayIcon={app}\{#Name}.exe
UninstallDisplayName={#Name}
WizardStyle=modern dynamic
WizardImageFile=..\packaging\branding\barbatos-wizard.bmp
WizardSmallImageFile=..\packaging\branding\barbatos-small.bmp

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "vi"; MessagesFile: "Vietnamese.isl"

[CustomMessages]
en.Culture=en-US
vi.Culture=vi-VN
en.PackageType=SecsGemStudio package
vi.PackageType=Gói SecsGemStudio

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked

[Files]
Source: "{#Source}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#Name}"; Filename: "{app}\{#Name}.exe"
Name: "{autodesktop}\{#Name}"; Filename: "{app}\{#Name}.exe"; Tasks: desktopicon

[Registry]
; A double click on a package opens it. HKA is the user's part of the registry, or everybody's with /ALLUSERS.
Root: HKA; Subkey: "Software\Classes\.sgspkg"; ValueType: string; ValueData: "{#Name}.Package"; Flags: uninsdeletevalue uninsdeletekeyifempty
Root: HKA; Subkey: "Software\Classes\{#Name}.Package"; ValueType: string; ValueData: "{cm:PackageType}"; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\Classes\{#Name}.Package\DefaultIcon"; ValueType: string; ValueData: "{app}\{#Name}.exe,0"
Root: HKA; Subkey: "Software\Classes\{#Name}.Package\shell\open\command"; ValueType: string; ValueData: """{app}\{#Name}.exe"" ""%1"""

[Run]
Filename: "{app}\{#Name}.exe"; Description: "{cm:LaunchProgram,{#Name}}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: files; Name: "{app}\language.txt"
; What went wrong is of no use to anybody without Studio. The projects are the user's, and so is what they have set.
Type: filesandordirs; Name: "{localappdata}\{#Name}\logs"; Check: not IsAdminInstallMode
Type: dirifempty; Name: "{localappdata}\{#Name}"; Check: not IsAdminInstallMode

[Code]
{ Studio speaks the language that was chosen here, until somebody chooses one there. }
procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
    SaveStringToFile(ExpandConstant('{app}\language.txt'), ExpandConstant('{cm:Culture}'), False);
end;

{ With no page that sums up, the one before is the last, and what its button does has to be on it. }
procedure CurPageChanged(CurPageID: Integer);
begin
  if CurPageID = wpSelectTasks then
    WizardForm.NextButton.Caption := SetupMessage(msgButtonInstall);
end;
