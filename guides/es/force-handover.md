---
lang: es
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Traspaso de la fuerza

Algunos simuladores publican la fuerza de dirección que calculan. Donde lo hacen, el plugin lee esa fuerza y la lleva al volante por Trueforce, en vez de capturarla de la conexión USB. La sensación sigue siendo la del propio simulador, con los efectos del plugin encima.

Es lo contrario del [FFB basado en telemetría](telemetry-ffb.md), en el que el plugin construye la fuerza de la dirección por su cuenta. Los dos están en la pestaña FFB, y la pestaña cambia su redacción según el juego en el que estés.

## Dónde funciona

- **iRacing**, que sigue publicando su par de dirección incluso con su propio force feedback desactivado. [Configuración](iracing-setup.md).
- **RaceRoom**, que publica su fuerza de dirección en la telemetría. [Configuración](raceroom-setup.md).
- **Le Mans Ultimate**, que publica el par de su columna de dirección en su memoria compartida. [Configuración](lmu-setup.md).
- **Assetto Corsa**, a través del [puente TF4ALL CSP](csp-bridge.md), que entrega la fuerza final del juego después de tu ganancia en el juego y de cada ajuste de CSP. [Configuración](assetto-corsa-setup.md).

## Por qué cederla

Nos permite controlar las otras partes del volante. Las luces de RPM y la OLED dinámica comparten un único canal con la fuerza del juego, así que usarlas normalmente la interrumpe. Con el plugin llevando la fuerza, no hay nada que interrumpir. [Por qué](force-and-lights.md).

## La configuración cambia según el simulador y no se traslada

En iRacing, **no** pongas su intensidad a 0: el plugin lee ese número y un 0 te deja con el volante muerto. Desactiva su force feedback y deja el número como está.

En RaceRoom, desactiva el force feedback. Su deslizador de intensidad puede quedarse donde está.

En Le Mans Ultimate, pon Vendor Specific Force Feedback en Off y deja la intensidad donde está.

Sigue la guía de configuración propia de ese simulador en vez de reutilizar los ajustes de otro.
