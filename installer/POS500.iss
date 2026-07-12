; =============================================================
; POS-500 — Instalador (Inno Setup 6)
; Compilar:  ISCC.exe POS500.iss
; Requiere:  ..\publish\ generado con:
;   dotnet publish src/POS500.App -c Release -r win-x64 --self-contained true -o publish
; =============================================================

#define AppNombre "POS-500"
#define AppVersion "1.0.0"
#define AppEditor "Yuber Santana"
#define AppExe "POS500.App.exe"

[Setup]
AppId={{9A4C7D31-2E68-4B15-A0F9-POS500SYSTEM}
AppName={#AppNombre}
AppVersion={#AppVersion}
AppPublisher={#AppEditor}
DefaultDirName={autopf}\{#AppNombre}
DefaultGroupName={#AppNombre}
OutputDir=Output
OutputBaseFilename=POS500_Setup_{#AppVersion}
Compression=lzma2
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
WizardStyle=modern
DisableProgramGroupPage=yes
UninstallDisplayIcon={app}\{#AppExe}
SetupIconFile=..\src\POS500.App\Assets\pos500.ico

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[Tasks]
Name: "escritorio"; Description: "Crear acceso directo en el escritorio"; \
  GroupDescription: "Accesos directos:"

[Files]
; Aplicación publicada (self-contained: no requiere instalar .NET)
Source: "..\publish\*"; DestDir: "{app}"; \
  Excludes: "POS500.App.dll.config"; \
  Flags: ignoreversion recursesubdirs createallsubdirs
; La configuración (cadena de conexión) NUNCA se pisa en actualizaciones
Source: "..\publish\POS500.App.dll.config"; DestDir: "{app}"; \
  Flags: onlyifdoesntexist uninsneveruninstall
; Scripts de base de datos y documentación
Source: "..\scripts\db\001_create_schema.sql"; DestDir: "{app}\scripts\db"; Flags: ignoreversion
Source: "..\scripts\db\002_seed_data.sql"; DestDir: "{app}\scripts\db"; Flags: ignoreversion
Source: "..\scripts\db\003_crear_usuario_dedicado.sql"; DestDir: "{app}\scripts\db"; Flags: ignoreversion
Source: "..\scripts\db\004_reparar_acentos.sql"; DestDir: "{app}\scripts\db"; Flags: ignoreversion
Source: "..\docs\INSTALL.md"; DestDir: "{app}\docs"; Flags: ignoreversion
Source: "..\docs\MANUAL.md"; DestDir: "{app}\docs"; Flags: ignoreversion

[Dirs]
; La app escribe logs\ y ajustes.json junto al ejecutable:
; los usuarios estándar necesitan permiso de modificación
Name: "{app}"; Permissions: users-modify
Name: "{app}\logs"; Permissions: users-modify

[Icons]
Name: "{group}\{#AppNombre}"; Filename: "{app}\{#AppExe}"
Name: "{group}\Manual de usuario"; Filename: "{app}\docs\MANUAL.md"
Name: "{autodesktop}\{#AppNombre}"; Filename: "{app}\{#AppExe}"; Tasks: escritorio

[Run]
Filename: "{app}\{#AppExe}"; Description: "Abrir {#AppNombre} ahora"; \
  Flags: nowait postinstall skipifsilent

[UninstallDelete]
; Los logs se van con la app; ajustes.json y la BD (MySQL) se conservan
Type: filesandordirs; Name: "{app}\logs"

[Code]
{ ---------------------------------------------------------------
  POS-500 necesita MySQL. Antes de instalar comprobamos que exista
  el servicio; si no está, avisamos con el enlace de descarga en vez
  de dejar que el usuario descubra el problema al abrir la app.
  La BASE DE DATOS no hace falta crearla a mano: POS-500 la crea sola
  en el primer arranque (esquema + roles + permisos).
  --------------------------------------------------------------- }

function ServicioMySqlInstalado(): Boolean;
var
  Salida: AnsiString;
  Temporal: String;
  Codigo: Integer;
begin
  Result := False;
  Temporal := ExpandConstant('{tmp}\mysql_check.txt');
  { 'sc query' devuelve 0 si el servicio existe }
  if Exec(ExpandConstant('{cmd}'), '/C sc query MySQL80 > "' + Temporal + '" 2>&1',
          '', SW_HIDE, ewWaitUntilTerminated, Codigo) then
  begin
    if Codigo = 0 then
      Result := True
    else
    begin
      { Algunas instalaciones usan otro nombre de servicio }
      if Exec(ExpandConstant('{cmd}'),
              '/C sc query state= all | findstr /I "MySQL" > "' + Temporal + '"',
              '', SW_HIDE, ewWaitUntilTerminated, Codigo) then
        Result := (Codigo = 0);
    end;
  end;
end;

function InitializeSetup(): Boolean;
var
  Respuesta: Integer;
begin
  Result := True;
  if not ServicioMySqlInstalado() then
  begin
    Respuesta := MsgBox(
      'POS-500 guarda las ventas en MySQL, y no encontramos MySQL instalado en este equipo.' + #13#10 + #13#10 +
      'Instala primero "MySQL Community Server 8.x" (opción "Server only") desde:' + #13#10 +
      '   https://dev.mysql.com/downloads/installer/' + #13#10 + #13#10 +
      'La base de datos NO hace falta crearla a mano: POS-500 la crea sola la primera vez que se abre.' + #13#10 + #13#10 +
      '¿Continuar igual con la instalación?',
      mbConfirmation, MB_YESNO);
    Result := (Respuesta = IDYES);
  end;
end;
