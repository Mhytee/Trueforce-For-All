---
lang: es
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# ¿Por qué necesita USBPcap y eso es seguro?

USBPcap es un controlador de captura USB de código abierto, incluido en nuestro instalador.

El plugin lo usa para leer el tráfico de force feedback propio de tu volante en el bus USB, y así poder llevar esa fuerza al flujo de Trueforce. Eso es lo que mantiene vivo tu force feedback normal mientras el plugin maneja el volante. Sin él, el volante se queda flojo en el juego y solo quedan los efectos de Trueforce.

Algunos simuladores entregan su fuerza directamente al plugin y no necesitan captura para ello: iRacing, RaceRoom, Le Mans Ultimate y Assetto Corsa con el TF4ALL CSP Bridge.

La captura también vigila si aparece un segundo flujo de Trueforce en el volante, que es como el plugin sabe que debe apartarse para [el Trueforce propio de un juego](native-trueforce.md).

Lee el tráfico USB de este PC, y nada de lo que captura sale de la máquina. Normalmente escucha solo tu volante. En algunos volantes el plugin tiene que ampliar la captura a todo el controlador USB y separar él mismo el tráfico del volante. La línea de estado del paso de FFB dice **(whole-bus)** cuando lo ha hecho. USBPcap se usa mucho fuera de este proyecto, y puedes desinstalarlo por separado cuando quieras.

Si tu volante se ha quedado flojo en el juego, USBPcap suele ser el motivo: [Force feedback: flojo, débil o mudo](ffb-not-working.md) te guía paso a paso.
