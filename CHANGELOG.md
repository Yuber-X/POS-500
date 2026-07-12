# Changelog — POS-500

Formato: [Keep a Changelog](https://keepachangelog.com/es/1.0.0/). Fechas en hora de República Dominicana.

## [Unreleased]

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
