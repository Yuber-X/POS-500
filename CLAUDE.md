# CLAUDE.md — POS-500

> Guía de proyecto para Claude Code. Este archivo define el alcance, arquitectura y reglas específicas de **POS-500**, la versión moderna del POS-400 construida con la arquitectura probada de PrestControl. Se complementa con el `CLAUDE.md` global de freelance y con el `DESIGN.md` del proyecto.

---

## 1. Identidad del proyecto

- **Nombre provisional:** POS-500 (renombrar si el cliente elige otro)
- **Tipo:** Aplicación de escritorio para Windows
- **Propósito:** Punto de venta modernizado para negocios minoristas en República Dominicana (farmacias, colmados, tiendas)
- **Usuarios finales:** Múltiples empleados con roles (Admin, Supervisor, Cajero, Vendedor)
- **Modelo de operación:** 100% local, sin dependencia de internet
- **Idioma:** Español dominicano en toda la UI

**Este proyecto es el sucesor natural del POS-400**, pero reconstruido desde cero con:
- Interfaz moderna en WPF/MVVM en lugar de Windows Forms
- Arquitectura probada de PrestControl (misma estructura de solución)
- Seguridad reforzada (BCrypt, parámetros SQL, auditoría completa)
- Módulo de Configuración enriquecido según pedido del cliente

**Diferencia clave con PrestControl:** este sistema **sí es multiusuario**. Incluye toda la lógica de `rol`, `permiso`, `rol_permiso`, `usuario_permiso` del POS-400 original, adaptada al patrón MVVM. La restricción de acceso por rol es obligatoria en cada módulo.

---

## 2. Stack técnico

Idéntico a PrestControl (reutilización total del stack para minimizar riesgo):

| Capa | Tecnología |
|---|---|
| Runtime | .NET 8 (LTS) |
| UI | WPF (Windows Presentation Foundation) con XAML |
| Patrón | MVVM estricto |
| MVVM helpers | `CommunityToolkit.Mvvm` |
| Base de datos | MySQL 8.0+ instalado localmente |
| Acceso a datos | `MySqlConnector` |
| Hashing de contraseñas | `BCrypt.Net-Next` (cost 12) |
| Logging | `Serilog` con sink a archivo rotativo |
| Impresión | `System.Printing` para tickets 80mm |
| Gráficos del dashboard | `LiveChartsCore.SkiaSharpView.WPF` |
| Excel export | `ClosedXML` (o equivalente que ya use PrestControl) |
| Testing | `xUnit` + `FluentAssertions` |

**Nullable reference types:** habilitado.
**Namespaces:** file-scoped.
**Async/await:** obligatorio en toda operación de BD y de I/O.

---

## 3. Proyectos de referencia

### PrestControl (referencia arquitectural PRINCIPAL)
Ruta esperada: hermano en el workspace, carpeta `PrestControl`.

Claude Code **debe leer PrestControl primero** y reutilizar sin modificaciones:
- Estructura completa de la solución (`src/PrestControl.App`, `src/PrestControl.ViewModels`, etc.)
- `MainWindow` con sidebar y sistema de navegación
- `LoginView` y flujo de autenticación con BCrypt
- Estilos WPF completos (`Card`, `Boton.Primario`, `Input.Password`, `Texto.Titulo3`, etc.)
- `IDialogService`, `AjustesLocales`, `SesionActual`, `MoneyConverter`, `DateConverter`, `FechaNegocio`, `DbNames`
- Patrón de repositorio con `MySqlConnector`
- `AuditoriaService` y su tabla
- `RespaldoService` (mysqldump + restore)
- `ExportacionService` (Excel manual + automática)
- Estructura de `AjustesLocales.cs` (JSON local)
- Instalador con Inno Setup en `installer/`

**Regla:** cualquier patrón que ya exista en PrestControl se copia y adapta. NO se reinventa.

### POS-400 (referencia de lógica de negocio PRINCIPAL)
Ruta esperada: hermano en el workspace, carpeta `POS-400` o `MiPOSCSharpMySQL`.

