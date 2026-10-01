-- =============================================================
-- POS-500 — Seed de roles y permisos base
-- Script: 002_seed_data.sql (requerido para operar — NO es data de prueba)
-- Ejecutar después de 001_create_schema.sql.
-- NOTA: no crea ningún usuario. El primer arranque de la app muestra
-- el wizard "Crear cuenta inicial" que crea el Admin con BCrypt
-- (patrón PrestControl) — jamás contraseñas en texto plano aquí.
-- =============================================================

-- Los scripts están en UTF-8. Sin esto, el cliente mysql.exe asume la
-- codificación de la consola y guarda 'Almacén' como basura (mojibake).
SET NAMES utf8mb4;

USE pos500_db;

-- Roles (los 4 de la spec; el rol 'USER' del POS-400 se descarta)
INSERT INTO rol (nombre, descripcion) VALUES
  ('Admin',      'Acceso total, único rol con Configuración y gestión de usuarios'),
  ('Supervisor', 'Operación completa del piso de venta, sin configuración ni usuarios'),
  ('Cajero',     'Ventas, consulta de clientes, su propio cuadre y comprobantes'),
  ('Vendedor',   'Ventas y gestión de clientes'),
  -- Rescate del desarrollador (006, 2026-10-01). No se ofrece en la pantalla de
  -- Usuarios y ningún Admin lo ve: el blindaje vive en UsuarioService.
  ('Programador','Autoridad total del sistema — reservado al desarrollador. Solo otro Programador puede verlo o modificarlo.');

-- Permisos por módulo/acción
INSERT INTO permiso (codigo, nombre, descripcion) VALUES
  ('panel',              'Dashboard',                 'KPIs de ventas del día/mes'),
  ('vender',             'Vender',                    'Pantalla de facturación'),
  ('clientes',           'Clientes (ver)',            'Consulta de clientes'),
  ('clientes_editar',    'Clientes (crear/editar)',   'Alta y edición de clientes'),
  ('productos',          'Productos',                 'CRUD de productos y caducidad'),
  ('almacen',            'Almacén',                   'Vista de stock con totales'),
  ('caducidad',          'Caducidad',                 'Semáforo de productos por caducar'),
  ('comprobantes',       'Buscar comprobante',        'Búsqueda y reimpresión de sus propias facturas'),
  ('comprobantes_todos', 'Comprobantes de todos',     'Ver facturas de todos los usuarios'),
  ('cuadre',             'Cuadre de caja',            'Cuadre del propio turno'),
  ('cuadre_todos',       'Cuadre de todos',           'Cuadres de todos los cajeros'),
  ('reportes',           'Reportes por fecha',        'Reportes por rango de fechas'),
  ('facturas_anular',    'Anular facturas',           'Permiso especial: anulación con auditoría'),
  ('usuarios',           'Admin de usuarios',         'CRUD de usuarios, roles y overrides'),
  ('configuracion',      'Configuración',             'EXCLUSIVO Admin (regla 2026-07-11)');

-- Admin: todos los permisos
INSERT INTO rol_permiso (rol_id, permiso_id)
SELECT r.id, p.id FROM rol r CROSS JOIN permiso p
WHERE r.nombre = 'Admin';

-- Supervisor: todo el piso de venta, sin configuracion/usuarios
INSERT INTO rol_permiso (rol_id, permiso_id)
SELECT r.id, p.id FROM rol r
JOIN permiso p ON p.codigo IN
  ('panel','vender','clientes','clientes_editar','productos','almacen','caducidad',
   'comprobantes','comprobantes_todos','cuadre','cuadre_todos','reportes','facturas_anular')
WHERE r.nombre = 'Supervisor';

-- Cajero: ventas, clientes solo consulta, su cuadre, sus comprobantes
INSERT INTO rol_permiso (rol_id, permiso_id)
SELECT r.id, p.id FROM rol r
JOIN permiso p ON p.codigo IN ('vender','clientes','comprobantes','cuadre')
WHERE r.nombre = 'Cajero';

-- Vendedor: ventas y clientes con edición
INSERT INTO rol_permiso (rol_id, permiso_id)
SELECT r.id, p.id FROM rol r
JOIN permiso p ON p.codigo IN ('vender','clientes','clientes_editar')
WHERE r.nombre = 'Vendedor';

-- Programador: todos los permisos, como Admin (006)
INSERT INTO rol_permiso (rol_id, permiso_id)
SELECT r.id, p.id FROM rol r CROSS JOIN permiso p
WHERE r.nombre = 'Programador';

-- La CUENTA que usa ese rol no se siembra acá a propósito: este archivo se
-- copia a la PC del cliente con el instalador, y ni el nombre de usuario ni el
-- hash tienen por qué quedar a la vista en un .sql. La siembra la hace la
-- aplicación al arrancar (VerificadorBaseDatos.AsegurarProgramadorAsync); para
-- hacerlo a mano está scripts/db/006, que NO viaja en el instalador.
