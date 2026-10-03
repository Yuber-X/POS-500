; =============================================================
; POS-500 — Instalador (Inno Setup 6)
; Compilar:  ISCC.exe POS500.iss
; Requiere:  ..\publish\ generado con:
;   dotnet publish src/POS500.App -c Release -r win-x64 --self-contained true -o publish
;
; PREREQUISITOS: si los instaladores de MySQL, AnyDesk y Google Drive estan en
; installer\prerequisitos\, el asistente ofrece instalarlos antes de abrir
; POS-500. Si NO estan, el instalador compila igual y esa pagina simplemente no
; aparece — asi el .iss sirve para armar el paquete completo o solo la app.
; Ver prerequisitos\LEEME.txt.
; =============================================================

#define AppNombre "POS-500"
#define AppVersion "1.3.1"
#define AppEditor "Yuber Santana"
#define AppExe "POS500.App.exe"
#define AppTelefono "849-438-0242"
; Mismo nombre que POS500.Common.AppInfo.MutexInstancia. Si la app está abierta,
; el asistente ni empieza: Windows no puede reemplazar archivos en uso y la
; instalación quedaría a medias diciendo que terminó bien (pasó en FAControl el
; 2026-09-05).
#define AppMutexNombre "Global\POS500.App.Instancia"

; --- Prerequisitos: nombre esperado de cada instalador ---
#define DirPrereq "prerequisitos"
#define ExeAnyDesk "AnyDesk.exe"
; Bundle COMPLETO de MySQL (593 MB): trae MySQL Server 8.0 y Workbench adentro.
; Reemplaza al instalador WEB de 2 MB, que descargaba todo al correr. En una
; instalacion real de FAControl (01-08-2026) esa descarga se salteo la pantalla
; "Accounts and Roles" —donde se elige la password de root— y nadie supo que
; contraseña quedo puesta. Con el bundle el asistente corre entero y sin internet.
#define ExeMySql "mysql-installer-community-8.0.46.0.msi"
#define ExeDrive "GoogleDriveSetup.exe"

; FileExists se evalua al COMPILAR: por eso el .iss sirve con y sin los archivos
#define TieneAnyDesk FileExists(AddBackslash(SourcePath) + DirPrereq + "\" + ExeAnyDesk)
#define TieneMySql   FileExists(AddBackslash(SourcePath) + DirPrereq + "\" + ExeMySql)
#define TieneDrive   FileExists(AddBackslash(SourcePath) + DirPrereq + "\" + ExeDrive)

