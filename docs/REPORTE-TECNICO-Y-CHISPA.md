# Reporte al Técnico + Chispa (update 2026-12-18)

Resumen de lo que se agregó en este update, para el técnico y para replicarlo
en FAControl.

## 1. Reportar al Técnico (Configuración)

- Sección nueva en **Configuración → "Reportar al Técnico 🛠️"** (Configuración
  es exclusiva de Admin).
- Un **textarea** + dos **desplegables en cascada**: pantalla → sección
  (catálogo curado en `POS500.Common/CatalogoPantallas.cs`).
- Al pulsar **"📨 Reportar al Técnico"**:
  1. Se guarda el reporte en la tabla `reporte_bug` (historial, inmutable).
  2. Se generan **dos .md** en `…\LocalAppData\POS-500\reportes\`:
     - `reporte-actual_*.md` — lo que escribió el cliente, **resaltado como lo
       principal**.
     - `historial-completo_*.md` — historial completo + **metadatos del
       software** (versión, SO, equipo, estado de Chispa, mapa de pantallas).
  3. Se envía **por correo automáticamente** al técnico
     (`AjustesLocales.CorreoDesarrollador`, por defecto
     `yubersantanalizardo@gmail.com`) con los dos .md adjuntos.
  4. **Fallback** si no hay correo configurado: los .md quedan guardados y se
     abre **WhatsApp** al técnico (`Soporte.UrlWhatsApp`) + la carpeta.

Piezas: `ReporteBugService`, `ReporteBugRepository`, `MetadatosSoftwareService`,
`EmailService.EnviarAsync(..., adjuntos)`, `CatalogoPantallas`, modelo
`ReporteBug` / `OrigenReporte`.

## 2. Apartado oculto del Programador (feature 4)

- Página **`Pagina.Programador`**, visible **solo** para el rol `Programador`
  (cuenta de rescate "Yu"); se valida por rol, no por permiso (ver
  `MainViewModel.Navegar`).
- Muestra el **historial de bugs de todo el software** (DataGrid) y un botón
  **"📤 Enviar Historial de Bugs"** (mismo motor, `OrigenReporte.Programador`).
- `ProgramadorViewModel` + `ProgramadorView`.
- La cuenta "Yu" se mantiene (sembrada por `VerificadorBaseDatos` / seed 002/006);
  sin backdoor de contraseña hardcodeada.

## 3. Chispa (personaje y asistente)

- **El mismo botón flotante abre y cierra** (toggle): `AlternarCommand`.
- **Boca neutra 😐 en reposo** (antes media sonrisa): `EstadoPersonaje.Quieto`.
- **Reacciones con la inteligencia activa** (`PersonajeClaudeControl`, dibujado
  por código): `Pensando`, `Hablando`, `Feliz`, `Asombrado`, `Riendo`,
  `Preocupado`, y **`Triste`**.
- **Triste solo cuando se agotan los tokens** (`AsistenteClaudeService.TokensAgotados`)
  y **persiste** hasta reponerlos (día nuevo o el técnico sube el tope).
- **Animación de evolución**: la **primera vez** que se abre Chispa ya con la
  inteligencia (flag `AjustesLocales.EvolucionInteligenciaMostrada`, se reinicia
  al activar/desactivar). Secuencia pensando → asombrado → feliz + mensaje.

## 4. Guion offline de Chispa

Temas nuevos/actualizados en `guion-es-do.json`: `reportar-tecnico`,
`abrir-cerrar-chispa`, `chispa-reacciones`, y `aumentar-inteligencia`
(actualizado con prueba de 8 días / "Mantener" / platform.claude.com).

## 5. Base de datos

- Tabla `reporte_bug` en `001_create_schema.sql` (instalaciones nuevas) y creada
  idempotente en `VerificadorBaseDatos.ActualizarEsquemaAsync` (existentes).
- Script de referencia: `scripts/db/008_reporte_bug.sql` (+ `008_rollback.sql`).
- Versión del producto: **1.4.0**.