Fuente de la lógica de negocio y del esquema de datos:
- Estructura de tablas: `usuario`, `rol`, `permiso`, `rol_permiso`, `usuario_permiso`, `cliente`, `producto`, `factura`, `detalle`
- Triggers de sincronización de permisos al crear/modificar usuarios
- Cálculo de ITBIS 18%
- Lógica de venta (búsqueda, carrito, validación de stock, método de pago)
- Impresión de ticket 80mm (patrón de imagen con logo como marca de agua)
- Cierre de caja por usuario con tiempo activo de sesión
- Búsqueda de comprobante por número y reimpresión
- Sistema de alertas de caducidad con semáforo (verde → rojo)
- Reportes por rango de fechas

**Regla:** el CÓDIGO del POS-400 no se copia porque es Windows Forms. Solo se replican los PATRONES y las QUERIES SQL. Toda la UI se hace en WPF nuevo siguiendo PrestControl.

### Referencia SQL del POS-400
El script `BDPOS-400.sql` es la base del nuevo esquema. Adaptaciones necesarias:
- Todas las columnas monetarias a `DECIMAL(15,2)` sin excepción
- Contraseñas: cambiar `VARCHAR(50)` texto plano a `VARCHAR(255)` para almacenar hash BCrypt
- Agregar columnas de auditoría (`created_at`, `updated_at`, `deleted_at`) donde aplique
- Todas las fechas en UTC
- Agregar tabla `auditoria` (patrón de PrestControl)

---

## 4. Arquitectura de solución

Idéntica a PrestControl. Solo cambia el nombre del namespace raíz.

```
POS-500/
├── POS500.sln
├── src/
│   ├── POS500.App/                 → App.xaml, MainWindow, DI container
│   ├── POS500.Views/               → todas las Views XAML
│   ├── POS500.ViewModels/          → ViewModels
│   ├── POS500.Models/              → entidades de dominio
│   ├── POS500.Services/            → lógica de negocio
│   ├── POS500.Data/                → repositorios, acceso a MySQL
│   ├── POS500.Common/              → helpers, converters, AjustesLocales
│   └── POS500.Printing/            → generación de tickets 80mm
├── tests/
│   ├── POS500.Services.Tests/
│   └── POS500.Data.Tests/
├── scripts/
│   └── db/
│       ├── 001_create_schema.sql
│       ├── 002_seed_data.sql       → roles y permisos base
│       └── 999_rollback.sql
├── docs/
│   ├── DESIGN.md
│   ├── SCHEMA.md
│   └── ITBIS.md                    → notas sobre el cálculo fiscal
├── installer/
│   └── POS500.iss                  → Inno Setup
├── CLAUDE.md                       → este archivo
├── TODO.md
├── CHANGELOG.md
└── BLOCKERS.md
```

**Regla de dependencias (idéntica a PrestControl):**

```
Views → ViewModels → Services → Data → Models
Common es utilizado por todas.
Ninguna dependencia inversa está permitida.
```

---

## 5. Esquema de base de datos

Base: `pos500_db`. `InnoDB`, `utf8mb4_unicode_ci`.

### Tablas de autenticación y control de acceso

Del POS-400, adaptadas al patrón moderno:

| Tabla | Propósito |
|---|---|
| `usuario` | id, username, password_hash (BCrypt), nombre, apellido, rol_id, activo, created_at, updated_at, last_login_at |
| `rol` | id, nombre (Admin/Supervisor/Cajero/Vendedor), descripcion |
| `permiso` | id, codigo, nombre, descripcion |
| `rol_permiso` | rol_id, permiso_id (composite PK) |
| `usuario_permiso` | usuario_id, permiso_id (overrides individuales) |
| `sesion` | id, usuario_id, login_at, logout_at, ip_local |

### Tablas de negocio

