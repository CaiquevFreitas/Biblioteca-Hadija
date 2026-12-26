#define AppName "Biblioteca da Hadija"
#define AppExe "BibliotecaHadija.Presentation.exe"
#define AppVersion GetStringFileInfo(PublishDir + "\" + AppExe, "ProductVersion")

[Setup]
AppId={{24B63478-4D33-48EE-928F-E76C91877CC5}
AppName={#AppName}
AppVersion={#AppVersion}
VersionInfoVersion={#GetFileVersion(PublishDir + "\" + AppExe)}
VersionInfoProductTextVersion={#AppVersion}
DefaultDirName={localappdata}\Programs\BibliotecaHadija
DisableDirPage=yes
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64os
ArchitecturesInstallIn64BitMode=x64os
MinVersion=10.0
UninstallDisplayIcon={app}\{#AppExe}
OutputDir=Output
OutputBaseFilename=BibliotecaHadija-{#AppVersion}-win-x64
Compression=lzma2/fast
SolidCompression=yes
WizardStyle=modern
CloseApplications=no
RestartApplications=no

[Languages]
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{userprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{userdesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent
