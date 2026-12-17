; Inno Setup script for Yoinks for Windows.
; Builds Yoinks-Setup-<version>-x64.exe: per-user install, no admin rights required.
; Build with: tools\build-installer.ps1  (or: ISCC.exe installer\Yoinks.iss /DAppVersion=1.0.2)

#ifndef AppVersion
#define AppVersion "1.0.2"
#endif
#define AppName "Yoinks for Windows"
#define AppShortName "Yoinks"
#define AppPublisher "VAKESA"
#define AppUrl "https://github.com/VAKESA/Yoinks-Windows"
#define ReleasesUrl "https://github.com/VAKESA/Yoinks-Windows/releases"
#define AppExe "Yoinks.exe"

[Setup]
; AppId must never change between versions (it is how Windows recognises upgrades/uninstalls).
AppId={{7D3B5B2E-5E56-4D4E-9A39-5B8E4F1E6A11}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL={#AppUrl}
AppSupportURL={#AppUrl}/issues
AppUpdatesURL={#ReleasesUrl}
VersionInfoVersion={#AppVersion}
VersionInfoTextVersion={#AppName} {#AppVersion}
VersionInfoDescription={#AppName} setup
VersionInfoCompany={#AppPublisher}
VersionInfoCopyright=Copyright (c) 2026 VAKESA. MIT License. Unofficial build; see THIRD_PARTY_NOTICES.
DefaultDirName={localappdata}\Programs\{#AppShortName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
SetupIconFile=..\Yoinks\Assets\Logo\yoinks.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
OutputDir=..\dist
OutputBaseFilename=Yoinks-Setup-{#AppVersion}-x64
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
AllowNoIcons=yes
LicenseFile=..\LICENSE
InfoBeforeFile=installer-notes.txt
ExtraDiskSpaceRequired=0
; Per-user install: no admin prompt. App data (%LOCALAPPDATA%\Yoinks) is left alone by the uninstaller.

[Languages]
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "..\dist\Yoinks-win-x64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "licenses\*"; DestDir: "{app}\licenses"; Flags: ignoreversion
Source: "..\README.md"; DestDir: "{app}\licenses"; DestName: "README.md"; Flags: ignoreversion
Source: "..\THIRD_PARTY_NOTICES.md"; DestDir: "{app}\licenses"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"; Comment: "Скачивание видео и mp3"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Comment: "Скачивание видео и mp3"; Tasks: desktopicon
Name: "{autoprograms}\Удалить {#AppShortName}"; Filename: "{uninstallexe}"

[Run]
Filename: "{app}\{#AppExe}"; Description: "Запустить {#AppName}"; Flags: nowait postinstall skipifsilent