| Tabla | Propósito |
|---|---|
| `cliente` | id, cedula, nombre, telefono, direccion, notas, created_at, updated_at, deleted_at |
| `producto` | id, codigo, nombre, precio, cantidad, descripcion, fecha_caducidad, created_at, updated_at, deleted_at |
| `factura` | id, numero_factura, cliente_id (**NULL = venta sin cliente / consumidor final**), usuario_id, fecha_emision, subtotal, itbis, total, metodo_pago, efectivo_recibido, cambio, estado (emitida/anulada), created_at |
| `detalle` | id, factura_id, producto_id, cantidad, precio_unitario, subtotal |
| `cuadre_caja` | id, usuario_id, fecha, total_facturas, total_vendido, tiempo_activo_segundos, created_at |
| `auditoria` | id, usuario_id, entidad, entidad_id, accion, descripcion, timestamp |

### Enumeraciones

```sql
usuario.rol_id             → FK a rol
factura.metodo_pago        → ENUM('efectivo','tarjeta','transferencia','mixto')
factura.estado             → ENUM('emitida','anulada')
producto.estado_caducidad  → CALCULADO (no persistido) — verde/amarillo/naranja/rojo
auditoria.accion           → ENUM('crear','modificar','eliminar','consultar','login','logout','anular')
```

### Triggers requeridos (del POS-400)
- `AFTER INSERT` en `usuario`: sincronizar `usuario_permiso` con los `rol_permiso` del rol asignado
- `AFTER UPDATE` en `usuario.rol_id`: resincronizar permisos si cambió el rol

### Restricciones críticas
- `usuario.username` es `UNIQUE`
- `cliente.cedula` es `UNIQUE`
- `producto.codigo` es `UNIQUE` (cuando no es NULL)
- `factura.numero_factura` es `UNIQUE`
- Todas las lecturas filtran `deleted_at IS NULL`

---

## 6. Roles y permisos

**A diferencia de PrestControl, este proyecto SÍ tiene sistema de roles.** Los cuatro roles base son los del POS-400 original, adaptados:

| Rol | Módulos accesibles |
|---|---|
| **Admin** | Todos los módulos + gestión de usuarios + gestión de roles y permisos + Configuración completa |
| **Supervisor** | Ventas, Clientes, Productos, Almacén, Caducidad, Cuadre de todos los cajeros, Reportes, Búsqueda de comprobantes |
| **Cajero** | Ventas, Clientes (solo consulta), Cuadre de su propio turno, Búsqueda de sus propios comprobantes |
| **Vendedor** | Ventas, Clientes (crear/editar) |
| **Programador** | Todo, como Admin. **Blindado**: ningún Admin lo ve en la lista de usuarios, ni lo edita, ni lo desactiva, ni le cambia la contraseña, ni puede asignar el rol. Solo otro Programador. |

> **Regla añadida por Yuber (2026-07-11):** el módulo **Configuración es EXCLUSIVO del rol Admin**.
> Para los demás roles no aparece en el sidebar. Esto reemplaza el reparto de cards por rol
> que aparecía en §8.4 — la pantalla completa es solo-Admin.

### 6.1. Rescate del desarrollador (006, 2026-10-01)

El 2026-10-01 un cliente olvidó la contraseña del Admin y POS-500 no tenía por
dónde entrar: solo un Admin puede restablecer contraseñas, los usuarios no se
pueden borrar (las facturas los referencian con FK RESTRICT) y el wizard de
cuenta inicial únicamente vuelve si la tabla `usuario` queda vacía. Se agregaron
**dos puertas distintas**, y conviene no confundirlas:

**1. La cuenta Programador — la de todos los días.**
Usuario `Yu`, sembrada con el esquema. Se entra con ella, se va a Usuarios y se
le restablece la contraseña al Admin. **No se pierde nada** y es lo que hay que
usar cuando el negocio ya está andando.

- La contraseña viaja SOLO como hash BCrypt cost 12. En claro vive únicamente en
  `Claude Save\docs\Done\POS500_CodigosYAccesos_*.md`.
- La siembra la hace la aplicación al arrancar
  (`VerificadorBaseDatos.AsegurarProgramadorAsync`), no el seed 002: ese archivo
  se copia a la PC del cliente con el instalador. Por lo mismo,
  `scripts/db/006_*.sql` queda **excluido del instalador**.
