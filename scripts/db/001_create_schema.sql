-- =============================================================
-- POS-500 — Esquema inicial
-- Script: 001_create_schema.sql
-- Motor: MySQL 8.0+ · InnoDB · utf8mb4_unicode_ci
-- Origen: BDPOS-400.sql modernizado con las reglas de PrestControl:
--   dinero DECIMAL(15,2), fechas DATETIME en UTC, soft deletes,
--   BCrypt (nunca texto plano), auditoría, numeración atómica.
-- Los triggers usan DELIMITER (solo para el cliente mysql); el
-- auto-aprovisionamiento de la app los ejecuta como bloques separados
-- usando los marcadores "-- @bloque".
-- =============================================================

-- Los scripts están en UTF-8. Sin esto, el cliente mysql.exe asume la
-- codificación de la consola y guarda 'Almacén' como basura (mojibake).
SET NAMES utf8mb4;

CREATE DATABASE IF NOT EXISTS pos500_db
  CHARACTER SET utf8mb4
  COLLATE utf8mb4_unicode_ci;

USE pos500_db;

-- -------------------------------------------------------------
-- rol: catálogo de roles (Admin / Supervisor / Cajero / Vendedor)
-- -------------------------------------------------------------
CREATE TABLE rol (
  id          INT UNSIGNED NOT NULL AUTO_INCREMENT,
  nombre      VARCHAR(50)  NOT NULL,
  descripcion VARCHAR(200) NULL,
  PRIMARY KEY (id),
  UNIQUE KEY uq_rol_nombre (nombre)
) ENGINE=InnoDB;

-- -------------------------------------------------------------
-- permiso: catálogo de permisos por módulo/acción
-- -------------------------------------------------------------
CREATE TABLE permiso (
  id          INT UNSIGNED NOT NULL AUTO_INCREMENT,
  codigo      VARCHAR(50)  NOT NULL,             -- ej: 'vender', 'clientes_editar'
  nombre      VARCHAR(100) NOT NULL,
  descripcion VARCHAR(200) NULL,
  PRIMARY KEY (id),
  UNIQUE KEY uq_permiso_codigo (codigo)
) ENGINE=InnoDB;

-- -------------------------------------------------------------
-- rol_permiso: permisos que otorga cada rol
-- -------------------------------------------------------------
CREATE TABLE rol_permiso (
  rol_id     INT UNSIGNED NOT NULL,
  permiso_id INT UNSIGNED NOT NULL,
  PRIMARY KEY (rol_id, permiso_id),
  CONSTRAINT fk_rolperm_rol FOREIGN KEY (rol_id)
    REFERENCES rol (id) ON DELETE CASCADE ON UPDATE CASCADE,
  CONSTRAINT fk_rolperm_permiso FOREIGN KEY (permiso_id)
    REFERENCES permiso (id) ON DELETE CASCADE ON UPDATE CASCADE
) ENGINE=InnoDB;

-- -------------------------------------------------------------
-- usuario: empleados del negocio (multiusuario, a diferencia de PrestControl)
-- -------------------------------------------------------------
CREATE TABLE usuario (
  id            BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  username      VARCHAR(50)  NOT NULL,
  password_hash VARCHAR(100) NOT NULL,           -- BCrypt cost 12, JAMÁS texto plano
  nombre        VARCHAR(100) NOT NULL,
  apellido      VARCHAR(100) NULL,
  rol_id        INT UNSIGNED NULL,
  activo        TINYINT(1)   NOT NULL DEFAULT 1,
  created_at    DATETIME     NOT NULL DEFAULT (UTC_TIMESTAMP()),
  updated_at    DATETIME     NULL,
  last_login_at DATETIME     NULL,
  PRIMARY KEY (id),
  UNIQUE KEY uq_usuario_username (username),
  CONSTRAINT fk_usuario_rol FOREIGN KEY (rol_id)
    REFERENCES rol (id) ON DELETE SET NULL ON UPDATE CASCADE
) ENGINE=InnoDB;

-- -------------------------------------------------------------
-- usuario_permiso: permisos efectivos por usuario
-- (sincronizado desde rol_permiso por triggers + overrides manuales)
-- -------------------------------------------------------------
CREATE TABLE usuario_permiso (
  usuario_id BIGINT UNSIGNED NOT NULL,
  permiso_id INT UNSIGNED    NOT NULL,
  PRIMARY KEY (usuario_id, permiso_id),
  CONSTRAINT fk_usuperm_usuario FOREIGN KEY (usuario_id)
    REFERENCES usuario (id) ON DELETE CASCADE ON UPDATE CASCADE,
  CONSTRAINT fk_usuperm_permiso FOREIGN KEY (permiso_id)
    REFERENCES permiso (id) ON DELETE CASCADE ON UPDATE CASCADE
) ENGINE=InnoDB;