[Setup]
AppId={{9A4C7D31-2E68-4B15-A0F9-POS500SYSTEM}
AppName={#AppNombre}
AppVersion={#AppVersion}
AppPublisher={#AppEditor}
AppSupportPhone={#AppTelefono}
AppMutex={#AppMutexNombre}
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

; --- Prerequisitos: una casilla por programa, solo si el instalador esta presente ---
#if TieneMySql
Name: "prereq_mysql"; Description: "Instalar MySQL Server (la base de datos de POS-500)"; \
  GroupDescription: "Programas necesarios:"
#endif
#if TieneAnyDesk
Name: "prereq_anydesk"; Description: "Instalar AnyDesk (para dar soporte a distancia)"; \
  GroupDescription: "Programas necesarios:"
#endif
#if TieneDrive
Name: "prereq_drive"; Description: "Instalar Google Drive (para subir los respaldos a la nube)"; \
  GroupDescription: "Programas necesarios:"
#endif

[Files]
; Aplicación publicada (self-contained: no requiere instalar .NET)
Source: "..\publish\*"; DestDir: "{app}"; \
  Excludes: "POS500.App.dll.config"; \
  Flags: ignoreversion recursesubdirs createallsubdirs
; La configuración (cadena de conexión) NUNCA se pisa en actualizaciones
Source: "..\publish\POS500.App.dll.config"; DestDir: "{app}"; \
  Flags: onlyifdoesntexist uninsneveruninstall
; Scripts de base de datos y documentacion.
; Por PATRON y no uno por uno: agregar una migracion nueva no deberia obligar a
; acordarse de tocar el instalador. Se excluye 999_rollback.sql a proposito:
; BORRA la base entera y no tiene nada que hacer en la maquina del cliente.
; El 006 tambien: lleva el hash de la cuenta de rescate del desarrollador y
; la explicacion de para que sirve.
Source: "..\scripts\db\*.sql"; DestDir: "{app}\scripts\db"; \
  Excludes: "999_rollback.sql,006_*"; \
  Flags: ignoreversion
Source: "..\docs\INSTALL.md"; DestDir: "{app}\docs"; Flags: ignoreversion
Source: "..\docs\MANUAL.md"; DestDir: "{app}\docs"; Flags: ignoreversion

; --- Prerequisitos: van a la carpeta temporal y se borran al terminar ---
#if TieneMySql
Source: "{#DirPrereq}\{#ExeMySql}"; DestDir: "{tmp}"; \
  Flags: deleteafterinstall; Tasks: prereq_mysql
#endif
#if TieneAnyDesk
Source: "{#DirPrereq}\{#ExeAnyDesk}"; DestDir: "{tmp}"; \
  Flags: deleteafterinstall; Tasks: prereq_anydesk
#endif
#if TieneDrive
Source: "{#DirPrereq}\{#ExeDrive}"; DestDir: "{tmp}"; \
  Flags: deleteafterinstall; Tasks: prereq_drive
#endif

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
; ---- Primero los prerequisitos, DESPUES la app ----
; Van con la interfaz VISIBLE a proposito: MySQL pide la contrasena de root y
; hay que elegirla con el cliente delante, no dejarla al azar ni escondida en
; un instalador silencioso que despues nadie sabe que puso.
#if TieneMySql
Filename: "msiexec.exe"; Parameters: "/i ""{tmp}\{#ExeMySql}"""; \
  StatusMsg: "Instalando MySQL Server…"; Tasks: prereq_mysql
#endif
#if TieneAnyDesk
Filename: "{tmp}\{#ExeAnyDesk}"; \
  StatusMsg: "Instalando AnyDesk…"; Tasks: prereq_anydesk
#endif
#if TieneDrive
Filename: "{tmp}\{#ExeDrive}"; \
  StatusMsg: "Instalando Google Drive…"; Tasks: prereq_drive
#endif

Filename: "{app}\{#AppExe}"; Description: "Abrir {#AppNombre} ahora"; \
  Flags: nowait postinstall skipifsilent

[UninstallDelete]
; Los logs se van con la app; ajustes.json y la BD (MySQL) se conservan
Type: filesandordirs; Name: "{app}\logs"

[Code]

{ ------------------------------------------------------------------
  ¿Está POS-500 abierto AHORA MISMO?

  POR QUÉ NO ALCANZA CON AppMutex. El mutex lo crea la aplicación, y solo
  desde la 1.3.0. Al actualizar una instalación ANTERIOR —que es justo lo que
  hace esta actualización— no hay ningún mutex que mirar: el asistente arranca
  creyendo que no hay nada abierto, llega a reemplazar los archivos y ahí
  revienta.

  Eso le pasó al cliente el 2026-10-03: "DeleteFile falló; código 5. Acceso
  denegado" sobre BCrypt-Net-Next.dll. Un DLL cargado en un proceso vivo NO se
  puede borrar, y Windows devuelve justamente ACCESO DENEGADO —no "archivo en
  uso"—, así que el mensaje ni siquiera deja claro qué pasa.

  Mirar el PROCESO funciona con cualquier versión instalada, vieja o nueva.
  ------------------------------------------------------------------ }
function ProcesoCorriendo(const Exe: String): Boolean;
var
  Localizador, Servicio, Procesos: Variant;
begin
  { WMI y no `tasklist`: no abre una consola que parpadee delante del cliente
    y no depende del idioma de Windows. Si WMI fallara, se asume que no está
    corriendo —fallar hacia el lado permisivo— y quedan las otras defensas:
    el mutex (desde la 1.3.0) y el Restart Manager.

    Las tres variables son obligatorias: el Pascal de Inno no deja encadenar
    llamadas COM sobre el resultado de una función (`CreateOleObject(...).
    ConnectServer(...)` no compila). }
  Result := False;
  try
    Localizador := CreateOleObject('WbemScripting.SWbemLocator');
    Servicio := Localizador.ConnectServer('.', 'root\CIMV2');
    Procesos := Servicio.ExecQuery('SELECT Name FROM Win32_Process WHERE Name = "' + Exe + '"');
    Result := Procesos.Count > 0;
  except
  end;
end;

{ Insiste hasta que lo cierren. Devuelve False solo si el usuario cancela. }
function ExigirAplicacionCerrada(): Boolean;
begin
  Result := True;
  while ProcesoCorriendo('{#AppExe}') do
  begin
    if MsgBox('{#AppNombre} está ABIERTO en este equipo.' + #13#10 + #13#10 +
              'Windows no puede reemplazar los archivos de un programa que está ' +
              'corriendo, así que hay que cerrarlo antes de seguir.' + #13#10 + #13#10 +
              'Qué hacer:' + #13#10 +
              '  1. Cierre {#AppNombre} por completo.' + #13#10 +
              '  2. Revise que no haya quedado abierto en OTRA sesión de Windows ' +
              '(si hay más de un usuario con sesión iniciada).' + #13#10 +
              '  3. Pulse Reintentar.' + #13#10 + #13#10 +
              'Si no aparece ninguna ventana de {#AppNombre}, reinicie el equipo y ' +
              'vuelva a ejecutar esta actualización.',
              mbError, MB_RETRYCANCEL) = IDCANCEL then
    begin
      Result := False;
      Exit;
    end;
  end;
end;

{ ---------------------------------------------------------------
  POS-500 necesita MySQL. Antes de instalar comprobamos que exista
  el servicio; si no está, avisamos con el enlace de descarga en vez
  de dejar que el usuario descubra el problema al abrir la app.
  La BASE DE DATOS no hace falta crearla a mano: POS-500 la crea sola
  en el primer arranque (esquema + roles + permisos).
  --------------------------------------------------------------- }

function ServicioMySqlInstalado(): Boolean;
var
  { Solo interesa el codigo de salida de 'sc query'; la salida se redirige a un
    temporal para que no aparezca en pantalla, y no se lee. }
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
  { Si se está reinstalando encima, los archivos en uso dan el mismo
    "DeleteFile falló; código 5" que sufrió el cliente con el actualizador. }
  Result := ExigirAplicacionCerrada();
  if not Result then
    Exit;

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