- Si la siembra falla (permisos de MySQL), **la app abre igual**: queda un
  Warning en el log. Es una comodidad nuestra, no algo que el cliente necesite.
- El wizard de primer arranque aparece igual que siempre:
  `ExisteAlgunUsuarioAsync` no cuenta a los Programadores.
- Cada login de esa cuenta deja rastro en `auditoria` y un Warning en Serilog.

**2. El código de rescate — volver a cero.**
En el login, **Ctrl+Alt+R** (no hay ningún botón que lleve ahí). Con el código
válido se ve qué hay en la base y, **solo si está virgen**, se habilita borrar
los usuarios para que vuelva a salir el wizard de cuenta inicial.

- El código viaja como SHA-256 (`CodigoRescate`), en claro está en el mismo MD
  privado. Es una lista: el día que se filtre, se agrega uno nuevo y se quita el
  viejo.
- **Se niega si hay facturas o cuadres.** No es precaución de más: las facturas
  apuntan al emisor con FK RESTRICT —el DELETE fallaría igual— y una factura sin
  emisor no se defiende ante la DGII. Con datos adentro, el camino es la puerta 1.
- Lo que borra: usuarios del negocio (el Programador sobrevive), sus permisos,
  las sesiones y la auditoría. Productos y clientes **no se tocan**.
- Al terminar, la app se cierra: al volver a abrirla pide crear la cuenta inicial.

⚠️ **Lo que esto NO resuelve:** es una contraseña fija igual en todas las
instalaciones. Quien la conozca entra con autoridad total en CUALQUIER POS-500.
Después de instalar en cada cliente conviene entrar como `Yu`, cambiarle la
contraseña y anotarla en el expediente de ese cliente.

### Permisos individuales (override)

La tabla `usuario_permiso` permite dar permisos específicos a un usuario aunque su rol no los tenga (patrón del POS-400). Todo cambio en `usuario_permiso` queda registrado en `auditoria`.

### Aplicación en la UI
- El sidebar muestra solo los ítems permitidos según los permisos del `SesionActual`
- Cada ViewModel valida al inicio si el usuario tiene el permiso requerido
- Intentar navegar a una view sin permiso muestra diálogo "No tiene permisos para acceder"

### Aplicación en la BD
- Cada Service valida permisos antes de ejecutar operaciones sensibles (anular factura, eliminar producto, cambiar precio)
- Toda operación mutable queda en `auditoria` con `usuario_id`

---

## 7. Módulos del sistema

Los módulos son los del POS-400 modernizados. Cada uno tiene su View, ViewModel y Service correspondientes.

| # | Módulo | Origen | Notas |
|---|---|---|---|
| 0 | Login | PrestControl | Reutilizar patrón exacto (BCrypt + `SesionActual`) |
| 1 | Shell + Sidebar | PrestControl | Reutilizar `MainWindow`, filtrar ítems por permisos |
| 2 | Dashboard | Nuevo | KPIs de ventas: ventas del día, total del mes, productos por caducar, stock bajo, top vendedores |
| 3 | Vender (FormVentas) | POS-400 | Reescribir en WPF/MVVM. Búsqueda, carrito, ITBIS, impresión. **La selección de cliente es OPCIONAL** (feedback del cliente del POS-400: casi nunca hace falta); además puede desactivarse por completo en Configuración → sección K, quedando visible solo el código de compra |
| 4 | Clientes | POS-400 + PrestControl | Lista + ficha + CRUD (patrón visual PrestControl) |
| 5 | Productos | POS-400 | Lista + CRUD + gestión de caducidad |
| 6 | Almacén | POS-400 | Vista de stock con totales |
| 7 | Caducidad | POS-400 | Semáforo verde/amarillo/naranja/rojo por proximidad |
| 8 | Buscar Comprobante | POS-400 | Buscar por número, reimprimir |
| 9 | Cuadre de Caja | POS-400 | Por usuario, tiempo activo, detalle de facturas |
| 10 | Reportes por Fecha | POS-400 | Rango de fechas + totales |
| 11 | Admin de Usuarios | POS-400 | CRUD de usuarios + asignación de rol + override de permisos |
| 12 | **Configuración** | PrestControl + nuevo | **Ver sección 8** |

