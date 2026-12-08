---
lang: es
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Reenviar la telemetría de Forza a SimHub

## Mantener SimHub funcionando también

Como Forza solo envía a un sitio, apuntarlo al plugin hace que la telemetría deje de llegar a SimHub. Dashboards, bass shakers de ShakeIt, todo lo que SimHub mueve con la telemetría de Forza se queda en silencio.

El reenvío es lo que lo recupera. El plugin retransmite cada paquete que recibe directamente a SimHub, así que acabas con la señal directa **y** con todo lo que SimHub hacía antes.

Hay una cosa que no es una copia exacta. Forza deja en blanco sus paquetes durante las repeticiones, los rebobinados y los cambios rápidos de menú, y SimHub lo interpreta como que el juego se ha desconectado: los dashboards se reinician y ShakeIt se reconstruye a mitad de sesión. Así que, en los huecos de menos de quince segundos, el plugin mantiene en la copia reenviada los últimos datos conocidos del auto y del motor, y SimHub sigue como si nada.

1. En SimHub, haz clic en **Home** arriba en la barra lateral izquierda. Debería mostrar Forza como juego activo; si no, haz clic en **Change game**. Abre **Game config** y apunta el puerto UDP que muestra, a menudo `8000`. Solo léelo, no cambies nada.
2. Marca **Reenviar también a SimHub** en los ajustes de telemetría UDP del plugin, pon el host de reenvío en `127.0.0.1` y el puerto de reenvío en ese número.
3. Conduce un momento y mira la línea **Reenviados**. En cuanto cuente paquetes, los dashboards y shakers de SimHub vuelven.

Deja el reenvío desactivado si no usas SimHub para nada en Forza.
