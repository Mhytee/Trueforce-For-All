---
lang: es
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# ¿Hay que pagar por SimHub?

No. SimHub es gratuito, y el plugin funciona sin licencia.

Lo que cambia una licencia es la **frecuencia de la telemetría**. En los juegos que el plugin no lee directamente, los números llegan a través de SimHub, y sin licencia esa señal va a 10 Hz. Todos los efectos se construyen con esos números, así que a 10 Hz llegan en escalones visibles y la sensación sale tosca. Una licencia la sube a 60 Hz, que es un gran salto.

Assetto Corsa, los títulos de Forza y Farming Simulator pueden leerse directamente desde el plugin, a su propio ritmo, y ahí una licencia no cambia nada. Dos de ellos necesitan configurarse primero:

- Forza solo envía su telemetría cuando [Data Out está activado y apunta al plugin](forza-setup.md). Hasta entonces el plugin recurre a la señal de SimHub, con la frecuencia de la licencia y todo.
- Farming Simulator necesita tener instalado [el mod TF4ALL Enhanced Telemetry](farming-sim.md), por la misma razón.

Assetto Corsa no necesita nada para esto: se lee directamente en cuanto arranca el juego.

iRacing queda en medio. La fuerza de dirección que entrega llega al plugin desde el par que publica el propio simulador, así que el traspaso y los efectos que van encima funcionan en cualquier caso. El resto de sus números sigue llegando a través de SimHub, así que una licencia los sube exactamente igual que en cualquier otro sitio. Lo mismo pasa con RaceRoom y Le Mans Ultimate.
