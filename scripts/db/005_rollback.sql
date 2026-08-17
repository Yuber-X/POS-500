-- =============================================================
-- POS-500 — Rollback de la comision del vendedor
-- Script: 005_rollback.sql  (deshace 005_comision_vendedor.sql)
--
-- Borra el porcentaje configurado junto con las columnas. No hay nada que
-- rescatar: la comision no se guarda por factura, se calcula al mostrarla.
-- Ninguna venta ya emitida cambia por esto.
--
-- Es idempotente.
-- =============================================================

SET NAMES utf8mb4;

USE pos500_db;

SET @existe := (
  SELECT COUNT(*) > 0
  FROM information_schema.COLUMNS
  WHERE TABLE_SCHEMA = DATABASE()
    AND TABLE_NAME = 'configuracion_negocio'
    AND COLUMN_NAME = 'comision_en_factura');

SET @sql := IF(@existe,
  'ALTER TABLE configuracion_negocio DROP COLUMN comision_en_factura',
  'SELECT "comision_en_factura ya no existe" AS aviso');
PREPARE stmt FROM @sql; EXECUTE stmt; DEALLOCATE PREPARE stmt;

SET @existe := (
  SELECT COUNT(*) > 0
  FROM information_schema.COLUMNS
  WHERE TABLE_SCHEMA = DATABASE()
    AND TABLE_NAME = 'configuracion_negocio'
    AND COLUMN_NAME = 'comision_activa');

SET @sql := IF(@existe,
  'ALTER TABLE configuracion_negocio
     DROP COLUMN comision_activa,
     DROP COLUMN comision_porcentaje',
  'SELECT "la comision del vendedor ya no existe" AS aviso');
PREPARE stmt FROM @sql; EXECUTE stmt; DEALLOCATE PREPARE stmt;
