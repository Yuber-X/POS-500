; =============================================================
; POS-500 — ACTUALIZADOR (Inno Setup 6)
; Compilar:  ISCC.exe POS500_Update.iss
; Requiere:  ..\publish\ generado con:
;   dotnet publish src/POS500.App -c Release -r win-x64 --self-contained true -o publish
;
; POR QUÉ EXISTE
; --------------
; El instalador completo pesa cientos de megas porque arrastra MySQL, AnyDesk y
; Google Drive. Para cambiar solo la aplicación eso es absurdo: obliga a mandar
; el paquete entero por WhatsApp o Drive cada vez que se corrige una pantalla.
;
; Este .exe reemplaza SOLO la aplicación:
;   · no trae MySQL, ni AnyDesk, ni Google Drive
;   · no pregunta carpeta: usa la que ya tiene la instalación
;   · no toca la base de datos ni sus datos
;   · conserva la cadena de conexión (POS500.App.dll.config) y los ajustes de
;     cada terminal (ajustes.json: impresora, tamaño de texto, avisos)
;
; El esquema de la base lo pone al día la propia aplicación en el primer
; arranque (VerificadorBaseDatos.ActualizarEsquemaAsync): agrega columnas y
; siembra lo que falte, nunca borra. Por eso el actualizador NO necesita la
; contraseña de MySQL.
;
; SI POS-500 NO ESTÁ INSTALADO, este .exe se niega a correr y manda a usar
; POS500_Setup_x.y.z.exe. Instalar "la actualización" sobre una PC limpia
; dejaría la aplicación sin MySQL, que es el error más caro de diagnosticar:
; parece un problema del programa y en realidad falta la base de datos.
;
; LA LECCIÓN DEL 2026-09-05 (FAControl)
; ------------------------------------
; Una actualización "terminó bien" y la aplicación siguió siendo la vieja: los
; archivos estaban en uso, Windows los difirió al próximo reinicio y el
; asistente igual dijo que había terminado. El cliente se enteró días después.
; De ahí salen las tres defensas de este archivo: AppMutex, CloseApplications y
; la comprobación de versión al final.
; =============================================================

#define AppNombre "POS-500"
#define AppVersion "1.3.1"
#define AppEditor "Yuber Santana"
#define AppExe "POS500.App.exe"
#define AppTelefono "849-438-0242"
#define AppMutexNombre "Global\POS500.App.Instancia"

