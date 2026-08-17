# INSTALL.md — Guía de instalación de POS-500

> Para quien instala el sistema en la PC del cliente (Yuber o un técnico).
> Tiempo estimado: 20–30 minutos. Windows 10 (build 19041) u 11, 64 bits.

---

## 1. Requisitos

| Componente | Versión | Nota |
|---|---|---|
| Windows | 10 (build 19041) o 11, x64 | |
| MySQL Community Server | 8.0 o superior | Única dependencia externa |
| .NET | — | NO hace falta: el instalador lo incluye todo |

---

## 2. Instalar MySQL Server

**Desde la versión 1.1.0 el instalador de POS-500 lo trae adentro**, junto con
AnyDesk y Google Drive. Al correrlo aparece la página *"Programas necesarios"*
con una casilla por programa: se desmarca lo que la PC ya tenga.

MySQL se abre con **su ventana visible, a propósito**. No es un error: en la
pantalla *Accounts and Roles* hay que elegir la **contraseña de root**, y esa se
decide con el cliente delante, no se deja al azar.

Configuración recomendada dentro del asistente de MySQL:

- Setup Type: **Server only**
- Config Type: **Development Computer** (consume menos RAM)
- Puerto: **3306** (por defecto)
- Authentication: **Use Strong Password Encryption**
- Root password: elegirla y **anotarla en un lugar seguro**
- Windows Service: dejar **MySQL80**, arranque automático ✔

Al terminar, verificar que el servicio corre: `services.msc` → MySQL80 →
*En ejecución*.

> **Sin internet también funciona.** El instalador lleva el paquete completo de
> MySQL (593 MB), no el descargador de 2 MB. Ese descargador se usó hasta la
> 1.1.0 y en un local con mala conexión se saltó la pantalla de la contraseña de
> root: nadie supo cuál había quedado puesta.

Si hace falta instalar MySQL aparte (por ejemplo con el instalador chico de
~60 MB, el que va sin prerequisitos), se baja de
https://dev.mysql.com/downloads/installer/ con la misma configuración de arriba.

## 3. Instalar POS-500

1. Ejecutar **`POS500_Setup_x.x.x.exe`** y seguir el asistente.
2. Se instala en `C:\Program Files\POS-500` con acceso directo en el escritorio.

### Si es una actualización sobre una versión anterior

Se instala encima, sin desinstalar nada. **No se toca la base de datos ni la
configuración**: `POS500.App.dll.config` no se pisa en las actualizaciones.

Al abrir, POS-500 revisa si a la base le falta algo del esquema nuevo y se lo
agrega solo, sin preguntar. Toma un instante y no altera nada de lo cargado. Si
no pudiera hacerlo —por ejemplo si el usuario de MySQL configurado no tiene
permiso para modificar tablas— lo dice con el motivo y no abre: los datos están
intactos y se resuelve corriendo el script que indica el mensaje como root.

## 4. La base de datos se crea SOLA

**No hace falta ejecutar ningún script.** Al abrir POS-500 por primera vez:

1. La app detecta que la base de datos no existe y pregunta:
   *"¿Quieres crearla ahora?"* → **Sí**.
2. Crea `pos500_db` con todas las tablas, los 4 roles (Admin, Supervisor, Cajero,
   Vendedor) y sus permisos.
3. Aparece el asistente **"Crear cuenta inicial"**: el cliente elige su usuario, nombre y
   una contraseña de mínimo 8 caracteres. **Esa cuenta es el Administrador** — anotarla.

> Para que la app pueda crear la base de datos, la cadena de conexión debe usar un usuario
> con permiso de creación (root sirve). Ver el paso 5 para dejarlo seguro después.

Si prefieres crearla a mano (o el usuario configurado no puede):
```sql
SOURCE C:/Program Files/POS-500/scripts/db/001_create_schema.sql;
SOURCE C:/Program Files/POS-500/scripts/db/002_seed_data.sql;
```
Ejecutar el cliente con `mysql -uroot -p --default-character-set=utf8mb4` para que los
acentos ("Almacén", "Configuración") se guarden bien.

