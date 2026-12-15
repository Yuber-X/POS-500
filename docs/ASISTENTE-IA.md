# ASISTENTE-IA.md — "Aumentar inteligencia" (propuesta de diseño)

> **Estado:** Fases 1-3 IMPLEMENTADAS (rama `feature/backlog-precio-costo-y-asistente-ia`, sin push).
> Compila en Release 0/0 y 87 pruebas en verde. Falta la parte de Yuber: colocar
> una API key real por AnyDesk, probarla, la prueba visual en la máquina y
> aprobar el push. Fases 4-6 quedan para después (ver §9).
> **Fecha:** 2026-12-15
> **Autor:** Yuber Santana + Claude (Opus 4.8)
> Complementa `CLAUDE.md`, `docs/DESIGN.md` y el esquema de `scripts/db/`.

---

## 1. Objetivo

Agregar a POS-500 un botón **"Aumentar inteligencia"** que convierte el asistente
en uno potenciado por Claude (la Anthropic API). Debe:

- Guiar a usuarias poco técnicas paso a paso.
- Hacer operaciones "a un click" (pre-llenar y navegar; la persona confirma).
- Documentar errores/dudas y responder preguntas típicas del cliente.
- **Respetar roles y permisos de forma estricta**: jamás revelar datos que el
  usuario logueado no tiene permiso de ver (p. ej. un cajero preguntando por las
  ventas de otro).

Es una **mejora/promoción nueva**, adicional al backlog contratado de
`About the POS-500.txt` (precio de venta, cuadre tipo POS-400, reinstalador).

---

## 2. Decisiones ya tomadas (2026-12-15)

| Decisión | Valor |
|---|---|
| Qué es "Claude Duet" | Es **Claude Code** (no existe producto "Duet"). Es herramienta **de desarrollador de Yuber**, no del cliente final. **No se instala en la PC del cliente.** |
| Modelo de integración | **API en la app** (Anthropic Messages API con *tool-use*). No Claude Code CLI, no agente con shell. |
| Primer paso | Este documento de diseño, antes de código. |
| Modelo de clave/negocio | **(A)** Yuber coloca la API key él mismo por **AnyDesk**. |
| Modelo de Claude por defecto | **Sonnet 5.5**. Selector de modelo con mini-descripción; habilitado al colocar y activar la key. Va en **Configuración** (Admin). |

### Flujo de "Aumentar inteligencia" (definido por Yuber, 2026-12-15)

Cuando el cliente pulsa **"Aumentar inteligencia"**:
1. El bot muestra un mensaje explicando los **planes de suscripción de Claude** y
   el recomendado para POS-500.
2. Se le lleva a la página de planes de Claude.
3. **Se dispara un correo pre-diseñado a Yuber**: *"El cliente posiblemente está
   pensando comprar suscripción; tómate el tiempo de escribirle para agregarle la
   API key."* Así Yuber sabe que debe entrar por AnyDesk a colocar la clave.
4. Yuber coloca la key en **Configuración** por AnyDesk. Al activarse, se habilita
   el chat con Claude y el **selector de modelo** (default Sonnet 5.5; cada opción
   con su mini-nota: *Opus 5.5 — "Para trabajos pesados"*, etc., en letra pequeña
   pero legible).

> ⚠ **OJO técnico a resolver (Yuber decide la redacción):** el plan **$20/mes es
> Claude Pro de claude.ai (el chat)**, y **no entrega API key**. La integración
> en la app usa una **API key de console.anthropic.com**, que se paga por consumo
> (créditos), no por ese plan de $20. Es decir: el mensaje al cliente puede
> recomendar "el plan de $20" como gancho, pero la clave que vos colocás sale de
> la consola de API, con su propio costo. Lo dejé como **texto editable** (no
> cableado) para que ajustes la redacción sin recompilar. Conviene decidir si el
> cliente paga su consumo de API o si lo cubrís vos dentro de una tarifa.

### Correo a Yuber

El disparo del correo reusa el patrón de `EmailService` que ya existe en POS-500.
Destinatario: Yuber. Asunto/cuerpo pre-diseñados. Se envía al pulsar el botón
(una sola vez por activación pendiente, para no spamear).

---

## 3. El choque con "100% local, sin internet" — y cómo se resuelve

El `CLAUDE.md §1` promete operación **100% local**. Claude real necesita internet.
No es contradicción si se respeta esta regla:

> **"Aumentar inteligencia" es una capa OPCIONAL y ONLINE. El POS base sigue
> funcionando idéntico sin ella.** Si no hay internet o no está activada, el POS
> vende, imprime, cuadra y respalda como siempre. La inteligencia es un extra,
> nunca una dependencia.

El asistente de reglas local (estilo FAControl) puede existir como base gratuita;
"Aumentar inteligencia" es el salto de pago encima.

---

## 4. Arquitectura

### 4.1. Regla de oro de seguridad

> **El modelo nunca toca la base de datos ni ejecuta SQL ni comandos.**
> El asistente solo puede llamar a un set pequeño y blindado de **herramientas**
> que son envoltorios de los Services que YA existen. Cada Service ya valida
> `SesionActual.TienePermiso(...)`. Por lo tanto el asistente es **un caller más
> de la misma lógica guardada**: hereda el RBAC, no lo reinventa ni lo puede
> saltar.

