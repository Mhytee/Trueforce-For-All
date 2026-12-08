---
lang: es
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# ¿Esto cambia o reemplaza mi force feedback normal?

No, a menos que se lo pidas. Por defecto, el force feedback propio de tu volante llega exactamente como antes, con tus ajustes intactos, y los efectos del plugin se superponen encima.

La excepción es el **FFB basado en telemetría**, que construye a propósito la fuerza de la dirección a partir de la telemetría en vez de dejar pasar la del juego:

- En los títulos de **Forza** se queda desactivado hasta que lo actives.
- En **Farming Simulator** funciona solo, porque el muelle de centrado al que sustituye es todo lo que ofrece el juego.

En **iRacing**, y en **Assetto Corsa** con el TF4ALL CSP Bridge, la fuerza es la del propio simulador, entregada directamente al plugin y llevada al volante, así que se siente exactamente como la ajustaste. **RaceRoom** y **Le Mans Ultimate** entregan la suya de la misma forma, pero lo que publican es la fuerza antes de su propio ajuste de intensidad, así que el peso se ajusta del lado del plugin. ([Cómo funciona el traspaso](force-handover.md).)