-- -------------------------------------------------------------
-- sesion: logins/logouts (alimenta el tiempo activo del cuadre)
-- -------------------------------------------------------------
CREATE TABLE sesion (
  id         BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  usuario_id BIGINT UNSIGNED NOT NULL,
  login_at   DATETIME    NOT NULL DEFAULT (UTC_TIMESTAMP()),
  logout_at  DATETIME    NULL,
  ip_local   VARCHAR(45) NULL,
  PRIMARY KEY (id),
  KEY ix_sesion_usuario (usuario_id, login_at),
  CONSTRAINT fk_sesion_usuario FOREIGN KEY (usuario_id)
    REFERENCES usuario (id) ON DELETE RESTRICT
) ENGINE=InnoDB;

-- -------------------------------------------------------------
-- cliente: opcional en la venta (regla Yuber 2026-07-11);
-- cedula opcional porque en retail muchos clientes no se registran
-- -------------------------------------------------------------
CREATE TABLE cliente (
  id         BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  cedula     VARCHAR(20)  NULL,
  nombre     VARCHAR(150) NOT NULL,
  telefono   VARCHAR(20)  NULL,
  direccion  VARCHAR(250) NULL,
  notas      TEXT         NULL,
  created_at DATETIME     NOT NULL DEFAULT (UTC_TIMESTAMP()),
  updated_at DATETIME     NULL,
  deleted_at DATETIME     NULL,                  -- soft delete
  PRIMARY KEY (id),
  UNIQUE KEY uq_cliente_cedula (cedula)          -- múltiples NULL permitidos
) ENGINE=InnoDB;

-- -------------------------------------------------------------
-- producto: inventario con caducidad (semáforo calculado, no persistido)
-- -------------------------------------------------------------
CREATE TABLE producto (
  id              BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  codigo          VARCHAR(50)   NULL,            -- código de barras / interno
  nombre          VARCHAR(150)  NOT NULL,
  precio          DECIMAL(15,2) NOT NULL,         -- precio de VENTA (lo que se cobra)
  precio_costo    DECIMAL(15,2) NULL,             -- precio de COSTO ("a como llega"); NULL = no registrado
  cantidad        INT           NOT NULL DEFAULT 0,
  descripcion     TEXT          NULL,
  fecha_caducidad DATE          NULL,
  created_at      DATETIME      NOT NULL DEFAULT (UTC_TIMESTAMP()),
  updated_at      DATETIME      NULL,
  deleted_at      DATETIME      NULL,            -- soft delete
  PRIMARY KEY (id),
  UNIQUE KEY uq_producto_codigo (codigo),        -- múltiples NULL permitidos
  KEY ix_producto_nombre (nombre),
  KEY ix_producto_caducidad (fecha_caducidad)
) ENGINE=InnoDB;

-- -------------------------------------------------------------
-- factura: NUNCA se elimina, solo se anula (estado). Totales
-- persistidos + tasa de ITBIS aplicada (histórico consistente si
-- la tasa cambia en configuracion_negocio).
-- cliente_id NULL = venta sin cliente / consumidor final.
-- -------------------------------------------------------------
CREATE TABLE factura (
  id                BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  numero_factura    VARCHAR(30)   NOT NULL,
  cliente_id        BIGINT UNSIGNED NULL,
  usuario_id        BIGINT UNSIGNED NOT NULL,
  fecha_emision     DATETIME      NOT NULL,      -- UTC
  subtotal          DECIMAL(15,2) NOT NULL,
  itbis_tasa        DECIMAL(5,2)  NOT NULL,      -- 18.00 al día de hoy
  itbis             DECIMAL(15,2) NOT NULL,
  total             DECIMAL(15,2) NOT NULL,
  metodo_pago       ENUM('efectivo','tarjeta','transferencia','mixto') NOT NULL,
  efectivo_recibido DECIMAL(15,2) NULL,          -- solo efectivo/mixto
  cambio            DECIMAL(15,2) NULL,
  estado            ENUM('emitida','anulada') NOT NULL DEFAULT 'emitida',
  anulada_at        DATETIME      NULL,
  anulada_motivo    VARCHAR(250)  NULL,
  created_at        DATETIME      NOT NULL DEFAULT (UTC_TIMESTAMP()),
  PRIMARY KEY (id),
  UNIQUE KEY uq_factura_numero (numero_factura),
  KEY ix_factura_fecha (fecha_emision),
  KEY ix_factura_usuario (usuario_id, fecha_emision),
  CONSTRAINT fk_factura_cliente FOREIGN KEY (cliente_id)
    REFERENCES cliente (id) ON DELETE RESTRICT,
  CONSTRAINT fk_factura_usuario FOREIGN KEY (usuario_id)
    REFERENCES usuario (id) ON DELETE RESTRICT
) ENGINE=InnoDB;

