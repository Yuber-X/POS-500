-- =============================================================
-- POS-500 — Comision del vendedor
-- Script: 005_comision_vendedor.sql
--
-- Traido de FAControl, donde el punto de venta vivio integrado a la suite
-- (scripts 037 y 038 de ese proyecto). Alli lo pidio el dueño asi:
--   "agregar un textbox para escribir el porcentaje de la comision del
--    vendedor, que se muestre en Vender debajo del subtotal; debe tener un
--    checkbox para activar la comision del vendedor."
--   y despues: "agregar un nuevo checkbox para mostrar la comision del
--    vendedor en la factura si esta activa."
--
-- ES DEL NEGOCIO, NO DE LA TERMINAL. Si el dueño fija 5% de comision, ese 5%
-- rige en las tres cajas: no tendria sentido que la caja 2 pagara una comision
-- distinta al mismo vendedor. Por eso va en configuracion_negocio (la base) y
-- no en ajustes.json (por PC). Mismo criterio que el ITBIS.
--
-- LA FACTURA ARRANCA LIMPIA. comision_en_factura empieza APAGADA incluso donde
-- la comision ya este encendida: mostrarle al cliente lo que gana el vendedor
-- es una decision del dueño, y nadie la toma por el. Depende ademas de
-- comision_activa — sin comision no hay nada que imprimir, por mas marcada que
-- este la casilla.
--
-- Es IDEMPOTENTE: se puede correr las veces que haga falta.
-- Rollback: 005_rollback.sql
-- =============================================================

SET NAMES utf8mb4;

USE pos500_db;

-- --- comision_activa + comision_porcentaje ---
SET @falta := (
  SELECT COUNT(*) = 0
  FROM information_schema.COLUMNS
  WHERE TABLE_SCHEMA = DATABASE()
    AND TABLE_NAME = 'configuracion_negocio'
    AND COLUMN_NAME = 'comision_activa');

SET @sql := IF(@falta,
  "ALTER TABLE configuracion_negocio
     ADD COLUMN comision_activa     TINYINT(1)   NOT NULL DEFAULT 0 AFTER itbis_tasa,
     ADD COLUMN comision_porcentaje DECIMAL(5,2) NOT NULL DEFAULT 0.00 AFTER comision_activa",
  'SELECT "configuracion_negocio ya tiene la comision del vendedor" AS aviso');
PREPARE stmt FROM @sql; EXECUTE stmt; DEALLOCATE PREPARE stmt;

-- --- comision_en_factura ---
SET @falta := (
  SELECT COUNT(*) = 0
  FROM information_schema.COLUMNS
  WHERE TABLE_SCHEMA = DATABASE()
    AND TABLE_NAME = 'configuracion_negocio'
    AND COLUMN_NAME = 'comision_en_factura');

SET @sql := IF(@falta,
  "ALTER TABLE configuracion_negocio
     ADD COLUMN comision_en_factura TINYINT(1) NOT NULL DEFAULT 0 AFTER comision_porcentaje",
  'SELECT "configuracion_negocio ya tiene comision_en_factura" AS aviso');
PREPARE stmt FROM @sql; EXECUTE stmt; DEALLOCATE PREPARE stmt;

-- Verificacion
SELECT comision_activa, comision_porcentaje, comision_en_factura
FROM configuracion_negocio WHERE id = 1;