Ejemplo real: si una cajera (sin permiso `cuadre_todos`) pide "muéstrame cuánto
vendió Pedro hoy", la herramienta llama a `CuadreService`, que ya hace
`if (!SesionActual.TienePermiso("cuadre_todos")) ...` y **niega en la capa de
servicio**. El modelo nunca ve el dato. La seguridad no depende del prompt.

### 4.2. Capas (respeta la regla de dependencias del proyecto)

```
POS500.Views        → AsistentePanel.xaml (panel lateral, igual que FAControl)
POS500.ViewModels   → AsistenteViewModel  (orquesta la conversación)
POS500.Services/IA  → AsistenteClaudeService   (cliente HTTP a la API)
                      RegistroHerramientas      (catálogo de tools)
                      CuentaTokensService       (tope de gasto, telemetría)
                      ClaveApiProtegida (DPAPI) (guarda la API key cifrada)
POS500.Services     → los Services existentes (Venta, Factura, Cuadre, Producto,
                      Cliente, Analitica…) — las tools los invocan, sin tocar Data
```

- El cliente HTTP vive en Services (es I/O de negocio), no en Views ni ViewModels.
- `System.Net.Http` + `System.Text.Json` (ya en el shared framework net8). **Sin
  SDK extra** salvo que justifiquemos uno.

### 4.3. Flujo de una petición (tool-use)

```
1. Usuaria escribe "¿cuántas Coca-Cola me quedan?"
2. AsistenteViewModel → AsistenteClaudeService.EnviarAsync(mensaje, contexto)
3. La API responde: tool_use → herramienta "consultar_stock_producto"("Coca-Cola")
4. RegistroHerramientas ejecuta ProductoService (que valida permiso "productos")
   → devuelve SOLO lo permitido para el rol del SesionActual
5. Se manda el resultado de la tool de vuelta a la API
6. La API redacta la respuesta en español dominicano, simple
7. El panel la muestra; toda acción mutable pide confirmación humana
```

### 4.4. Herramientas (whitelist inicial — se amplía por fases)

| Herramienta | Service detrás | Permiso que ya valida |
|---|---|---|
| `consultar_stock_producto` | ProductoService | `productos` |
| `buscar_producto` | ProductoService | `productos` |
| `preparar_venta` (pre-llena carrito, NO factura) | VentaService | `vender` |
| `consultar_mi_cuadre` | CuadreService | `cuadre` |
| `consultar_cuadre_de_todos` | CuadreService | `cuadre_todos` |
| `buscar_comprobante` | FacturaService | `comprobantes` / `comprobantes_todos` |
| `resumen_del_dia` (KPIs) | AnaliticaService | `panel` |
| `explicar_paso` (guía, sin datos) | — (contenido local) | ninguno |
| `reportar_problema` | IncidenteService | ninguno |

**Nunca** habrá herramienta que anule facturas, borre, cambie precios o toque
usuarios por iniciativa del modelo. Esas quedan como "guía + pre-llena, la persona
confirma en el flujo seguro de siempre".

---

## 5. Seguridad y roles (capas, en orden de importancia)

1. **RBAC en la capa de servicio (frontera real).** Las tools llaman Services que
   ya hacen `TienePermiso(...)`. Inviolable desde el prompt.
2. **Datos filtrados en origen.** Las queries ya vienen scoped por rol; el modelo
   recibe solo lo permitido. No se le manda la BD completa.
3. **El prompt del sistema NO es frontera de seguridad.** Refuerza el tono y las
   reglas, pero asumimos que puede intentarse inyección. Por eso 1 y 2 son las que
   protegen. El system prompt incluirá: "Nunca inventes datos. Si una herramienta
   niega por permisos, dilo con naturalidad y no insistas."
4. **Clave API cifrada con DPAPI** (`ProtectedData`, scope CurrentUser) en el disco
   de cada PC. Nunca en git, nunca en `ajustes.json` en claro, nunca en logs.
5. **Auditoría.** Toda acción del asistente que toque datos queda en `auditoria`
   vía `AuditoriaService`, con `usuario_id` y descripción ("Asistente consultó …").
6. **Tope de gasto.** `CuentaTokensService` con límite configurable (tokens/día o
   RD$/mes); al pasarse, el asistente se apaga con aviso, el POS sigue normal.
7. **PII fuera.** No se mandan a la API cédulas completas, ni la lista de clientes,
   ni nada que no sea necesario para responder la pregunta concreta.
8. **Confirmación humana** para cualquier operación que cambie estado.

---

## 6. UX del botón "Aumentar inteligencia"

Estados del botón (en el panel del asistente o en Configuración):

- **No activado:** botón "✨ Aumentar inteligencia". Al pulsar → onboarding (§7).
- **Activando:** wizard de 2-3 pasos (cuenta/clave + prueba de conexión).
- **Activo:** el panel del asistente pasa de modo reglas a modo Claude; indicador
  "Inteligencia activa" + contador de uso.
