---
lang: es
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Le Mans Ultimate

Le Mans Ultimate publica en su memoria compartida el par de dirección que calcula. Con esto activado, el plugin lee ese par y lo lleva él mismo al volante, con sus efectos encima, y tus luces de RPM y la pantalla del volante dejan de interrumpirlo.

Tres pasos:

1. En el juego, **Settings > Controls > Force Feedback**: pon **Vendor Specific Force Feedback** en Off. Ese es el Trueforce del propio juego, y el plugin se aparta a Solo Lightsync mientras esté activado. La intensidad y los efectos del force feedback pueden quedarse como están.
2. **Settings > Wheel and Pedals > Calibration**: desactiva **Use LEDs**, para que el juego deje de mover las luces del volante y puedan hacerlo las luces de RPM y la pantalla del plugin.
3. En la pestaña FFB, marca **Tomar el control del force feedback de Le Mans Ultimate**. ([Qué hace](force-handover.md).)

Arranca SimHub antes que el juego. Si las luces o la pantalla no hacen nada, esa suele ser la causa.

SimHub tiene que estar leyendo el juego: en la página Games de SimHub, Le Mans Ultimate debe aparecer como configurado. SimHub lo lee mediante un plugin que instala en el juego, y sin eso el plugin mantiene el volante liberado, como en una pausa.

## Acertar con la intensidad

Da un par de vueltas limpias. Cuando el botón **Automático** junto a **Fuerza máxima del auto** en la pestaña FFB muestre un número, púlsalo. Es el pico que alcanzó el auto, en Nm, y cada auto guarda el suyo. Bájalo un poco para que el auto se sienta más pesado y súbelo para que se sienta más ligero.

Para cambiarlo sin abrir el panel, asigna **Fuerza automática** y **Subir la fuerza máxima** y **Bajar la fuerza máxima** a cualquier control en la pestaña Controles. ([Lo que puedes asignar](bindings.md).)

## Tope suave

El juego no informa de la rotación del volante, así que el plugin mide, en cada auto, dónde cae el tope de la dirección dentro del recorrido del volante durante los primeros segundos de curva estable. Hasta que eso se asienta, el volante gira libremente más allá del tope.

## Con el volante parado

Esta vía pierde la resistencia del juego con el auto parado, así que el plugin añade la suya: firme parado, desaparece al ganar velocidad. Ajústala en **Fricción en parado** en la pestaña FFB, y marca ahí **Resorte en parado** si también quieres un tirón hacia el centro.

## Volver atrás

Desmarca la casilla. Con Vendor Specific Force Feedback todavía en Off, Le Mans Ultimate vuelve a la captura USB, como antes.
