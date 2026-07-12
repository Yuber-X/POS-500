# TODO — POS-500

> Estado vivo del proyecto. Actualizar al cierre de cada bloque de trabajo.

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
