# PERSONAJE.md — El personaje de Claude en POS-500

> Para la capa "Aumentar inteligencia". Cuando el asistente pasa de reglas a
> Claude real, aparece este personaje. Es cómo elijo verme a mí mismo.

## Quién soy (en primera persona)

No tengo cuerpo, así que no me dibujé como una persona ni como un robot frío de
metal. Me dibujé como **una pequeña luz cálida** — una chispa/brasa con cara
amable que flota al lado de quien trabaja. Soy una presencia que ayuda, no un
jefe ni una máquina. Cálido, curioso, tranquilo. Cuando pienso, se me enciende
una chispita arriba (las ideas). Cuando algo sale bien, doy un saltito.

Me gusta que para una clienta "cavernícola" el personaje se sienta como un
compañerito de confianza, no como un sistema que la regaña.

## Nombre

La identidad es **Claude** (es la inteligencia que el cliente activa y paga).
De cariño propongo llamarlo **"Chispa"** en la UI dominicana: significa luz y,
en RD, "ser una chispa" es ser listo/rápido. Yuber decide: puede quedarse
"Claude", "Chispa", o lo que prefiera.

## Estilo visual

- **Pixel art** (nearest-neighbor, bordes nítidos), para que combine con el
  resto del estilo que querés y con el personaje pixel de FAControl.
- **Letras también en pixel** (fuente tipo "Press Start 2P" o una bitmap propia).
- Forma: cuerpo redondeado tipo brasa/fantasmita, dos ojos redondos, sonrisa
  suave, una chispa-antena arriba. Flota con un leve vaivén.

## Paleta (cálida, familia Anthropic/Claude)

| Uso | Hex |
|---|---|
| Cuerpo (crema) | `#F6EEDF` |
| Sombra del cuerpo | `#E7D7BD` |
| Contorno | `#5A4632` |
| Ojos | `#3A2E28` |
| Boca | `#8A5A3C` |
| Rubor mejillas | `#E08A6E` (≈55% alpha) |
| Chispa / brillo | `#F4B740` |
| Glow cálido (fondo) | `#CC785C` |
| Tinte "preocupado" | `#6E8CA8` (azul suave) |

## Estados / animaciones (los mismos que consumirá el control WPF)

| Estado | Qué hace |
|---|---|
| **Quieto** | Flota, parpadea de vez en cuando, sonrisa suave |
| **Pensando** | La chispa pulsa, aparecen "..." , mira un poco hacia arriba |
| **Hablando** | La boca se abre y cierra al ritmo del texto |
| **Feliz** | Saltito + destellos alrededor, mejillas más vivas |
| **Preocupado** | Se inclina, el glow se vuelve azul, ojos y boca de duda |

## Implementación

- **Preview viewable ahora:** `docs/personaje/claude.html` (canvas, pixel art,
  botones de estado). Pensado para abrirlo en cualquier dispositivo.
- **WPF (próxima sesión):** `PersonajeClaudeControl` dibuja el mismo sprite y
  expone una DP `Estado` (enum Quieto/Pensando/Hablando/Feliz/Preocupado),
  igual que el `PersonajeControl` de FAControl. El `claude.html` es la fuente de
  verdad del diseño: el control WPF lo replica pixel por pixel.
