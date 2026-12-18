-- =============================================================
-- 008 ROLLBACK — elimina reporte_bug (2026-12-18)
-- Borra el historial de reportes al técnico. Irreversible.
-- =============================================================
USE pos500_db;

DROP TABLE IF EXISTS reporte_bug;
