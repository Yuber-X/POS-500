# TODO — POS-500

> Estado vivo del proyecto. Actualizar al cierre de cada bloque de trabajo.

## Último update — backlog contratado + asistente IA (2026-12-15)

> Rama `feature/backlog-precio-costo-y-asistente-ia`. Commiteado local, SIN push.

### Backlog contratado (About the POS-500.txt)
- [x] **Precio de costo** del producto, separado del precio de venta (+ margen, +
      migración 007, + auto-update de instalaciones viejas, + 4 pruebas)
- [x] **Cuadre: productos vendidos del día** (tipo POS-400) en pantalla e impresión
- [ ] **Port POS-500 desde FAControl a la versión solitaria + reinstalador**
      (MySQL, AnyDesk, Google Drive). DIFERIDO: necesita artefactos de build y la
      validación/smoke test de Yuber; empaquetar antes del review sería al revés
- [ ] Prueba manual de Yuber (precio de costo + cuadre)

### Asistente IA "Aumentar inteligencia" (mejora nueva, DESPUÉS del backlog)
- [x] Documento de diseño `docs/ASISTENTE-IA.md` (validado con decisiones de Yuber)
- [x] Personaje pixel-art de Claude + preview HTML (`docs/personaje/`)
- [ ] Fase 1: cliente HTTP a la Anthropic API + DPAPI para la key + system prompt
- [ ] Fase 2: herramientas de solo lectura (reusan Services con su RBAC)
- [ ] Fase 3: panel + botón + `PersonajeClaudeControl` WPF + selector de modelo
- [ ] Fase 4: guía/pre-llenado con confirmación humana
- [ ] Fase 5: onboarding (mensaje de planes + correo a Yuber + key por AnyDesk)
- [ ] Fase 6: endurecimiento (tope de gasto, auditoría, anti-inyección, fallback)
- [ ] Decidir redacción del mensaje de suscripción (ojo: $20 Pro ≠ API key; ver doc)

## Segunda tanda traída de FAControl (2026-08-16 — HECHO, falta prueba manual)

El punto de venta vivió un tiempo integrado a FAControl y allá se le siguieron
haciendo cosas. La v1.1.0 trajo la primera tanda (31-jul); esto es lo que se
mejoró después.

### Comisión del vendedor
- [x] `ConfiguracionNegocio`: `ComisionActiva`, `ComisionPorcentaje`,
      `ComisionEnFactura` + `ComisionSobre()`. Es del NEGOCIO, no de la
      terminal: mismo criterio que el ITBIS
- [x] Configuración → Cálculos e impuestos: casilla, porcentaje y la casilla
      aparte para mostrarla en la factura
- [x] Vender: junto al subtotal, en verde
- [x] Cuadre: tarjeta del día **y columna por cajero** — el total del día no
      sirve para saber a quién se le paga cuánto (en FAControl la columna quedó
      declarada pero nunca se llenó)
- [x] Ticket: solo si el dueño lo pidió, debajo del total, como desglose
- [x] **Exportación a Excel**, hoja de cuadres. Estaba en el pedido original
      ("en el cuadre del día, en la exportación de excel y en Vender") y era la
      parte que FAControl nunca hizo. La cuenta va en SQL, así que hay una
      prueba de que MySQL redondea igual que C#: si no, el Excel y la pantalla
      mostrarían números distintos para el mismo día
- [x] Migración `005_comision_vendedor.sql` + rollback, y `001` para bases nuevas
- [x] 13 pruebas, incluida la que fija que se calcula sobre el SUBTOTAL
- [ ] Prueba manual de Yuber

### Respaldo y restauración (arreglos que salieron de la instalación real)
- [x] **Los acentos ya no se pierden al restaurar.** Era el peor: "José Ángel"
      entraba como "Jos", sin error ninguno
- [x] `--default-character-set=utf8mb4` en las dos puntas
- [x] Techo de 15 minutos: un MySQL que no responde ya no congela la ventana
- [x] El .sql se arma en un `.parcial` y se renombra al final: no queda un
      respaldo truncado con cara de bueno
- [x] stderr se lee en paralelo (antes, con más de 4 KB de error, se colgaba)
- [x] El error REAL de MySQL llega a pantalla, no el "se está cerrando la
      canalización" que lo tapaba
- [x] Se rechaza de entrada lo que no parece SQL, antes de tocar la base
- [x] **Se conservó `--triggers`**, que FAControl había sacado: POS-500
      sincroniza `usuario_permiso` con triggers y sin ellos la base restaurada
      queda coja