### Cálculos y reglas fiscales
- ITBIS estándar: **18%** (configurable en Configuración → Impuestos)
- ITBIS aplica sobre el subtotal, no sobre cada línea individualmente redondeada
- Redondeo: `Math.Round(valor, 2, MidpointRounding.AwayFromZero)`
- El cambio se calcula como `efectivo_recibido - total`
- Documentar todas las fórmulas en `docs/ITBIS.md`

---

## 8. Módulo Configuración (detallado)

Esta es la sección más importante del proyecto según pedido del cliente. Se reutiliza la estructura de PrestControl y se agregan las funciones nuevas necesarias para un POS.

### 8.1. Secciones heredadas de PrestControl (adaptar tal cual)

**A) Apariencia**
- Tamaño del texto: Pequeño / Mediano / Grande
- Enum `TamanoTexto` con `FactorEscala` 1.0 / 1.12 / 1.25
- El shell escala la UI cuando cambia el tamaño (evento `EscalaCambiada`)
- Persistido en `AjustesLocales` (JSON local, no en BD)

**B) Cambio de contraseña**
- 3 campos: contraseña actual, nueva, confirmar
- Validación con BCrypt via `AuthService.CambiarPasswordAsync`
- Aplicable al usuario activo (`SesionActual`)
- **Diferencia con PrestControl:** cualquier usuario puede cambiar su propia contraseña; solo Admin puede resetear la de otros usuarios (esa función va en Admin de Usuarios, no aquí)

**C) Respaldo de la base de datos**
- Botón "Respaldar ahora" → `SaveFileDialog` → `mysqldump` → archivo `.sql`
- Botón "Restaurar desde archivo" → **doble confirmación** obligatoria (patrón exacto de PrestControl)
- Reutilizar `RespaldoService` de PrestControl con cambio de nombre de BD

**D) Exportación a Excel**
- Manual: botón "Exportar ahora" genera `.xlsx` con todas las tablas
- Automática: checkbox + campo "cada N días" + selector de carpeta
- Persistido en `AjustesLocales` (patrón exacto de PrestControl)
- **Diferencia con PrestControl:** las tablas exportadas son diferentes (facturas, productos, cuadres, usuarios) pero el patrón del servicio es idéntico

### 8.2. Sección adaptada

**E) Aviso al iniciar sesión** (adaptación de "Aviso de vencimientos" de PrestControl)

En vez de avisar de préstamos vencidos, avisa de dos cosas críticas del inventario:

1. **Productos por caducar en los próximos 30 días** (configurable en la misma pantalla)
2. **Productos con stock bajo** (umbral configurable, por defecto 10 unidades)

Estructura de UI:
- Checkbox "Avisar al iniciar sobre productos por caducar"
- Slider o input numérico: "Avisar cuando falten X días para caducidad" (default 30)
- Checkbox "Avisar al iniciar sobre productos con stock bajo"
- Input numérico: "Considerar stock bajo cuando queden X unidades o menos" (default 10)
- Botón "Restablecer productos silenciados" (lista `AvisoProductosSilenciados: List<long>` en `AjustesLocales`)

### 8.3. Secciones NUEVAS (específicas para POS)

**F) Datos del negocio**
Requerido para que el ticket impreso muestre la información legal correcta.
- Nombre comercial del negocio
- RNC (Registro Nacional del Contribuyente)
- Dirección
- Teléfono
- Email (opcional)
- Ruta del logo (`ImagePicker` → `OpenFileDialog` filtrando `.png/.jpg`)
- Vista previa del logo dentro del card
- **Persistido en tabla `configuracion_negocio` en BD** (no en `AjustesLocales`), porque es dato compartido entre PCs si algún día se migra

Solo accesible por rol **Admin**.

