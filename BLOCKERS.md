# BLOCKERS — POS-500

> Decisiones pendientes que requieren respuesta de Yuber (o del cliente final).

## #1 — ¿Dónde cambia su contraseña un usuario no-Admin?
La spec original ponía "Cambio de contraseña" dentro de Configuración para todos los roles,
pero la regla nueva (2026-07-11) hace Configuración exclusiva de Admin.
Opciones: (a) menú de usuario en el shell (icono arriba a la derecha → "Cambiar mi contraseña"),
(b) que solo Admin resetee contraseñas desde Admin de Usuarios.
**Propuesta: (a)** — es lo habitual y no carga al Admin. Decidir a más tardar en Fase 6.

## #2 — Nombre definitivo del producto
"POS-500" es provisional según la spec. El .sln, namespaces e instalador usan POS500;
renombrar después es barato a nivel de UI (título, ticket) pero caro a nivel de namespaces.
Confirmar antes de la Fase 7 (empaquetado).