- [x] 9 pruebas contra MySQL real, incluida la que reproduce el bug de acentos
- [ ] Prueba manual de Yuber: respaldar, restaurar en otra PC y revisar un
      nombre con tilde

### La base se pone al día sola al actualizar
- [x] `VerificadorBaseDatos.ActualizarEsquemaAsync()`. Sin esto, actualizar
      sobre una instalación de 1.1.0 hacía que la app **no abriera**: el primer
      SELECT pedía `comision_activa` y esa columna no existía
- [x] Corre en cada arranque, es idempotente y no pisa nada configurado
- [x] Si no puede (permisos de MySQL), lo dice y manda a correr el script
- [x] 5 pruebas, incluida la de la base "envejecida"
- [ ] Prueba manual de Yuber: abrir 1.2.0 sobre una base de 1.1.0

### Instalador 1.2.0
- [x] MySQL pasa al **bundle completo** (593 MB, sin internet). El web se salteó
      la pantalla de la contraseña de root en la instalación del 01-08
- [x] `POS500_Setup_1.2.0.exe` — 885 MB
- [ ] Prueba manual de Yuber: instalar en una PC limpia

### Lo que NO se trajo, y por qué
- **`EjecutarAutomaticoSiTocaAsync` del respaldo**: FAControl respalda solo cada
  N días. POS-500 no tiene respaldo automático y agregarlo no estaba pedido.
- **`MigradorEsquema` y el actualizador de FAControl 2.0.0**: descartados por
  Yuber. Lo que se hizo acá es mucho más chico —agrega las columnas que falten,
  sin tabla de versiones— y alcanza para esta entrega. El día que las
  migraciones se acumulen, conviene el sistema completo.
- **Todo lo que en el diff parecía distinto y no lo era**: `DbNamesPos`, el
  prefijo `pos_` de las tablas y los encabezados "Portado de POS-500" son ruido
  de la integración a la suite, no mejoras.

## Fase 1 — Cimientos (COMPLETA salvo prueba manual)
- [x] Estructura de solución (POS500.sln + 8 proyectos src + 2 tests, clonada de PrestControl)
- [x] Esquema `pos500_db` (`001_create_schema.sql`) adaptado de BDPOS-400.sql: DECIMAL(15,2), BCrypt, UTC, soft deletes, auditoría, `configuracion_negocio` (incluye `mostrar_cliente_en_venta` y `factura_siguiente` para numeración atómica) — probado en MySQL local, triggers verificados
- [x] Seed de roles/permisos (`002_seed_data.sql`) — Admin 15 / Supervisor 13 / Cajero 4 / Vendedor 3; sin usuarios seed (wizard de cuenta inicial con BCrypt)
- [x] Login con BCrypt (wizard inicial crea al Admin) + `SesionActual` con rol y permisos + rate-limiting
- [x] `MainWindow` + sidebar de 11 módulos filtrado por permisos (Visibility por PuedeVer*; Navegar revalida)
- [x] Estilos WPF de PrestControl (Colores/Tipografia/Controles + 4 converters; pills de préstamos retirados — los de POS llegan en Fase 2)
- [x] AuditoriaService funcionando (login/logout auditados)
- [x] VerificadorBaseDatos desde el día 1 (ejecuta 001+002 embebidos, triggers como bloques separados)
- [ ] Prueba manual de Yuber: wizard → login → sidebar según rol

## Fase 2 — Datos maestros (COMPLETA salvo prueba manual)
- [x] Clientes: lista con búsqueda + form nuevo/editar + eliminar (soft) — botones de edición solo con permiso clientes_editar
- [x] Productos: lista con búsqueda y filtros (stock bajo/con caducidad/sin stock) + form + eliminar (soft); cambios de precio/stock auditados con antes→después
- [x] Almacén: 4 tarjetas de totales (SQL) + tabla solo lectura con valor en stock
- [x] Caducidad: semáforo mensual del POS-400 mapeado a 4 colores (CalculadoraCaducidad, 100% ramas testeadas) + contadores de críticos/próximos
- [ ] Prueba manual de Yuber (crear cliente/producto, ver semáforo)
- [ ] Ficha de cliente con historial de compras — llega con Facturación (Fase 3/4)

