-- =============================================================
-- POS-500 — Precio de costo del producto
-- Script: 007_precio_costo.sql
--
-- El cliente pidio (About the POS-500.txt):
--   "agregar una columna nueva de precio... el cliente registra un precio que
--    es a como le llegan el producto, pero el mismo tiene otro precio a vender
--    mas caro; se quiere poder ingresar el precio de venta real en vez de un
--    precio unico a como ingreso el producto."
--
-- DISENO: la columna 'precio' que ya existia ES el precio de VENTA (lo que se
-- cobra; lo usa la venta, el detalle y el ticket). NO se toca para no romper el
-- historico. Se AGREGA 'precio_costo' (a como llega). Es NULL en los productos
-- que ya existen: costo desconocido hasta que el dueño lo complete. El margen
-- (venta - costo) se calcula en la app, no se persiste.
--
-- Es IDEMPOTENTE: se puede correr las veces que haga falta.
-- Rollback: 007_rollback.sql
-- =============================================================

SET NAMES utf8mb4;

USE pos500_db;

-- --- producto.precio_costo ---
SET @falta := (
  SELECT COUNT(*) = 0
  FROM information_schema.COLUMNS
  WHERE TABLE_SCHEMA = DATABASE()
    AND TABLE_NAME = 'producto'
    AND COLUMN_NAME = 'precio_costo');

SET @sql := IF(@falta,
  "ALTER TABLE producto
     ADD COLUMN precio_costo DECIMAL(15,2) NULL AFTER precio",
  'SELECT "producto ya tiene precio_costo" AS aviso');
PREPARE stmt FROM @sql; EXECUTE stmt; DEALLOCATE PREPARE stmt;

-- Verificacion
SELECT COLUMN_NAME, COLUMN_TYPE, IS_NULLABLE
FROM information_schema.COLUMNS
WHERE TABLE_SCHEMA = DATABASE()
  AND TABLE_NAME = 'producto'
  AND COLUMN_NAME IN ('precio', 'precio_costo');