-- -------------------------------------------------------------
-- detalle: líneas de factura (RESTRICT: las facturas no se borran)
-- -------------------------------------------------------------
CREATE TABLE detalle (
  id              BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  factura_id      BIGINT UNSIGNED NOT NULL,
  producto_id     BIGINT UNSIGNED NOT NULL,
  cantidad        INT           NOT NULL,
  precio_unitario DECIMAL(15,2) NOT NULL,        -- precio al momento de la venta
  subtotal        DECIMAL(15,2) NOT NULL,        -- cantidad * precio_unitario
  PRIMARY KEY (id),
  KEY ix_detalle_factura (factura_id),
  KEY ix_detalle_producto (producto_id),
  CONSTRAINT fk_detalle_factura FOREIGN KEY (factura_id)
    REFERENCES factura (id) ON DELETE RESTRICT,
  CONSTRAINT fk_detalle_producto FOREIGN KEY (producto_id)
    REFERENCES producto (id) ON DELETE RESTRICT
) ENGINE=InnoDB;

-- -------------------------------------------------------------
-- cuadre_caja: cierre por usuario y día de negocio; inmutable tras crearse
-- -------------------------------------------------------------
CREATE TABLE cuadre_caja (
  id                     BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  usuario_id             BIGINT UNSIGNED NOT NULL,
  fecha                  DATE          NOT NULL,  -- día de negocio (UTC-4)
  total_facturas         INT           NOT NULL,
  total_vendido          DECIMAL(15,2) NOT NULL,
  tiempo_activo_segundos INT           NOT NULL DEFAULT 0,
  created_at             DATETIME      NOT NULL DEFAULT (UTC_TIMESTAMP()),
  PRIMARY KEY (id),
  UNIQUE KEY uq_cuadre_usuario_fecha (usuario_id, fecha),
  CONSTRAINT fk_cuadre_usuario FOREIGN KEY (usuario_id)
    REFERENCES usuario (id) ON DELETE RESTRICT
) ENGINE=InnoDB;

-- -------------------------------------------------------------
-- auditoria: toda mutación queda registrada (patrón PrestControl)
-- -------------------------------------------------------------
CREATE TABLE auditoria (
  id          BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  usuario_id  BIGINT UNSIGNED NOT NULL,
  entidad     VARCHAR(50)  NOT NULL,  -- 'cliente','producto','factura','usuario','configuracion',...
  entidad_id  BIGINT UNSIGNED NULL,
  accion      ENUM('crear','modificar','eliminar','consultar','login','logout','anular') NOT NULL,
  descripcion TEXT         NULL,
  ip_local    VARCHAR(45)  NULL,
  timestamp   DATETIME     NOT NULL DEFAULT (UTC_TIMESTAMP()),
  PRIMARY KEY (id),
  KEY ix_auditoria_entidad (entidad, entidad_id),
  KEY ix_auditoria_timestamp (timestamp),
  CONSTRAINT fk_auditoria_usuario FOREIGN KEY (usuario_id)
    REFERENCES usuario (id) ON DELETE RESTRICT
) ENGINE=InnoDB;

-- -------------------------------------------------------------
-- configuracion_negocio: UNA sola fila (id fijo = 1).
-- Datos compartidos del negocio; las preferencias por PC van en
-- ajustes.json (AjustesLocales), no aquí.
-- -------------------------------------------------------------
CREATE TABLE configuracion_negocio (
  id                       TINYINT UNSIGNED NOT NULL,
  nombre_negocio           VARCHAR(150)  NOT NULL DEFAULT 'Mi Negocio',
  rnc                      VARCHAR(20)   NULL,
  direccion                VARCHAR(250)  NULL,
  telefono                 VARCHAR(20)   NULL,
  email                    VARCHAR(150)  NULL,
  logo_ruta                VARCHAR(500)  NULL,
  itbis_activo             TINYINT(1)    NOT NULL DEFAULT 1,   -- OFF: sin ITBIS en venta/ticket
  itbis_tasa               DECIMAL(5,2)  NOT NULL DEFAULT 18.00,
  -- Comision del vendedor. Del NEGOCIO, no de la terminal: si el dueño fija 5%,
  -- ese 5% rige en las tres cajas. Mismo criterio que el ITBIS.
  comision_activa          TINYINT(1)    NOT NULL DEFAULT 0,
  comision_porcentaje      DECIMAL(5,2)  NOT NULL DEFAULT 0.00,
  -- Si la comision se imprime en la factura del cliente. Decision aparte de
  -- comision_activa: se puede calcular la comision para el cuadre sin
  -- enseñarsela al cliente, y quien quiera eso no deberia tener que elegir.
  comision_en_factura      TINYINT(1)    NOT NULL DEFAULT 0,
  redondeo                 ENUM('centavo','peso','arriba') NOT NULL DEFAULT 'centavo',
  moneda_simbolo           VARCHAR(10)   NOT NULL DEFAULT 'RD$',
  formato_miles            ENUM('coma','punto') NOT NULL DEFAULT 'coma',  -- 1,234.56 / 1.234,56
  factura_prefijo          VARCHAR(10)   NOT NULL DEFAULT 'F-',
  factura_siguiente        BIGINT UNSIGNED NOT NULL DEFAULT 1,  -- SELECT ... FOR UPDATE al emitir
  factura_formato          ENUM('simple','con_anio') NOT NULL DEFAULT 'simple',  -- F-0001 / F-2026-0001
  mostrar_cliente_en_venta TINYINT(1)    NOT NULL DEFAULT 1,   -- regla Yuber: OFF = solo código de compra
  updated_at               DATETIME      NULL,
  PRIMARY KEY (id),
  CONSTRAINT ck_config_unica CHECK (id = 1)
) ENGINE=InnoDB;