## Fase 3 — Ventas y facturación (COMPLETA salvo prueba manual)
- [x] VentaService: totales puros (ITBIS sobre subtotal, redondeo centavo/peso/arriba), emisión atómica (número FOR UPDATE + factura + detalles + stock validado + auditoría en 1 transacción)
- [x] Pantalla Vender: escaneo por código (agrega directo), búsqueda por nombre, carrito con +/−, cliente OPCIONAL (combo "Consumidor final") y ocultable vía configuracion_negocio, métodos de pago, efectivo/cambio en vivo
- [x] Ticket 80mm: TicketVisualFactory (datos del negocio desde BD, encabezado/pie de AjustesLocales) + TicketWindow con vista previa e impresión reintentable (la venta nunca depende de la impresora)
- [x] docs/ITBIS.md con la matemática completa
- [ ] Prueba manual de Yuber: vender con y sin cliente, escanear código, ticket

## Ajustes pedidos por Yuber (2026-07-12) — HECHOS
- [x] Al cobrar, el ticket se IMPRIME SOLO (sin diálogo). Vista previa opcional en Configuración (OFF por defecto); si la impresora falla, se abre la vista previa para reintentar
- [x] Espacio entre el nombre del producto y el "stock: N" en el buscador de Vender
- [x] Nombre del negocio y RNC (opcional) editables en Configuración → se reflejan en el ticket
- [x] ITBIS activable/desactivable: al apagarlo desaparece de Vender y del ticket, y las facturas se emiten con itbis=0 e itbis_tasa=0
- [x] Pantalla Configuración (solo Admin) creada con 4 secciones: Datos del negocio · Cálculos e impuestos · Ventas y facturación · Impresión y ticket

## Fase 4 — Operaciones (COMPLETA salvo prueba manual)
- [x] Buscar Comprobante: filtros por número/cliente y rango de fechas (por DÍA DE NEGOCIO, UTC-4); un Cajero solo ve SUS facturas (el service fuerza el alcance, no la UI), con `comprobantes_todos` se ven todas
- [x] Reimpresión: mismo ticket que el original (FacturaService.AVentaResultado → TicketVisualFactory); al reimprimir siempre se muestra vista previa
- [x] Anulación (permiso `facturas_anular`): estado='anulada' + motivo obligatorio, DEVUELVE el stock, auditada con acción 'anular'; imposible anular dos veces (el UPDATE exige estado='emitida'); la factura NUNCA se borra
- [x] Cuadre de Caja: totales por método de pago (SQL), tiempo activo desde `sesion`, anuladas informadas aparte sin sumar; cierre inmutable (UNIQUE usuario+fecha); un Cajero solo ve/cierra su turno
- [x] IDialogService.PedirTexto + PedirTextoWindow (motivo de anulación)
- [ ] Prueba manual de Yuber: vender → buscar comprobante → reimprimir → anular → ver cuadre

## Fase 5 — Analítica (COMPLETA salvo prueba manual)
- [x] Panel: KPIs (ventas de hoy, ventas del mes con variación vs. mes anterior, ticket promedio, alertas de inventario), gráfico de barras de ventas diarias, top cajeros y top productos del mes
- [x] Reportes por fecha: atajos (Hoy/Ayer/Esta semana/Este mes/Mes pasado/Personalizado), KPIs del período (total, facturas, ticket promedio, ITBIS cobrado), desglose por método de pago, tendencia diaria, top productos y ventas por cajero
- [x] AnaliticaRepository: TODO por día de negocio (UTC-4) y excluyendo anuladas (que se informan aparte); totales calculados en SQL
- [x] Umbrales de "por caducar" y "stock bajo" leídos de AjustesLocales (no hardcodeados)
- [ ] Prueba manual de Yuber: ver panel con ventas del día y generar un reporte del mes
- [ ] Exportar reporte a Excel → llega en Fase 6 con ExportacionService

## Fase 6 — Administración y Configuración (COMPLETA salvo prueba manual)
- [x] Admin de Usuarios (solo Admin): crear empleados, restablecer contraseñas sin saber la anterior, activar/desactivar, cambiar rol
- [x] Permisos por usuario editables desde la misma pantalla: el rol siembra los permisos por defecto (triggers del POS-400) y el Admin marca/desmarca para limitar quién edita o elimina productos y clientes
- [x] Protecciones: el Admin no puede desactivarse ni quitarse sus permisos de administración
- [x] Configuración: Apariencia (tamaño de texto — escala TODA la UI incluidos los encabezados de tabla), Respaldo/Restauración (mysqldump, para migrar de equipo), Exportación a Excel manual y automática (idéntica a PrestControl), Cierre automático de caja a una hora
- [x] Tabla `configuracion_negocio` + singleton (ya estaba desde Fase 3)
- [ ] BLOCKERS #1 resuelto: solo el Admin cambia contraseñas (regla de Yuber 2026-07-12) — ya no hace falta "cambiar mi contraseña" para no-Admin
- [ ] Prueba manual de Yuber: crear un cajero, limitarle permisos, entrar con él

