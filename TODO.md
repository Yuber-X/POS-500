# TODO — POS-500

> Estado vivo del proyecto. Actualizar al cierre de cada bloque de trabajo.

## Fase 1 — Cimientos (EN CURSO)
- [ ] Estructura de solución (POS500.sln + 8 proyectos, clonada de PrestControl)
- [x] Esquema `pos500_db` (`001_create_schema.sql`) adaptado de BDPOS-400.sql: DECIMAL(15,2), BCrypt, UTC, soft deletes, auditoría, `configuracion_negocio` (incluye `mostrar_cliente_en_venta` y `factura_siguiente` para numeración atómica) — probado en MySQL local, triggers verificados
- [x] Seed de roles/permisos (`002_seed_data.sql`) — Admin 15 / Supervisor 13 / Cajero 4 / Vendedor 3; sin usuarios seed (wizard de cuenta inicial con BCrypt)
- [ ] Login con BCrypt + `SesionActual` con rol y permisos
- [ ] `MainWindow` + sidebar filtrado por permisos (Configuración SOLO Admin)
- [ ] Estilos WPF copiados de PrestControl (Controles.xaml, converters, pills)
- [ ] AuditoriaService funcionando
- [ ] VerificadorBaseDatos (patrón v1.0.1 de PrestControl) desde el día 1

## Fase 2 — Datos maestros
- [ ] Clientes (CRUD), Productos (CRUD + caducidad), Almacén, Caducidad (semáforo)

## Fase 3 — Ventas y facturación
- [ ] Vender: búsqueda, carrito, ITBIS sobre subtotal, stock, **cliente OPCIONAL** (y ocultable por Configuración → solo código de compra)
- [ ] Ticket 80mm + emisión atómica de número de factura + docs/ITBIS.md

## Fase 4 — Operaciones
- [ ] Buscar Comprobante (+reimpresión), Cuadre de Caja, Anulación con permiso

## Fase 5 — Analítica
- [ ] Dashboard KPIs, Reportes por fecha, gráfico LiveCharts

## Fase 6 — Administración y Configuración
- [ ] Admin de Usuarios (CRUD + rol + overrides)
- [ ] Configuración completa (11 secciones §8) — **módulo EXCLUSIVO de Admin**
- [ ] Definir dónde queda "cambiar mi contraseña" para roles no-Admin (BLOCKERS #1)
- [ ] Tabla `configuracion_negocio` + singleton

## Fase 7 — Empaquetado
- [ ] Instalador Inno Setup, INSTALL.md, MANUAL.md

## Reglas nuevas de Yuber (2026-07-11) — ya integradas en CLAUDE.md
- Cliente opcional en Vender + desactivable en Configuración (sección K, `configuracion_negocio`); `factura.cliente_id` NULLable
- Configuración = solo Admin (sin cards parciales para otros roles)
