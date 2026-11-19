#define AppName "miniHomer Tool"
#define AppVersion "1.0.1"
#define AppExe "MiniHomerTool.exe"
#define NetInstaller "NDP48-x86-x64-AllOS-ENU.exe"
#define DriverInstaller "PL23XX-M_LogoDriver_Setup_4900_20260306.exe"
#define SrcDir ".."

[Setup]
AppId={{6F0B7E2C-3D4A-4B8E-9C1D-2A5F7E9B1C3D}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=miniHomer Tool
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
OutputDir={#SrcDir}\dist
OutputBaseFilename=miniHomer-Tool-1.0.1-Single-Setup
SetupIconFile={#SrcDir}\MiniHomerTool\app.ico
UninstallDisplayIcon={app}\{#AppExe}
Compression=lzma2/fast
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=admin
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
AppVerName={#AppName} {#AppVersion}

[Languages]
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"

[Tasks]
Name: "desktopicon"; Description: "Создать ярлык на рабочем столе"; GroupDescription: "Дополнительно:"
Name: "driver"; Description: "Установить драйвер Prolific PL2303"; GroupDescription: "Компоненты:"; Check: not IsDriverInstalled

[Files]
Source: "{#SrcDir}\dist\MiniHomerTool.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SrcDir}\dist\MiniHomerTool.exe.config"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SrcDir}\README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SrcDir}\dist\Отключить-SmartScreen.reg"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SrcDir}\dist\Включить-SmartScreen.reg"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SrcDir}\prereq\{#NetInstaller}"; Flags: dontcopy
Source: "{#SrcDir}\prereq\PL2303\{#DriverInstaller}"; DestDir: "{tmp}"; Flags: deleteafterinstall

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
Filename: "{tmp}\{#DriverInstaller}"; Parameters: "/s"; StatusMsg: "Установка драйвера Prolific PL2303..."; Tasks: driver; Flags: waituntilterminated
Filename: "{app}\{#AppExe}"; Description: "Запустить {#AppName}"; Flags: nowait postinstall skipifsilent

[Code]
function IsNet48: Boolean;
var
  Release: Cardinal;
begin
  Result := RegQueryDWordValue(HKLM,
    'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full',
    'Release', Release) and (Release >= 528040);
end;

function IsDriverInstalled: Boolean;
begin
  Result :=
    FileExists(ExpandConstant('{sys}\drivers\ser2pl64.sys')) or
    FileExists(ExpandConstant('{sys}\drivers\ser2pl.sys')) or
    FileExists(ExpandConstant('{win}\SysWOW64\drivers\ser2pl64.sys')) or
    FileExists(ExpandConstant('{win}\SysWOW64\drivers\ser2pl.sys'));
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Code: Integer;
begin
  Result := '';

  if IsNet48 then
    exit;

  ExtractTemporaryFile('{#NetInstaller}');

  if not Exec(ExpandConstant('{tmp}\{#NetInstaller}'), '/q /norestart', '',
    SW_SHOW, ewWaitUntilTerminated, Code) then
  begin
    Result := 'Не удалось запустить установщик .NET Framework 4.8.';
    exit;
  end;

  if Code = 3010 then
    NeedsRestart := True;

  if not IsNet48 then
    Result := 'NET Framework 4.8 не установлен. Перезагрузите компьютер и запустите установку снова.';
end;


