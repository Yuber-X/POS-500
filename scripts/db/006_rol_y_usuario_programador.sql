-- =============================================================
-- POS-500 — Rol PROGRAMADOR + cuenta de respaldo del desarrollador
-- Script: 006_rol_y_usuario_programador.sql
-- Pedido de Yuber (2026-10-01): el cliente olvidó la contraseña del Admin y
-- POS-500 no tenía ninguna puerta de rescate. FAControl sí la tiene desde el
-- 2026-07-29 (sus scripts 017 y 020); esto es lo mismo, adaptado al modelo
-- simple de POS-500 (un rol por usuario, sin modos).
--
-- DISEÑO
--  * `Programador` es un rol más de la tabla `rol`, con TODOS los permisos del
--    catálogo — presentes y futuros (ver la nota del final).
--  * El blindaje NO vive en la base sino en UsuarioService: un Admin no ve, no
--    edita, no desactiva, no crea ni le restablece la contraseña a un
--    Programador. La base solo aporta el rol; la regla es de la aplicación.
--  * El wizard de primer arranque SIGUE apareciendo aunque esta cuenta exista:
--    UsuarioRepository.ExisteAlgunUsuarioAsync no cuenta a los Programadores.
--  * La contraseña va SOLO como hash BCrypt (cost 12, el mismo que usa la app).
--    En este archivo, en el repositorio y en el instalador no hay ninguna
--    contraseña en claro. El usuario y la contraseña están únicamente en
--    "Freelancer - Claude Save\docs\Done\POS500_CodigosYAccesos_*.md".
--
-- HASTA DÓNDE PROTEGE (sin adornos)
--  Es una puerta trasera con contraseña fija, igual en todas las instalaciones:
--   * quien conozca esa contraseña entra con autoridad total en CUALQUIER
--     POS-500, no solo en el de este cliente;
--   * el hash viaja en el instalador, así que se puede intentar romper offline
--     (BCrypt cost 12 lo hace lento, no imposible: la fuerza la da el largo).
--  Recomendación: después de instalar en cada cliente, entrar como Yu →
--  cambiar la contraseña y anotarla en el expediente de ese cliente.
--
-- Todo login de esta cuenta queda en `auditoria` y con Warning en el log de
-- Serilog, para poder ver cuándo se usó la puerta trasera.
--
-- MIGRACIÓN para bases que ya existen; las nuevas reciben lo mismo desde 002.
-- Idempotente: si el rol o la cuenta ya están, no se tocan (no le pisa la
-- contraseña a quien ya se la cambió).
-- =============================================================
SET NAMES utf8mb4;
USE pos500_db;

-- 1. El rol
INSERT INTO rol (nombre, descripcion)
SELECT 'Programador',
       'Autoridad total del sistema — reservado al desarrollador. Solo otro Programador puede verlo o modificarlo.'
FROM DUAL
WHERE NOT EXISTS (
  SELECT 1 FROM (SELECT id FROM rol WHERE nombre = 'Programador') AS existente
);

-- 2. Todos los permisos del catálogo para ese rol
INSERT IGNORE INTO rol_permiso (rol_id, permiso_id)
SELECT r.id, p.id
FROM rol r CROSS JOIN permiso p
WHERE r.nombre = 'Programador';

-- 3. La cuenta. El trigger trg_usuario_after_insert le copia los permisos del
--    rol, por eso este INSERT va DESPUÉS del punto 2.
INSERT INTO usuario (username, password_hash, nombre, apellido, rol_id, activo)
SELECT 'Yu',
       '$2a$12$3K8yYsrCRdgaMSOGpnx9Ue7kFEP9128V9dDrdN3hdDMkHQN5JsVyi',
       'Yuber', 'Santana',
       (SELECT id FROM rol WHERE nombre = 'Programador' LIMIT 1),
       1
FROM DUAL
WHERE EXISTS (SELECT 1 FROM rol WHERE nombre = 'Programador')
  AND NOT EXISTS (
    SELECT 1 FROM (SELECT id FROM usuario WHERE username = 'Yu') AS existente
  );

-- Verificación (informativa al correr el script a mano)
SELECT u.id, u.username, u.nombre, r.nombre AS rol, u.activo,
       (SELECT COUNT(*) FROM usuario_permiso up WHERE up.usuario_id = u.id) AS permisos
FROM usuario u
LEFT JOIN rol r ON r.id = u.rol_id
WHERE u.username = 'Yu';

-- NOTA: cuando se agregue un permiso nuevo al catálogo hay que volver a correr
-- el INSERT del punto 2 (es idempotente) o el Programador se quedaría sin ese
-- permiso. Igual que pasa con el rol Admin.