[Setup]
; MISMO AppId que el instalador: así Windows lo ve como la misma aplicación, el
; actualizador hereda la carpeta ya elegida y no aparece dos veces en "Agregar
; o quitar programas".
AppId={{9A4C7D31-2E68-4B15-A0F9-POS500SYSTEM}
AppName={#AppNombre}
AppVersion={#AppVersion}
AppPublisher={#AppEditor}
AppSupportPhone={#AppTelefono}
; Primera defensa: si la aplicación está abierta, ni empieza.
AppMutex={#AppMutexNombre}
DefaultDirName={autopf}\{#AppNombre}
DefaultGroupName={#AppNombre}
OutputDir=Output
OutputBaseFilename=POS500_Update_{#AppVersion}
Compression=lzma2
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
WizardStyle=modern
SetupIconFile=..\src\POS500.App\Assets\pos500.ico
UninstallDisplayIcon={app}\{#AppExe}

; --- Lo que hace corta la actualización ---
; UsePreviousAppDir es el valor por defecto, pero se declara: es LA razón de que
; se pueda saltear la pantalla de carpeta sin riesgo de instalar en otro lado.
UsePreviousAppDir=yes
UsePreviousGroup=yes
UsePreviousTasks=yes
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=yes
DisableWelcomePage=no

; Segunda defensa: si algún archivo quedó tomado, Inno lo detecta por Restart
; Manager, ofrece cerrar el programa y lo vuelve a abrir al terminar — en vez de
; pedir reiniciar Windows y dejar la copia a medias.
CloseApplications=yes
CloseApplicationsFilter=*.exe,*.dll
RestartApplications=yes

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[Messages]
spanish.WelcomeLabel1=Actualizar [name]
spanish.WelcomeLabel2=IMPORTANTE: cierre [name] antes de continuar. Si el programa está abierto, Windows no puede reemplazar sus archivos y la actualización queda a medias.%n%nSe va a actualizar [name] a la versión {#AppVersion} en este equipo.%n%nSolo se reemplaza el programa. NO se toca la base de datos: las ventas, las facturas, los productos, los clientes y los usuarios quedan igual. Los ajustes de esta caja (impresora, tamaño de texto) también se conservan.%n%nAl terminar, la pantalla de inicio muestra abajo "Versión {#AppVersion}": ahí se confirma que entró.
spanish.FinishedLabel=La actualización terminó. Al abrir [name] por primera vez, el sistema acomoda la base de datos solo; puede tardar unos segundos más de lo normal.%n%nCompruebe en la pantalla de inicio que diga "Versión {#AppVersion}".

[Tasks]
; Va sin marcar: el acceso directo del escritorio ya existe de la instalación
; original. Está por si el cliente lo borró y lo quiere de vuelta.
Name: "escritorio"; Description: "Volver a crear el acceso directo en el escritorio"; \
  GroupDescription: "Accesos directos:"; Flags: unchecked

[Files]
; La aplicación publicada. `ignoreversion` es deliberado: los archivos
; self-contained de .NET no siempre suben de versión entre builds, y sin esto
; Inno podría dejar el viejo por creerlo igual de nuevo.
Source: "..\publish\*"; DestDir: "{app}"; \
  Excludes: "POS500.App.dll.config"; \
  Flags: ignoreversion recursesubdirs createallsubdirs

; ⚠ LA CADENA DE CONEXIÓN NO SE PISA. `onlyifdoesntexist` es lo único que
; separa una actualización limpia de dejar al cliente sin poder abrir el
; programa: si se sobrescribiera con la del desarrollo, apuntaría a una base
; que en esa PC no existe —o entraría como root con otra contraseña.
Source: "..\publish\POS500.App.dll.config"; DestDir: "{app}"; \
  Flags: onlyifdoesntexist uninsneveruninstall

; Los scripts de base de datos se actualizan igual. No se ejecutan solos —la app
; aplica lo que falta al arrancar—, pero tienen que estar por si hay que correr
; una migración a mano por Workbench. Se excluyen a propósito:
;   · 999_rollback.sql, que BORRA la base entera;
;   · 006_*, que lleva el hash de la cuenta de rescate del desarrollador.
Source: "..\scripts\db\*.sql"; DestDir: "{app}\scripts\db"; \
  Excludes: "999_rollback.sql,006_*"; \
  Flags: ignoreversion
Source: "..\docs\INSTALL.md"; DestDir: "{app}\docs"; Flags: ignoreversion
Source: "..\docs\MANUAL.md"; DestDir: "{app}\docs"; Flags: ignoreversion

[Icons]
Name: "{group}\{#AppNombre}"; Filename: "{app}\{#AppExe}"
Name: "{group}\Manual de usuario"; Filename: "{app}\docs\MANUAL.md"
Name: "{autodesktop}\{#AppNombre}"; Filename: "{app}\{#AppExe}"; Tasks: escritorio

[Run]
Filename: "{app}\{#AppExe}"; Description: "Abrir {#AppNombre} ahora"; \
  Flags: nowait postinstall skipifsilent

; [Code] va ÚLTIMO: todo lo que sigue a esta línea se lee como Pascal.
[Code]

{ Clave de desinstalación que escribió el instalador original. Si no está, en
  esta PC no hay POS-500 y este .exe no es el que corresponde.

  El GUID va LITERAL y tiene que coincidir con el AppId de arriba. No se usa el
  preprocesador acá por dos razones: el AppId de Inno lleva las llaves dobles
  del formato de la sección [Setup] y la clave no coincidiría, y además el
  preprocesador expande las directivas INCLUSO dentro de estos comentarios. }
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

function RutaDesinstalacion(): String;
begin
  Result := 'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\' +
            '{9A4C7D31-2E68-4B15-A0F9-POS500SYSTEM}_is1';
end;

function EstaInstalado(): Boolean;
begin
  { Los dos hives: el instalador corre como admin (HKLM), pero una instalación
    vieja "solo para mí" habría quedado en HKCU. }
  Result := RegKeyExists(HKEY_LOCAL_MACHINE, RutaDesinstalacion()) or
            RegKeyExists(HKEY_CURRENT_USER, RutaDesinstalacion());
end;

{ Tercera defensa, y la que de verdad cierra el agujero del 2026-09-05.

  Después de copiar, se lee la versión del .exe que quedó EN DISCO y se compara
  con la que este actualizador traía. Si Windows difirió los archivos al próximo
  reinicio, acá se ve: el ejecutable sigue diciendo la versión vieja.

  Sin esta comprobación el único que se entera es el cliente —días después, y
  creyendo que la versión nueva no sirve. }
procedure CurStepChanged(CurStep: TSetupStep);
var
  Instalada: String;
  Destino: String;
begin
  if CurStep <> ssPostInstall then
    Exit;

  Destino := ExpandConstant('{app}\{#AppExe}');

  if not FileExists(Destino) then
  begin
    MsgBox('La actualización no encontró {#AppNombre} en:' + #13#10 + Destino + #13#10 + #13#10 +
           'Avise al soporte antes de seguir usando el programa: {#AppTelefono}.',
           mbCriticalError, MB_OK);
    Exit;
  end;

  if not GetVersionNumbersString(Destino, Instalada) then
    Exit;   { sin datos de versión no se puede afirmar nada; no se molesta al usuario }

  { OJO: ninguna línea puede EMPEZAR con #13 — el preprocesador de Inno lee un
    '#' al principio de línea como una directiva y aborta la compilación. Por eso
    los saltos de línea van siempre pegados al texto anterior. }
  if Pos('{#AppVersion}', Instalada) <> 1 then
    MsgBox('LA ACTUALIZACIÓN NO SE COMPLETÓ.' + #13#10 + #13#10 +
           '{#AppNombre} quedó en la versión ' + Instalada +
           ' y debía quedar en la {#AppVersion}.' + #13#10 + #13#10 +
           'Casi siempre es porque el programa estaba abierto y Windows no pudo ' +
           'reemplazar sus archivos.' + #13#10 + #13#10 +
           'Qué hacer: cierre {#AppNombre} por completo (revise que no haya quedado ' +
           'abierto en otra sesión de Windows) y vuelva a ejecutar esta ' +
           'actualización.' + #13#10 + #13#10 +
           'Si vuelve a pasar, llame al soporte: {#AppTelefono}.',
           mbCriticalError, MB_OK);
end;

function InitializeSetup(): Boolean;
begin
  Result := EstaInstalado();
  if not Result then
  begin
    MsgBox('En este equipo no hay ninguna instalación de {#AppNombre}.' + #13#10 + #13#10 +
           'Este archivo es solo para ACTUALIZAR una instalación que ya funciona: ' +
           'no trae MySQL, que es la base de datos que {#AppNombre} necesita.' + #13#10 + #13#10 +
           'Para instalar por primera vez use POS500_Setup_{#AppVersion}.exe.',
           mbCriticalError, MB_OK);
    Exit;
  end;

  { Antes de tocar un solo archivo. Si está abierto, acá se para -con un
    mensaje que dice qué hacer- en vez de reventar a mitad de la copia. }
  Result := ExigirAplicacionCerrada();
end;