**G) Impresión y ticket** — *implementada el 2026-10-01; hasta entonces solo
existían los campos en `ajustes.json`, sin pantalla que los escribiera. El
cliente lo reportó como "no reconoce la impresora".*
- Impresora predeterminada (dropdown con impresoras instaladas del sistema)
- Estado de esa impresora (sin papel / sin conexión / en error / trabajos en
  cola), porque el spooler acepta el trabajo aunque la impresora no imprima:
  sin esto, el cajero no tiene forma de saber por qué no sale el papel
- Botón para abrir la cola de Windows de esa impresora
- Tamaño de papel: `80mm` / `Carta` (radio buttons)
- Número de copias del ticket (numérico 1-3)
- Encabezado personalizable (textarea, texto libre que aparece arriba del ticket)
- Pie de ticket personalizable (textarea, "Gracias por su compra", políticas, etc.)
- Botón "Imprimir ticket de prueba" (imprime un ticket dummy para verificar configuración)
- Persistido en `AjustesLocales` (es preferencia por PC — cada terminal puede tener su impresora)

**H) Cálculos e impuestos**
- ITBIS aplicado por defecto: numérico decimal (default 18.00)
- Redondeo: dropdown (`Al centavo más cercano` / `Al peso más cercano` / `Hacia arriba`)
- Símbolo de moneda: text input (default `RD$`)
- Formato de miles: dropdown (`1,234.56` / `1.234,56`)
- **Persistido en tabla `configuracion_negocio`** (dato de negocio, no de PC)

Solo accesible por rol **Admin**.

**I) Numeración de comprobantes**
- Prefijo de factura (default `F-`)
- Siguiente número de factura (numérico, editable con confirmación por ser sensible)
- Formato: dropdown (`F-0001` / `F-2026-0001` / etc.)
- Nota informativa: "El sistema asigna números secuencialmente. Modificarlo puede crear duplicados. Usar con precaución."
- **Persistido en tabla `configuracion_negocio`**

Solo accesible por rol **Admin**.

**J) Gestión de sesión**
- Cerrar sesión automáticamente tras N minutos de inactividad (default: 30, `0` = nunca)
- Requerir contraseña para operaciones sensibles (anular factura, cambiar precios)
- Persistido en `AjustesLocales`

**K) Ventas y facturación** (añadida por Yuber, 2026-07-11)
- Checkbox "Mostrar selección de cliente en la pantalla de Vender" (default: activado)
- Al desactivarlo, la pantalla Vender oculta el selector de cliente y muestra únicamente el código de compra; todas las facturas se emiten con `cliente_id = NULL` (consumidor final)
- Aunque esté activado, seleccionar cliente NUNCA es obligatorio para facturar
- **Persistido en tabla `configuracion_negocio`** (comportamiento del negocio, no de la PC)

### 8.4. Orden de las secciones en la UI


Se muestran como cards apiladas verticalmente en el `ScrollViewer`, en este orden:

1. Apariencia
2. Aviso al iniciar
3. Gestión de sesión
4. Cambio de contraseña
5. Impresión y ticket (preferencia por terminal)
6. Ventas y facturación (sección K)
7. Datos del negocio
8. Cálculos e impuestos
9. Numeración de comprobantes
10. Respaldo de base de datos
11. Exportación a Excel

**El módulo Configuración completo es EXCLUSIVO del rol Admin** (regla de Yuber, 2026-07-11):
no aparece en el sidebar de los demás roles. El cambio de contraseña del propio usuario
sigue disponible para todos los roles, pero se reubica fuera de Configuración
(menú de usuario del shell o card propia) — decidir en Fase 6 y anotar en BLOCKERS.md.

### 8.5. Persistencia

Dos capas distintas según el tipo de dato:

**`AjustesLocales` (JSON local por PC)** — `ajustes.json` junto al ejecutable:
- Tamaño de texto
- Configuración de aviso al iniciar y productos silenciados
- Impresora predeterminada, tamaño de papel, copias
- Encabezado y pie del ticket
- Configuración de exportación automática
- Timeout de sesión inactiva