## Extras pedidos por Yuber (2026-07-12) — HECHOS
- [x] ComboBox y DatePicker modernos (texto centrado, bordes redondeados)
- [x] Cuadre GENERAL por defecto (desglose de todos los cajeros) + cerrar todos los turnos de una vez
- [x] Cierre de caja: vista previa SIEMPRE antes de imprimir + elegir tamaño (ticket 80mm u hoja carta)
- [x] Cierre automático a la hora que elija el Admin (activable en Configuración)

## Fase 7 — Empaquetado (COMPLETA)
- [x] Ícono de la app: una TIENDA (toldo a rayas, escaparate y puerta con arco), 7 tamaños 16–256px; en el exe, las ventanas y el instalador
- [x] Instalador Inno Setup 6 self-contained (60MB, no requiere instalar .NET): verifica que MySQL exista y avisa con el enlace si falta; App.config protegido en actualizaciones
- [x] La BD se crea SOLA en el primer arranque (esquema + roles + permisos) — no hay que ejecutar scripts a mano
- [x] scripts/db: 001 esquema, 002 seed, 003 usuario dedicado, 004 reparar acentos (todos con SET NAMES utf8mb4)
- [x] docs/INSTALL.md (técnico) y docs/MANUAL.md (usuario final, lenguaje sencillo)
- [ ] Prueba de Yuber: instalar en una PC limpia siguiendo INSTALL.md

## Reglas nuevas de Yuber (2026-07-11) — ya integradas en CLAUDE.md
- Cliente opcional en Vender + desactivable en Configuración (sección K, `configuracion_negocio`); `factura.cliente_id` NULLable
- Configuración = solo Admin (sin cards parciales para otros roles)

## v1.3.0 — Rescate del desarrollador (2026-10-01)
- [x] Rol `Programador` con todos los permisos + cuenta `Yu` sembrada al arrancar (006)
- [x] Blindaje: un Admin no la ve, no la edita, no la desactiva, no le cambia la contraseña ni puede asignar el rol
- [x] El wizard de cuenta inicial sigue apareciendo (no se cuenta a los Programadores)
- [x] Código de rescate en el login (Ctrl+Alt+R) para volver a cero, con guarda: se niega si hay facturas o cuadres
- [x] `scripts/db/006` fuera del instalador y la cuenta fuera del seed 002 (ese archivo sí viaja al cliente)
- [x] Fix: el botón de salir se veía como un cuadrado vacío (U+23FB no existe en Segoe UI ni en MDL2)
- [x] Impresión: elegir impresora, ver su estado, prueba, abrir la cola y aviso cuando el ticket queda atascado (sección G de la spec, que estaba sin pantalla)
- [x] El ticket respeta el tamaño de papel configurado (80 mm / Carta)
- [x] Pruebas de integración corridas con MySQL encendido: 148 en verde (78 de servicios + 70 de datos), incluida la entrada real de `Yu` y el blindaje contra un Admin
- [x] Actualizador 1.3.0 compilado (60 MB) y entregado en `Claude Save\docs\Done\POS500\Finish`
- [ ] Compilar el instalador COMPLETO 1.3.0 (845 MB con MySQL) cuando haga falta para una PC nueva
- [ ] Al instalar en cada cliente: entrar como `Yu`, cambiarle la contraseña y anotarla en el MD privado

## v1.3.1 — El actualizador se frena si la app está abierta (2026-10-03)
- [x] Guardia por PROCESO (WMI) antes de copiar nada, en el actualizador y en el instalador
- [x] Probado: con la app cerrada deja pasar sin mostrar nada; detecta un proceso vivo y no inventa uno que no existe
- [x] Entregado `POS500_Update_v1.3.1_2026-10-03.exe`; el 1.3.0 defectuoso se movió a `Done\POS500\Old`
- [ ] Rehacer el instalador completo 1.3.1 (845 MB) cuando haga falta para una PC nueva