- **Sin internet / sin saldo:** cae a modo reglas local con aviso suave.

Solo el rol **Admin** puede activar/desactivar y ver el gasto (igual que
Configuración, que ya es exclusiva de Admin).

---

## 7. Onboarding — y una corrección importante

Tu idea original era "instalar Claude Code CLI y que arranque solo". Con el modelo
**API en la app** que elegiste, **eso ya no hace falta y no se debe hacer**: el CLI
es tu herramienta de desarrollo, no algo que corra en la PC del cliente. El cliente
no instala Node, ni CLI, ni un agente con acceso a shell. Solo necesita **una clave
de API**. Quedan dos modelos de negocio para esa clave (decisión abierta, §10):

- **(A) Clave propia del cliente:** "Aumentar inteligencia" abre
  `console.anthropic.com`, el cliente crea cuenta, genera una API key y la pega una
  vez. Él paga su consumo. Simple para ti, pero friccionado para la "cavernícola".
- **(B) Suscripción gestionada por ti (recomendado para el modelo "promoción"):**
  el cliente activa una suscripción contigo; tú provees la clave (tu cuenta, con
  límites por cliente). Encaja con tu frase "para cuando esté activa la suscripción".
  Más trabajo de tu lado (gestión de claves/costos), pero es el producto vendible.

---

## 8. El "contexto del proyecto" (CLAUDE.md internos / aprender el repo)

Pediste que el asistente "vaya al GitHub de POS-500, aprenda el código, funciones y
DB". Matiz técnico: un asistente API **no navega GitHub en tiempo de ejecución**.
En su lugar, en tiempo de build empaquetamos un **paquete de contexto curado** y
versionado en el repo (`src/POS500.Services/IA/contexto/`):

- Resumen del esquema (tablas, relaciones) — derivado de `scripts/db/`.
- Reglas de negocio clave (ITBIS sobre subtotal, factura atómica, no borrar, etc.).
- El catálogo de herramientas y qué permiso exige cada una.
- Guion de pasos frecuentes (como el bot de FAControl).

Ventajas sobre "leer el repo en vivo": es **más barato** (menos tokens), **estable**
(no se rompe si cambia un archivo), **seguro** (el cliente no necesita acceso a tu
GitHub) y **curado** (el modelo recibe lo correcto, no 50k líneas). Se regenera cuando
cambie el esquema.

---

## 9. Plan por fases (sujeto a tu OK)

| Fase | Entrega |
|---|---|
| **1 — Cimientos IA** ✅ | `Services/IA`: `ModeloClaude`/`CatalogoModelos`, `AjustesLocales` con key cifrada DPAPI, `PromptSistema`, `AsistenteClaudeService` (HTTP + `ProbarConexionAsync`). |
| **2 — Herramientas de solo lectura** ✅ | `RegistroHerramientas`: `buscar_producto`, `resumen_del_dia`, `productos_vendidos_hoy` — envuelven Services con su RBAC; negación → `ACCESO_DENEGADO`. (Faltan por sumar: `buscar_comprobante` y más.) |
| **3 — Panel + botón** ✅ | `PersonajeClaudeControl` ("Chispa"), overlay flotante en `MainWindow`, `AsistenteViewModel`, sección "Inteligencia (Claude)" en Configuración (key + modelo + tope + correo técnico), aviso-correo a Yuber. |
| **4 — Guía y pre-llenado** ⏳ | `preparar_venta`, `explicar_paso`, confirmación humana para mutaciones. (Pendiente.) |
| **5 — Onboarding + facturación** ⏳ | Wizard de activación según el modelo (A) o (B) de §7. (Hoy: modelo A — key por AnyDesk.) |
| **6 — Endurecimiento** ⏳ | Tope de gasto ✅ (tokens/día), auditoría completa, pruebas de inyección de prompt, fallback a modo reglas. |

---

## 10. Decisiones abiertas (necesito tu voz)

1. **Modelo de clave/negocio (A vs B de §7).** Es la decisión que más condiciona
   Fase 5 y el costo. Mi recomendación: **B** (suscripción gestionada) si esto es un
   producto que vendes; **A** si es un extra técnico para un cliente puntual.
2. **Modelo de Claude a usar** (Haiku 5.5 para costo bajo vs Sonnet 5.5 para calidad).
   Recomiendo empezar con **Haiku 5.5** por costo, subir a Sonnet si hace falta.
3. **¿Primero esta IA o primero el backlog contratado?** El `About.txt` tiene 3
   pendientes reales. Mi sugerencia: cerrar el backlog contratado primero (es lo
   facturado) y luego la IA como "v2.0 inteligente".
4. **Nombre del asistente** y si reaprovechamos el personaje pixel-art de FAControl.

---

## 11. Lo que este diseño NO hace (límites explícitos)

- ❌ No instala Claude Code CLI ni Node en la PC del cliente.
- ❌ No da al modelo acceso a shell, filesystem ni SQL.
- ❌ No ejecuta operaciones destructivas por iniciativa propia.
- ❌ No manda la BD ni PII completa a la API.
- ❌ No rompe la operación offline del POS base.