## 5. Configurar la conexión (recomendado para producción)

Por seguridad, la app no debería correr como root:

1. Abrir `scripts\db\003_crear_usuario_dedicado.sql`, reemplazar `CAMBIAR-ESTA-CLAVE`
   por una contraseña real y ejecutarlo como root.
2. Editar (como administrador) `C:\Program Files\POS-500\POS500.App.dll.config`:

```xml
<connectionStrings>
  <add name="POS500Db"
       connectionString="Server=localhost;Port=3306;Database=pos500_db;Uid=pos500;Pwd=LA-CLAVE-DEL-PASO-1;" />
</connectionStrings>
```

> Hazlo **después** del primer arranque: el usuario dedicado no puede crear la base de datos.

## 6. Después de instalar (checklist)

- [ ] Entrar como Admin y **crear los usuarios** de los empleados (Configuración no, sino **Usuarios**):
      elegir su rol y ajustar sus permisos (por ejemplo, quitarle a un cajero editar productos)
- [ ] Configuración → **Datos del negocio**: nombre, RNC (opcional), dirección y teléfono
      (salen impresos en cada factura)
- [ ] Configuración → **Cálculos e impuestos**: confirmar el ITBIS (18%) o desactivarlo si no aplica
- [ ] Configuración → **Respaldar ahora** → guardar el primer respaldo y verificar que el .sql se creó
- [ ] Configuración → activar el **export automático a Excel** si el cliente lo quiere
- [ ] Configuración → **tamaño de texto** cómodo para el cliente
- [ ] Configuración → **cierre de caja automático** si quiere que la caja se cierre sola a cierta hora
- [ ] Cargar los **productos** (con su código de barras, si lo tienen)
- [ ] Entregar el **MANUAL.md** al cliente
- [ ] Acordar rutina de respaldo (recomendado: semanal, a USB o nube)

## 7. Migrar a otra PC

1. En la PC vieja: Configuración → **Respaldar ahora** → guardar el `.sql` en un USB.
2. En la PC nueva: seguir esta guía (pasos 2–5).
3. Configuración → **Restaurar desde archivo…** → elegir el `.sql` del USB.
4. Listo: ventas, numeración de facturas, productos, clientes, usuarios e historial quedan idénticos.

> **Revisá un nombre con tilde** después de restaurar (un cliente "Peña", un
> producto "Jabón"). Hasta la versión 1.1.0 la restauración rompía los acentos
> en silencio y "José Ángel" quedaba como "Jos". Está corregido en la 1.2.0,
> pero si vas a migrar desde una PC vieja conviene mirarlo igual.
>
> **Si venís de un respaldo hecho con 1.1.0 o anterior**, el archivo está bien:
> el problema estaba al restaurar, no al respaldar. Restauralo con 1.2.0 y los
> acentos entran completos.

## 8. Problemas comunes

| Síntoma | Causa probable | Solución |
|---|---|---|
| "No se pudo conectar con MySQL" al abrir | Servicio MySQL80 detenido | `services.msc` → iniciar MySQL80 |
| "MySQL rechazó el usuario o la contraseña" | Contraseña del App.config no coincide | Revisar paso 5 |
| La app pide crear la BD y falla | El usuario configurado no puede crear bases | Usar root la primera vez, o ejecutar 001+002 a mano |
| Los acentos se ven raros ("Almac├®n") | Los scripts se corrieron sin UTF-8 | Ejecutar `scripts\db\004_reparar_acentos.sql` |
| Respaldo falla: "no se encontró mysqldump" | MySQL instalado sin agregarlo al PATH | La app lo busca sola en `Program Files\MySQL`; verificar que exista `bin\mysqldump.exe` |
| El menú no muestra todos los módulos | El usuario no tiene esos permisos | Entrar como Admin → Usuarios → ajustar sus permisos |
| Ventana de login cortada | Resolución muy baja | Mínimo 1280×720 |

---
*POS-500 · desarrollado por Yuber Santana · soporte según contrato de mantenimiento.*
