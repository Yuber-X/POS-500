-- =============================================================
-- POS-500 — Rollback de 007_precio_costo.sql
-- Script: 007_rollback.sql
--
-- Quita la columna precio_costo de producto. El precio de venta ('precio') se
-- conserva intacto. OJO: se pierden los costos que se hayan registrado.
--
-- Es IDEMPOTENTE: se puede correr aunque la columna ya no exista.
-- =============================================================

SET NAMES utf8mb4;

USE pos500_db;

SET @existe := (
  SELECT COUNT(*) > 0
  FROM information_schema.COLUMNS
  WHERE TABLE_SCHEMA = DATABASE()
    AND TABLE_NAME = 'producto'
    AND COLUMN_NAME = 'precio_costo');

SET @sql := IF(@existe,
  "ALTER TABLE producto DROP COLUMN precio_costo",
  'SELECT "producto no tiene precio_costo; nada que revertir" AS aviso');
PREPARE stmt FROM @sql; EXECUTE stmt; DEALLOCATE PREPARE stmt;