**Tabla `configuracion_negocio` (BD)** — un solo registro:
- Nombre del negocio, RNC, dirección, teléfono, email, ruta del logo
- ITBIS por defecto, redondeo, moneda, formato de miles
- Prefijo de factura, siguiente número, formato
- Mostrar selección de cliente en Vender (sección K)

Cargar `configuracion_negocio` una vez al iniciar la app y exponer como singleton `ConfiguracionNegocio` (patrón similar a `SesionActual`).

---

## 9. Reglas específicas del proyecto

Hereda todas las reglas de PrestControl (decimal para dinero, UTC en BD, soft deletes, BCrypt, auditoría, parametrized queries). Adiciones específicas de POS-500:

1. **ITBIS calculado sobre subtotal**, no acumulando redondeos por línea. Documentar en `docs/ITBIS.md`.
2. **Números de factura secuenciales y atómicos.** Al emitir factura, `SELECT ... FOR UPDATE` sobre `configuracion_negocio.siguiente_numero`, incrementar en la misma transacción.
3. **Nunca eliminar facturas emitidas.** Solo se pueden anular (estado `anulada`), lo que las mantiene en el historial. Anular requiere permiso especial y queda en `auditoria`.
4. **Stock decrementado dentro de la transacción de venta.** Nunca fuera. Si falla la impresión, la venta ya está persistida y se puede reimprimir.
5. **Validación de stock antes de agregar al carrito.** Si otro cajero está vendiendo el mismo producto simultáneamente, revalidar al facturar.
6. **Impresión no bloquea la venta.** Si la impresora falla, la venta se marca como completada y aparece un aviso "Ticket pendiente de impresión" con botón para reintentar.
7. **Tiempo activo por usuario.** Al login se inicia contador; al logout o cierre de app se guarda en tabla `sesion`. Se usa en Cuadre de Caja.
8. **El cuadre de caja no se puede modificar una vez cerrado.** Es solo lectura tras generarlo.

---

## 10. Fases de desarrollo sugeridas

Estructura similar a PrestControl, adaptada al alcance del POS.

### Fase 1 — Cimientos (semana 1)
- Clonar estructura de PrestControl como base
- Renombrar namespaces a `POS500.*`
- Adaptar `MainWindow` y sidebar a los módulos del POS
- Crear `pos500_db` con script `001_create_schema.sql`
- Roles y permisos base (script `002_seed_data.sql`)
- Login funcional con BCrypt (reutilizando de PrestControl)
- `SesionActual` con soporte de rol y permisos
- Aplicación del `DESIGN.md`

### Fase 2 — Datos maestros (semana 2)
- Módulo Clientes (CRUD)
- Módulo Productos (CRUD con caducidad)
- Módulo Almacén (vista de stock)
- Módulo Caducidad (con semáforo)

### Fase 3 — Ventas y facturación (semanas 3-4)
- Módulo Vender: búsqueda, carrito, validación de stock, ITBIS
- Impresión de ticket 80mm (reutilizar patrón de POS-400, adaptar a WPF)
- Emisión atómica de números de factura
- `docs/ITBIS.md` con la matemática

### Fase 4 — Operaciones (semana 5)
- Módulo Buscar Comprobante (con reimpresión)
- Módulo Cuadre de Caja
- Anulación de facturas con permiso

### Fase 5 — Analítica (semana 6)
- Dashboard con KPIs
- Módulo Reportes por Fecha
- Gráfico de tendencia con `LiveChartsCore`

### Fase 6 — Administración y Configuración (semana 7)
- Módulo Admin de Usuarios (CRUD + asignación de rol + override de permisos)
- **Módulo Configuración COMPLETO** (todas las 10 secciones descritas en la sección 8)
- Tabla `configuracion_negocio` + carga singleton al iniciar

### Fase 7 — Empaquetado (semana 8)
- Instalador con Inno Setup (reutilizar el de PrestControl)
- Script de instalación de MySQL Community
- `docs/INSTALL.md` y `docs/MANUAL.md`

---

## 11. Testing

