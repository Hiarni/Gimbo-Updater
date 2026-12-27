; Gimbo Updater Setup (Inno Setup 6): iscc /DAppVersion=X.Y.Z /DSourceDir=..\publish-setup installer\GimboUpdater.iss
; Nach "Programme" mit Adminrechten. Das Setup richtet die Aufgabe "\Gimbo Updater\Admin-Updates" ein: Sie läuft mit
; höchsten Rechten, installiert aber nur Gimbo-Apps mit gültiger Signatur, die sie selbst von GitHub lädt.
; Die App selbst läuft ohne Adminrechte. AppId nie ändern (Updates).

#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\publish-setup"
#endif
#define AppName "Gimbo Updater"
#define AppExe "Gimbo Updater.exe"
#define RepoUrl "https://github.com/Hiarni/Gimbo-Updater"
; Versionsinfo der Setup-EXE braucht Zahlen: Zusatz wie "-beta" abschneiden
#if Pos("-", AppVersion) > 0
  #define NumVersion Copy(AppVersion, 1, Pos("-", AppVersion) - 1)
#else
  #define NumVersion AppVersion
#endif

[Setup]
AppId={{6409ABE4-5BC3-466D-BDD3-4B7094E34768}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=Hiarni
AppPublisherURL=https://github.com/Hiarni
AppSupportURL={#RepoUrl}/issues
AppUpdatesURL={#RepoUrl}/releases
AppCopyright=Copyright (c) 2026 Hiarni
VersionInfoVersion={#NumVersion}
VersionInfoProductVersion={#NumVersion}
VersionInfoProductTextVersion={#AppVersion}
VersionInfoProductName={#AppName}
VersionInfoDescription={#AppName} Setup
VersionInfoCompany=Hiarni
PrivilegesRequired=admin
DefaultDirName={autopf}\{#AppName}
DisableProgramGroupPage=yes
DisableDirPage=auto
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
WizardStyle=modern
WizardImageFile=installerWizard.bmp
WizardSmallImageFile=installerWizardSmall.bmp
SetupIconFile=..\app\src\GimboUpdater.App\Assets\GimboUpdater.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
LicenseFile=..\LICENSE
OutputDir=..\setup-out
OutputBaseFilename=Gimbo-Updater-Setup
Compression=lzma2/max
SolidCompression=yes
; Restart Manager schließt den laufenden Gimbo Updater (er speichert dabei seine Einstellungen)
CloseApplications=force
RestartApplications=no
ShowLanguageDialog=auto
LanguageDetectionMethod=uilanguage

[Languages]
Name: "de"; MessagesFile: "compiler:Languages\German.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#SourceDir}\{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SourceDir}\LICENSE.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SourceDir}\*.dll"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
; Datenordner in ProgramData legt --register-task selbst an, gleich mit eigenen Rechten (kein [Dirs]: die bekämen die
; offenen Rechte von ProgramData). Admin-Aufgabe anlegen (als SYSTEM, angemeldete Benutzer dürfen sie starten; bei jedem Update neu, falls der Pfad sich geändert hat)
Filename: "{app}\{#AppExe}"; Parameters: "--register-task"; Flags: runhidden waituntilterminated; StatusMsg: "Admin-Aufgabe ..."
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent runasoriginaluser
; Nach der eigenen Aktualisierung per UAC (/SELFUPDATE=1) ohne Adminrechte wieder starten: explorer.exe startet als angemeldeter Benutzer.
; Über die Admin-Aufgabe (/SELFUPDATE=2, läuft als SYSTEM) startet ein Wächter der Oberfläche die neue Fassung.
Filename: "{win}\explorer.exe"; Parameters: """{app}\{#AppExe}"""; Flags: nowait; Check: IsSelfUpdate

[UninstallRun]
; beendet auch das laufende Programm im Infobereich, sonst bleiben EXE und DLLs gesperrt liegen
Filename: "{app}\{#AppExe}"; Parameters: "--unregister-task"; Flags: runhidden waituntilterminated; RunOnceId: "UnregisterTask"

[UninstallDelete]
Type: filesandordirs; Name: "{app}\downloads"
Type: files; Name: "{app}\status.json*"
Type: files; Name: "{app}\task-*.xml"
Type: filesandordirs; Name: "{commonappdata}\{#AppName}"
; "{#AppName}.alt-*" daneben (vom Einrichten beiseitegeschoben, nicht leer) bleibt stehen: solche Ordner darf jeder Benutzer anlegen,
; rekursives Löschen mit Adminrechten ließe sich darin über Verknüpfungen umlenken

[Code]
function IsSelfUpdate: Boolean;
begin
  Result := ExpandConstant('{param:SELFUPDATE|0}') = '1';
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  // Autostart setzt die App selbst (HKCU); hier für den Benutzer entfernen, der deinstalliert
  if CurUninstallStep = usPostUninstall then
    RegDeleteValue(HKEY_CURRENT_USER, 'Software\Microsoft\Windows\CurrentVersion\Run', '{#AppName}');
end;
