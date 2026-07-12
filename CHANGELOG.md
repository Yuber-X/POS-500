# Changelog — POS-500

Formato: [Keep a Changelog](https://keepachangelog.com/es/1.0.0/). Fechas en hora de República Dominicana.

## [Unreleased]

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