Cobertura mínima:
- **VentaService** (cálculo de ITBIS, stock, número de factura): 90%+
- **AuthService** (login, cambio de contraseña, permisos): 90%+
- **PermisoValidator** (matriz rol → permisos): 100%
- **AlertaCaducidadCalculator** (semáforo): 100%
- **Repositorios:** integración contra BD `pos500_test`

Casos obligatorios para `VentaService`:
- Venta simple con 1 producto y efectivo exacto
- Venta con múltiples productos y ITBIS calculado sobre subtotal
- Venta con stock insuficiente (debe fallar y no persistir nada)
- Emisión concurrente de dos ventas simultáneas (debe generar números distintos)
- Anulación de factura (verificar que queda en `auditoria`)

---

## 12. Anti-patrones prohibidos

Todos los de PrestControl más:

- ❌ **Copiar código Windows Forms directamente del POS-400.** Solo se replican patrones lógicos y queries SQL.
- ❌ **Guardar contraseñas en texto plano.** BCrypt sin excepción, incluso en seed data.
- ❌ **Calcular ITBIS línea por línea acumulando redondeos.** Siempre sobre subtotal.
- ❌ **Emitir factura sin transacción.** El número + inserción + decremento de stock son atómicos.
- ❌ **Permitir eliminar facturas.** Solo anular.
- ❌ **Bloquear la venta por fallo de impresión.** La venta se completa; la impresión se puede reintentar.
- ❌ **Mostrar módulos en el sidebar sin verificar permisos.** El filtrado es obligatorio.
- ❌ **Hardcodear el ITBIS del 18%** en el código. Leer de `ConfiguracionNegocio` (configurable en Configuración → Cálculos e impuestos).
- ❌ **Hardcodear datos del negocio** (nombre, RNC, dirección) en el ticket. Leer de `ConfiguracionNegocio`.

---

## 13. Entregables por fase

Idénticos a PrestControl:
1. Commit descriptivo: `[Fase N] Descripción corta`
2. Actualización de `TODO.md`
3. Actualización de `CHANGELOG.md`
4. Screenshots en `docs/screenshots/`
5. Notas de bloqueos en `BLOCKERS.md`

---

## 14. Instrucciones de arranque para Claude Code

Al iniciar cada sesión:

1. Leer este `CLAUDE.md` completo
2. Leer `docs/DESIGN.md`
3. Verificar y leer PrestControl en el workspace — es la referencia arquitectural principal
4. Verificar y leer POS-400 en el workspace — es la referencia de lógica de negocio y esquema SQL
5. Verificar existencia de `TODO.md`, `BLOCKERS.md`, `CHANGELOG.md`. Si no, crearlos.
6. Verificar la última fase completada mirando `CHANGELOG.md`
7. Continuar la siguiente tarea pendiente en `TODO.md` respetando el orden de fases

**Regla de reutilización:** antes de escribir cualquier archivo, verificar si su equivalente existe en PrestControl. Si existe, copiar y adaptar en vez de escribir desde cero. Esto aplica especialmente a:
- Estilos WPF completos (`Styles/Estilos.xaml`)
- `MainWindow.xaml` y su sidebar
- `LoginView.xaml`
- Converters (`MoneyConverter`, `DateConverter`, `InverseBooleanConverter`, `IgualdadConverter`)
- `IDialogService` y su implementación
- `AjustesLocales` (adaptando propiedades al POS)
- `SesionActual`
- `AuthService` (adaptando para soporte multi-usuario con roles)
- `RespaldoService` y `ExportacionService` (adaptando queries)
- `AuditoriaService`
- Instalador Inno Setup

**Regla de ambigüedad:** ante duda entre "hacer como PrestControl" o "hacer como POS-400", **preferir PrestControl** para todo lo arquitectural y visual, y **preferir POS-400** para todo lo relacionado con lógica de venta, ITBIS y flujo de facturación.

**Frente a decisiones técnicas nuevas:** documentar en `BLOCKERS.md` y consultar al desarrollador antes de asumir.

---

## 15. Contacto y ownership

- **Desarrollador:** Yuber Santana
- **Cliente final:** A definir contractualmente
- **Licencia:** Software propietario, entregado con contrato de mantenimiento
