# Changelog — POS-500

Formato: [Keep a Changelog](https://keepachangelog.com/es/1.0.0/). Fechas en hora de República Dominicana.

## [Sin publicar] — Último update (pendiente de prueba de Yuber)

> Rama `feature/backlog-precio-costo-y-asistente-ia`. Commiteado local, SIN push.

### Agregado — Precio de costo del producto (backlog contratado)

- El producto ahora guarda el **costo "a como llega"** (`precio_costo`, opcional)
  aparte del **precio de venta** (la columna `precio` de siempre, intacta: la
  venta, el ticket y el histórico no cambian).
- Formulario con los dos precios y la **ganancia/pérdida por unidad en vivo**.
- Columna "Costo" en la lista de productos. `MargenUnitario` en el modelo.
- Migración `007_precio_costo.sql` (+ rollback) idempotente y `001` para bases
  nuevas. `VerificadorBaseDatos` agrega la columna en instalaciones existentes
  al actualizar (si no, el primer SELECT tumbaría el arranque de un cliente viejo).
- 4 pruebas nuevas (82 en verde).

### Agregado — Cuadre: productos vendidos del día (backlog contratado, tipo POS-400)

- El cierre ya mostraba el desglose por cajero; faltaba la sección **"PRODUCTOS
  VENDIDOS"** del POS-400. Ahora se ven en pantalla (tabla nueva en el Cuadre) y
  se imprimen en el cierre, con el mismo alcance (general = todos los cajeros, o
  el cajero elegido). Respeta el RBAC: un Cajero solo ve lo suyo.

### Agregado — Asistente IA "Aumentar inteligencia" (Fases 1-3 de `docs/ASISTENTE-IA.md`)

- **Capa opcional y online**; el POS base funciona igual sin ella. Sin key o sin
  activar, el asistente solo lo dice con amabilidad.
- **Motor** (`Services/IA`): `AsistenteClaudeService` habla con la Messages API
  de Anthropic con bucle de **tool-use**; el modelo solo puede pedir herramientas
  de `RegistroHerramientas` (`buscar_producto`, `resumen_del_dia`,
  `productos_vendidos_hoy`), que **envuelven Services que ya validan permisos**.
  Una negación vuelve como `ACCESO_DENEGADO` y el dato nunca llega al modelo.
- **Seguridad**: API key cifrada con DPAPI (reusa `Secreto`), nunca en claro ni
  en logs. El prompt no es la frontera; lo son los Services. Tope de tokens/día.
- **Personaje "Chispa"**: `PersonajeClaudeControl` (pixel-art por código, 5
  ánimos) en un overlay flotante del shell, en todas las páginas.
- **Configuración → "Inteligencia (Claude)"** (solo Admin): colocar/probar la
  key, elegir modelo (default **Sonnet 5.5**), tope de tokens y correo del
  técnico. "Aumentar inteligencia" muestra los planes, abre la página de Claude
  y avisa a Yuber por correo (una vez).
- Diseño en `docs/ASISTENTE-IA.md`; arte en `docs/personaje/` (+ preview HTML).
- 5 pruebas nuevas (87 en verde). **Falta la parte de Yuber**: key real por
  AnyDesk, prueba visual y aprobar el push. Fases 4-6 quedan pendientes.

## [1.3.1] — 2026-10-03 · La actualización se frena si POS-500 está abierto

La aplicación es **idéntica a la 1.3.0**: lo que cambia es el instalador.

### Corregido

- **"DeleteFile falló; código 5. Acceso denegado"** al actualizar (reportado por
  el cliente el 2026-10-03, sobre `BCrypt-Net-Next.dll`). Pasaba porque POS-500
  estaba abierto: un DLL cargado en un proceso vivo no se puede borrar, y
  Windows devuelve *acceso denegado* —no "archivo en uso"—, así que el mensaje
  ni siquiera deja claro qué está pasando.

  La defensa que debía evitarlo (`AppMutex`) **no podía funcionar en esta
  actualización**: el mutex lo crea la aplicación y solo desde la 1.3.0. Al
  actualizar desde la 1.2.0 —que es lo que tenía el cliente— no hay ningún
  mutex que mirar, así que el asistente arrancaba creyendo que no había nada
  abierto y reventaba a mitad de la copia.

  Ahora, **antes de tocar un solo archivo**, el instalador pregunta por el
  PROCESO (vía WMI, que no depende de la versión instalada ni del idioma de
  Windows) y, si está corriendo, se para con un mensaje que dice qué hacer —
  incluido revisar si quedó abierto en otra sesión de Windows— y un botón de
  Reintentar. Vale para el actualizador y para el instalador completo.

## [1.3.0] — 2026-10-01 · Rescate del desarrollador e impresión

Dos reportes del mismo día: un cliente olvidó la contraseña del Admin y quedó
afuera (POS-500 no tenía ninguna puerta de rescate; FAControl sí, desde julio),
y otro reportó "errores de print, no reconoce la impresora".

### Impresión

- **Ya se puede ELEGIR la impresora** (Configuración → Impresión y ticket). El
  ajuste existía en `ajustes.json` desde el principio y la impresión lo usaba,
  pero **ninguna pantalla lo escribía**: quedaba siempre vacío y el ticket salía
  por la predeterminada de Windows, sin forma de cambiarlo. Eso es lo que el
  cliente vivía como "no reconoce la impresora".
- **Se ve qué le pasa a la impresora**, ahí mismo y en rojo cuando hay problema:
  sin papel, papel atascado, tapa abierta, sin conexión, en pausa, en error, o
  cuántos trabajos tiene esperando. Con botón "Actualizar", porque una impresora
  de red se cae y se recupera sola.
- **Botón "Imprimir prueba"**, que sale por el mismo camino que un ticket real
  (misma impresora, mismo ancho, mismo método). Probar con el Bloc de notas no
  sirve: usa otra impresora y otro papel.
- **Botón "Ver la cola de impresión"**, que abre la cola de esa impresora —donde
  se cancelan los tickets atascados cuando estuvo en error.
- **Aviso al cajero cuando el ticket no va a salir.** Mandar a imprimir casi
  nunca falla, porque el que recibe el trabajo es el spooler de Windows, no la
  impresora: con la impresora apagada o en error, el ticket se encola igual y el
  POS daba todo por bien. Ahora, después de mandarlo, se mira el estado y si hay
  problema se avisa —diciendo cuál es y cuántos trabajos hay esperando— aclarando
  que **la factura ya quedó registrada**.
- **Si la impresora configurada ya no está instalada**, se dice cuál era y se
  abre la vista previa para poder imprimir por otra, en vez de fallar sin más.
- **El ticket ya respeta el tamaño de papel** (80 mm u hoja Carta). También
  estaba en `ajustes.json` sin que nadie lo leyera: el ticket se dibujaba siempre
  de 80 mm, y en una impresora láser con hoja Carta eso sale como una tira
  angosta en una esquina.

### Agregado

- **Cuenta del desarrollador (rol `Programador`).** Autoridad total y blindada:
  ningún Admin la ve en la lista de usuarios, ni la edita, ni la desactiva, ni
  le cambia la contraseña, ni puede asignar ese rol. Se entra con ella y se le
  restablece la contraseña al Admin desde Usuarios, **sin perder un solo dato**.
  La contraseña viaja únicamente como hash BCrypt cost 12, y el script que la
  explica no va en el instalador. Cada login de esa cuenta queda en la auditoría
  y como Warning en el log.
- **El wizard de primer arranque no cambia.** La cuenta existe desde el minuto
  cero, pero el cliente ve lo mismo de siempre: `ExisteAlgunUsuarioAsync` no
  cuenta a los Programadores.
- **Código de rescate para volver a cero** (en el login, Ctrl+Alt+R). Borra los
  usuarios del negocio y deja la instalación pidiendo la cuenta inicial otra vez.
  Es para una instalación todavía virgen —recién puesta o mal configurada—, no
  para cualquier momento: **se niega si hay facturas o cuadres**, porque las
  facturas referencian a quien las emitió y quedarían sin emisor. Productos y
  clientes no se tocan. Pide el código, después escribir REINICIAR y después dos
  confirmaciones.

### Corregido

- **El botón de salir mostraba un cuadrado vacío.** Usaba el carácter `⏻`
  (U+23FB), que no está ni en Segoe UI ni en Segoe MDL2 Assets —solo en Segoe UI
  Symbol, y WPF no siempre llega hasta ahí. Ahora usa el glifo PowerButton de
  Segoe MDL2 Assets, la misma familia que el resto de los íconos del sidebar.

### Notas de actualización

- La base se pone al día sola al abrir: la cuenta de rescate se siembra en el
  arranque y es idempotente (si ya está, no se le pisa la contraseña a quien se
  la haya cambiado). Si el usuario de MySQL no puede insertar, **la app abre
  igual** y queda el aviso en el log; para hacerlo a mano está
  `scripts/db/006_rol_y_usuario_programador.sql`.

## [1.2.0] — 2026-08-16 · Comisión del vendedor y el respaldo arreglado

Segunda tanda de lo que se le mejoró al punto de venta mientras vivía dentro de
FAControl. La 1.1.0 trajo lo de hasta el 31 de julio; esto es lo de después.

### Agregado

- **Comisión del vendedor.** Un porcentaje sobre lo que cada quien vende, que se
  activa en Configuración. Aparece en **Vender** junto al subtotal —para que el
  cajero sepa cuánto lleva ganado— y en el **cuadre del día**, con su columna
  por cajero: el total del día no sirve para saber a quién se le paga cuánto.
  También sale en la **exportación a Excel**, en la hoja de cuadres: es la hoja
  con la que se le paga al empleado. Es del NEGOCIO y no de la terminal, igual
  que el ITBIS: si el dueño fija 5%, ese 5% rige en las tres cajas.
- **La comisión puede salir o no en la factura**, con su propia casilla. Empieza
  apagada: enseñarle al cliente lo que gana el vendedor es una decisión del
  dueño y nadie la toma por él. Cuando sale, va debajo del total como desglose
  —el cliente paga lo mismo, no es un cargo extra.
- **La base se pone al día sola al actualizar.** Hasta ahora el esquema solo se
  creaba cuando la base no existía; a una base que ya estaba no la tocaba nadie.
  Con eso, instalar esta versión sobre una anterior habría hecho que la
  aplicación **no abriera**: el primer SELECT pediría una columna inexistente,
  con los datos intactos pero inalcanzables.

### Corregido

- **Los acentos se perdían al restaurar un respaldo.** El .sql se leía línea por
  línea y se escribía con la codificación de consola de Windows (CP850 en
  español) en vez de UTF-8; MySQL cortaba el texto en el primer byte inválido y
  **"José Ángel" entraba como "Jos"**. Sin error y sin aviso: se descubría con
  los nombres ya cargados. Es el camino que se usa para migrar de PC, así que
  el daño caía justo cuando el cliente estrenaba computadora.
- **Un respaldo a medias parecía completo.** El .sql se escribía directo al
  destino: si mysqldump moría a la mitad quedaba un archivo truncado con toda
  la cara de estar bien, y eso solo se nota el día que hace falta. Ahora se arma
  aparte y se renombra al final.
- **El respaldo podía colgar la aplicación.** Los errores de MySQL se leían
  recién al terminar; pasados los 4 KB, los dos procesos se quedaban esperándose
  y la ventana no volvía nunca. Se leen en paralelo, y hay un techo de 15
  minutos por si MySQL deja de responder.
- **El error real de MySQL no llegaba a pantalla** al restaurar: lo tapaba un
  "se está cerrando la canalización", que es el síntoma. Ahora se muestra lo que
  dijo MySQL.
- **Restaurar un archivo que no era un respaldo** arrancaba igual y moría a la
  mitad, con la base ya tocada. Ahora se rechaza antes de empezar.

### Instalador

- **`POS500_Setup_1.2.0.exe`** (885 MB) con MySQL, AnyDesk y Google Drive.
- **MySQL pasa al bundle completo** (593 MB) en vez del instalador web de 2 MB.
  El web descarga al correr: necesita internet en el local y, en una instalación
  real de FAControl, se salteó la pantalla donde se elige la contraseña de root
  y nadie supo cuál quedó puesta.

### Notas

- El **respaldo se sigue llevando los triggers** (`--triggers`). POS-500
  sincroniza `usuario_permiso` con ellos; un respaldo sin triggers restaura los
  datos y deja la base coja: el próximo usuario que se cree nace sin permisos.
  FAControl los había sacado del dump porque allá no hacían falta.
- Migración `005_comision_vendedor.sql` (+ rollback), idempotente. No hace falta
  correrla a mano: la aplicación la aplica al arrancar.
- 27 pruebas nuevas (132 en total: 69 de servicios + 63 de integración). Las del respaldo corren contra MySQL de
  verdad: el fallo de los acentos vivía en la frontera entre los dos procesos y
  cualquier simulación se lo perdía.

## [1.0.1] — 2026-07-12

### Added
- **Cambio rápido de usuario**: botón junto al de cerrar sesión en el pie del menú. Cierra la
  sesión actual y pide credenciales de nuevo **sin cerrar la aplicación** (pensado para el relevo
  de turno). Si el nuevo usuario no entra, la app se cierra: nunca queda una pantalla abierta con
  la sesión de otro. El menú, los permisos y las pantallas se recalculan para quien entra.

### Fixed
- **Los botones de las filas (Editar, Eliminar, Anular, Quitar) no aparecían la primera vez** que
  se entraba a Clientes, Productos, Comprobantes o Usuarios; salían recién al cambiar de pantalla
  y volver. Causa: las columnas de acciones usaban ancho automático y, con la virtualización del
  DataGrid, en la primera carga no hay filas realizadas — la columna se medía contra el encabezado
  vacío (~20px) y los botones quedaban fuera. Ahora tienen ancho fijo y aparecen desde el primer
  render. Reproducido y verificado con un DataGrid de prueba.

## [1.0.0] — 2026-07-12 · Fase 7 (Empaquetado) — TODAS LAS FASES COMPLETAS

### Added
- **Ícono de la aplicación**: una **tienda** (toldo a rayas con festón, escaparate con cruceta y
  puerta con arco) sobre cuadrado redondeado indigo. 7 tamaños (16–256px), legible incluso a 16px.
  Se ve en el Explorador, la barra de tareas, todas las ventanas y el instalador.
- **Instalador** `POS500_Setup_1.0.0.exe` (Inno Setup 6, español, 60 MB): app **self-contained**
  (el cliente NO necesita instalar .NET). **Comprueba que MySQL esté instalado** y, si falta,
  avisa con el enlace de descarga antes de continuar. El `App.config` no se pisa en actualizaciones.
- **La base de datos se crea sola** en el primer arranque (esquema + roles + permisos), como en
  PrestControl: no hay que ejecutar scripts a mano.
- `scripts/db/003_crear_usuario_dedicado.sql`: usuario MySQL `pos500` con permisos mínimos, para
  no correr como root en producción.
- **`docs/INSTALL.md`**: guía técnica paso a paso (MySQL, instalación, primer arranque, usuario
  dedicado, checklist, migración de PC, problemas comunes).
- **`docs/MANUAL.md`**: manual del usuario final en lenguaje sencillo, con el respaldo destacado.

## [Unreleased]

### Fixed — Escala de texto y acentos (2026-07-12, reportado por Yuber)
- **Tildes y ñ se rompían** en los encabezados de tablas y en las etiquetas de las tarjetas
  ("CAÑÓN", "Cédula", "Descripción" salían con el acento suelto). Causa: `Typography.Capitals =
  AllSmallCaps` — la fuente no tiene glifos de versalita para letras acentuadas y WPF los
  componía mal. Retirado de `Texto.MicroLabel` y `Tabla.Encabezado`.
- **El menú principal no cabía** con el texto en Mediano/Grande: "Usuarios" y "Configuración"
  quedaban fuera de la pantalla y eran inalcanzables. El sidebar ahora tiene scroll vertical.
- **Los montos de las tarjetas se cortaban a la mitad** al agrandar el texto. Ahora el número se
  encoge solo si no cabe (`Viewbox` con `StretchDirection=DownOnly`): a tamaño normal se ve igual,
  y `RD$ 12,345,678.90` entra completo incluso en Grande. Afecta Panel, Reportes, Cuadre, Almacén
  y Caducidad.
- **Las tablas recortaban la columna principal** (en Productos apenas se veía la primera letra del
  nombre): las columnas `*` colapsaban al reducirse el ancho lógico. Ahora tienen `MinWidth`.
- **Los botones de las tablas se cortaban** ("Quitar" → "quit"): las columnas de acciones pasaron
  a ancho automático, así el botón nunca queda a medias.
- **Las barras de filtros se salían** (el botón "Ver e imprimir" del cuadre quedaba incompleto):
  ahora usan `WrapPanel` y bajan de línea en vez de recortarse.
- 2 tests nuevos (97): tildes y ñ sobreviven el viaje app → MySQL → app.

### Added — Fase 6: Administración y Configuración (2026-07-12)
- **Admin de Usuarios** (SOLO Admin, regla de Yuber): crear empleados, **restablecer contraseñas
  sin conocer la anterior**, activar/desactivar y cambiar rol. Protecciones: el Admin no puede
  desactivarse a sí mismo ni quitarse los permisos de administración (quedaría fuera del sistema).
- **Permisos por usuario desde la misma pantalla**: el rol siembra los permisos por defecto
  (triggers heredados del POS-400) y el Admin marca/desmarca casillas para afinar — por ejemplo
  quitarle a un Supervisor la edición de productos, o darle a un Cajero la anulación de facturas.
  Cada cambio queda auditado con el detalle (+[permisos añadidos] / -[quitados]).
- **Configuración ampliada** con las funciones de PrestControl:
  - *Apariencia*: tamaño de texto Pequeño/Mediano/Grande, se aplica al instante y **escala toda la
    interfaz, incluidos los encabezados de las tablas**.
  - *Respaldo*: respaldar y restaurar la base de datos (mysqldump/mysql, contraseña por `MYSQL_PWD`,
    nunca en la línea de comandos). Es el camino para **cambiar de equipo** conservando todo.
    Restaurar pide doble confirmación.
  - *Exportación a Excel*: manual y **automática cada N días** a una carpeta elegida (idéntica a
    PrestControl). Una hoja por tabla; `password_hash` jamás se exporta.
  - *Cierre de caja automático*: a la hora que elija el Admin, la app cierra el cuadre del día de
    todos los cajeros. Si estaba cerrada a esa hora, el cierre ocurre al volver a abrirla.
- **Cuadre general** (nuevo, por defecto): desglose de TODOS los cajeros en una sola vista con los
  totales del negocio, y botón para cerrar todos los turnos pendientes de una vez.
- **Impresión del cierre**: SIEMPRE con vista previa antes de imprimir y con tamaño elegible
  (ticket 80mm u hoja carta), con espacio para la firma del responsable.
- 16 tests nuevos (95 en total): permisos por rol y overrides, contraseñas hasheadas, el Cajero no
  puede administrar, el Admin no puede autobloquearse, cuadre general y cierre sin duplicar.

### Changed
- **ComboBox y DatePicker modernos**: el template por defecto de WPF se veía como Windows Forms
  (rectangular, gris, texto a la izquierda). Ahora bordes redondeados, hover indigo, chevron que
  se invierte al abrir, popup con sombra y **texto centrado** en la caja y en cada opción.

### Added — Fase 5 (Analítica, 2026-07-12)
- **Panel** (permiso `panel`): KPIs de ventas de hoy, ventas del mes con **variación vs. mes
  anterior**, ticket promedio y alertas de inventario (por caducar + stock bajo, con los umbrales
  de Configuración). Gráfico de barras de ventas diarias del mes (LiveCharts) y rankings de
  top cajeros y top productos.
- **Reportes por fecha** (permiso `reportes`): atajos Hoy / Ayer / Esta semana (empieza lunes) /
  Este mes / Mes pasado / Personalizado; KPIs del período (total vendido, facturas, ticket
  promedio, **ITBIS cobrado**), desglose por método de pago, tendencia diaria, top de productos
  y ventas por cajero.
- `AnaliticaRepository`: todo agrupado por **día de negocio** (UTC-4) y **excluyendo las
  facturas anuladas**, que se informan aparte sin sumar. Los totales se calculan en SQL con
  DECIMAL; los `double` solo existen dentro del gráfico (presentación).
- 15 tests nuevos (79 en total): rangos de fecha (incluidos los bordes de semana y el cambio de
  año), variación sin dividir entre cero, totales que excluyen anuladas, rankings ordenados y
  permisos exigidos.

### Added — Fase 4 (Operaciones, 2026-07-12)
- **Buscar Comprobante**: búsqueda por número de factura o cliente y rango de fechas evaluado
  por **día de negocio** (UTC-4: una venta de las 11pm pertenece a ese día). El alcance lo
  impone `FacturaService`, no la UI: sin `comprobantes_todos` un Cajero solo ve sus facturas
  aunque manipule los filtros.
- **Reimpresión**: el ticket sale idéntico al original (mismos totales, líneas y tasa de ITBIS
  histórica). Camino único compartido con la venta (`App.MostrarTicket`).
- **Anulación de facturas** (permiso `facturas_anular`): motivo obligatorio, **devuelve el stock**
  al inventario, marca `estado='anulada'` y queda auditada con acción `anular`. La factura nunca
  se borra. Anular dos veces es imposible (el UPDATE exige `estado='emitida'`), así que el stock
  jamás se duplica.
- **Cuadre de Caja**: facturas y total vendido, desglose por método de pago (calculado en SQL),
  **tiempo activo** del turno (tabla `sesion`, contando la sesión en curso), y las anuladas
  informadas aparte sin sumar al total. El cierre es **inmutable** (UNIQUE usuario+fecha).
  Un Cajero solo ve y cierra su propio turno; con `cuadre_todos` se elige cajero.
- `IDialogService.PedirTexto` + `PedirTextoWindow` (WPF no trae input box) para el motivo de anulación.
- 9 tests de integración nuevos (61 en total): anulación devuelve stock una sola vez, sin permiso
  no toca nada, el Cajero no puede espiar facturas ajenas, cuadre excluye anuladas, cierre único.

### Fixed
- `FacturaRepository`: el SELECT del detalle concatenaba columnas después del FROM y MySQL las
  leía como tablas ("Unknown database 'f'"). Columnas y FROM ahora van separados.

### Added — Ajustes de Yuber + Configuración inicial (2026-07-12)
- **Pantalla Configuración** (EXCLUSIVA del Admin) con 4 secciones: Datos del negocio
  (nombre y RNC opcional, se imprimen en el ticket), Cálculos e impuestos (ITBIS
  activable + tasa + redondeo), Ventas y facturación (mostrar/ocultar cliente en Vender)
  e Impresión y ticket (vista previa, copias, pie). Guardar exige permiso 'configuracion'
  y queda auditado con un resumen legible de los cambios.
- **ITBIS activable/desactivable**: al apagarlo desaparece de la pantalla Vender y del
  ticket, y las facturas se emiten con `itbis = 0` e `itbis_tasa = 0`
  (`ConfiguracionNegocio.ItbisTasaEfectiva`). Columna nueva `configuracion_negocio.itbis_activo`.
- **Impresión automática al cobrar**: el ticket sale solo, sin diálogo (default). La vista
  previa es opcional; si la impresión directa falla, se abre la vista previa para reintentar
  sin tocar la venta ya registrada.

### Changed
- Buscador de Vender: separación entre el nombre del producto y el "stock: N".
- Tests de integración serializados en una colección xUnit (compartían `SesionActual`
  estático y las BD de prueba; en paralelo se pisaban entre sí).
- 52 tests verdes (7 nuevos).

### Added — Fase 3 (2026-07-12)
- VentaService: ITBIS sobre subtotal (único redondeo AwayFromZero), modos de redondeo del
  total (centavo/peso/arriba), numeración atómica FOR UPDATE (F-0001 / F-2026-0001),
  emisión en UNA transacción con stock validado en la misma sentencia y auditoría.
- Pantalla Vender: escaneo por código de barras (código exacto agrega directo y limpia la
  caja), búsqueda por nombre, carrito con +/−/quitar, cliente OPCIONAL y ocultable
  (regla Yuber, configuracion_negocio.mostrar_cliente_en_venta), efectivo/cambio en vivo,
  COBRAR con manejo de stock concurrente.
- Ticket 80mm: mismo visual para pantalla e impresora (patrón PrestControl); datos del
  negocio desde la BD (jamás hardcodeados); impresión reintentable sin tocar la venta.
- ConfiguracionNegocioService (singleton en memoria) + docs/ITBIS.md.
- 15 tests nuevos (45 en total), incluidos los obligatorios: venta simple, ITBIS sobre
  subtotal, stock insuficiente revierte todo, emisión concurrente con números únicos.

### Added — Fase 2 (2026-07-11)
- Módulo Clientes: lista con búsqueda, formulario nuevo/editar, eliminación suave; cedula
  OPCIONAL y normalizada (000-0000000-0); edición restringida al permiso clientes_editar.
- Módulo Productos: CRUD con código de barras opcional único, precio decimal, stock,
  caducidad; filtros rápidos; auditoría con antes→después en precio/stock.
- Módulo Almacén: totales por SQL (productos, unidades, valor del inventario, stock bajo).
- Módulo Caducidad: semáforo mensual heredado del POS-400 (BLOCKERS #3) con pills de color
  y contadores de críticos; orden por proximidad.
- Navegación lista↔formulario con subpáginas (el sidebar mantiene la sección activa) y
  recarga automática al entrar a cada página (IPaginaAsincrona).
- 24 tests nuevos (30 en total): CalculadoraCaducidad al 100% de ramas, NormalizarCedula.

### Added — Fase 1 (2026-07-11)
- Solución completa POS500 (8 proyectos + 2 de tests) clonada de la arquitectura PrestControl.
- Esquema `pos500_db` (13 tablas, triggers de permisos) + seed de roles, probados en MySQL local.
- Login multiusuario: BCrypt cost 12, rate-limiting, wizard de cuenta inicial (crea al Admin),
  `SesionActual` con rol + permisos efectivos.
- Shell con sidebar de 11 módulos FILTRADO POR PERMISOS (Configuración solo aparece al Admin);
  navegación revalida permisos (defensa en profundidad). Páginas como placeholders.
- VerificadorBaseDatos: diagnóstico al arrancar + creación automática de la BD (schema con
  triggers + seed embebidos, ejecutados como bloques separados).
- 6 tests (3 unit SesionActual + 3 integración aprovisionamiento). App arranca y muestra login.

### Added
- Arranque del proyecto (2026-07-11): CLAUDE.md (spec de Claude Active + 2 reglas nuevas de Yuber:
  cliente opcional/ocultable en Vender, Configuración solo-Admin), DESIGN.md heredado de PrestControl,
  TODO.md, BLOCKERS.md.
