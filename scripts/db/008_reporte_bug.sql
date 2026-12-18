-- =============================================================
-- 008 — reporte_bug: historial de reportes al técnico (2026-12-18)
--
-- Instalaciones NUEVAS: la tabla ya está en 001_create_schema.sql.
-- Instalaciones EXISTENTES: la crea la app al arrancar
-- (VerificadorBaseDatos.ActualizarEsquemaAsync). Este script es la copia
-- de referencia/manual; no se embebe ni se corre solo.
-- =============================================================
USE pos500_db;

CREATE TABLE IF NOT EXISTS reporte_bug (
  id              BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  fecha_utc       DATETIME        NOT NULL DEFAULT (UTC_TIMESTAMP()),
  usuario_id      BIGINT UNSIGNED NULL,
  usuario_nombre  VARCHAR(120)    NOT NULL,
  rol             VARCHAR(60)     NOT NULL,
  origen          ENUM('cliente','programador') NOT NULL DEFAULT 'cliente',
  pantalla        VARCHAR(80)     NOT NULL,
  seccion         VARCHAR(120)    NOT NULL,
  descripcion     TEXT            NOT NULL,
  app_version     VARCHAR(20)     NOT NULL,
  metadatos       MEDIUMTEXT      NULL,
  enviado         TINYINT(1)      NOT NULL DEFAULT 0,
  created_at      TIMESTAMP       NOT NULL DEFAULT CURRENT_TIMESTAMP,
  PRIMARY KEY (id),
  KEY ix_reporte_fecha (fecha_utc),
  CONSTRAINT fk_reporte_usuario FOREIGN KEY (usuario_id)
    REFERENCES usuario (id) ON DELETE SET NULL
) ENGINE=InnoDB;