INSERT INTO configuracion_negocio (id) VALUES (1);

-- =============================================================
-- reporte_bug — historial de reportes al técnico (feature 2026-12-18).
-- Acumula lo que el cliente reporta desde Configuración ("Reportar al
-- Técnico") y lo que el programador envía desde su apartado oculto. El
-- programador lo ve completo ("historial de bugs de todo el software").
-- Inmutable: solo INSERT y SELECT. 'metadatos' guarda un snapshot JSON del
-- estado del software al momento del reporte (versión, SO, equipo, pantallas).
-- =============================================================
CREATE TABLE reporte_bug (
  id              BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  fecha_utc       DATETIME        NOT NULL DEFAULT (UTC_TIMESTAMP()),
  usuario_id      BIGINT UNSIGNED NULL,                 -- quién reportó (NULL si se borró el usuario)
  usuario_nombre  VARCHAR(120)    NOT NULL,             -- snapshot, sobrevive al borrado del usuario
  rol             VARCHAR(60)     NOT NULL,
  origen          ENUM('cliente','programador') NOT NULL DEFAULT 'cliente',
  pantalla        VARCHAR(80)     NOT NULL,             -- menú/pantalla elegido
  seccion         VARCHAR(120)    NOT NULL,             -- sección dentro de la pantalla
  descripcion     TEXT            NOT NULL,             -- lo que escribió el cliente
  app_version     VARCHAR(20)     NOT NULL,
  metadatos       MEDIUMTEXT      NULL,                 -- snapshot JSON de metadatos del software
  enviado         TINYINT(1)      NOT NULL DEFAULT 0,   -- 1 si el correo salió; 0 si cayó al fallback
  created_at      TIMESTAMP       NOT NULL DEFAULT CURRENT_TIMESTAMP,
  PRIMARY KEY (id),
  KEY ix_reporte_fecha (fecha_utc),
  CONSTRAINT fk_reporte_usuario FOREIGN KEY (usuario_id)
    REFERENCES usuario (id) ON DELETE SET NULL
) ENGINE=InnoDB;

-- =============================================================
-- TRIGGERS: sincronizar usuario_permiso con el rol (patrón POS-400)
-- Los overrides manuales se conservan solo mientras no cambie el rol.
-- =============================================================

DELIMITER $$

-- @bloque
CREATE TRIGGER trg_usuario_after_insert
AFTER INSERT ON usuario
FOR EACH ROW
BEGIN
  IF NEW.rol_id IS NOT NULL THEN
    INSERT IGNORE INTO usuario_permiso (usuario_id, permiso_id)
    SELECT NEW.id, rp.permiso_id
    FROM rol_permiso rp
    WHERE rp.rol_id = NEW.rol_id;
  END IF;
END$$

-- @bloque
CREATE TRIGGER trg_usuario_after_update
AFTER UPDATE ON usuario
FOR EACH ROW
BEGIN
  IF (OLD.rol_id IS NULL AND NEW.rol_id IS NOT NULL)
     OR (OLD.rol_id IS NOT NULL AND NEW.rol_id IS NULL)
     OR (OLD.rol_id <> NEW.rol_id) THEN
    DELETE FROM usuario_permiso WHERE usuario_id = NEW.id;
    IF NEW.rol_id IS NOT NULL THEN
      INSERT IGNORE INTO usuario_permiso (usuario_id, permiso_id)
      SELECT NEW.id, rp.permiso_id
      FROM rol_permiso rp
      WHERE rp.rol_id = NEW.rol_id;
    END IF;
  END IF;
END$$

DELIMITER ;
