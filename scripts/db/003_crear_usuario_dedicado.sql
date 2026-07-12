-- =============================================================
-- POS-500 — Usuario MySQL dedicado para la instalación final
-- Script: 003_crear_usuario_dedicado.sql
-- Ejecutar como root UNA sola vez en la PC del cliente.
--
-- ⚠ IMPORTANTE: cambia 'CAMBIAR-ESTA-CLAVE' por una contraseña real y usa
--   esa misma contraseña en POS500.App.dll.config.
--   La aplicación NUNCA debe correr como root en producción.
-- =============================================================

SET NAMES utf8mb4;

CREATE USER IF NOT EXISTS 'pos500'@'localhost'
  IDENTIFIED BY 'CAMBIAR-ESTA-CLAVE';

-- Permisos solo sobre la base de datos de la aplicación (nada más).
-- Incluye DELETE porque la app lo necesita para reasignar permisos de usuario
-- (usuario_permiso); las ventas y clientes usan soft delete, nunca se borran.
GRANT SELECT, INSERT, UPDATE, DELETE ON pos500_db.* TO 'pos500'@'localhost';

-- Necesarios para respaldar desde Configuración (mysqldump)
GRANT LOCK TABLES, SHOW VIEW, TRIGGER ON pos500_db.* TO 'pos500'@'localhost';

FLUSH PRIVILEGES;

-- Verificación rápida:
-- SHOW GRANTS FOR 'pos500'@'localhost';
--
-- NOTA: este usuario NO puede crear la base de datos. Si la BD todavía no
-- existe, ábrela una primera vez con root (o ejecuta 001 + 002 a mano) para
-- que POS-500 la genere, y recién entonces cambia el App.config al usuario
-- dedicado. Restaurar respaldos también requiere privilegios de estructura.
