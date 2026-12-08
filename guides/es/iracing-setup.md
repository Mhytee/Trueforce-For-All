---
lang: es
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# iRacing

Esto activa los efectos del plugin, las luces de RPM y la pantalla del volante en iRacing. La fuerza sigue siendo la de iRacing: el simulador la sigue calculando y el plugin la entrega al volante.

Hasta que lo configures, el plugin se queda en **Solo Lightsync** en iRacing y no toca el simulador. En un volante cuyas luces aceptan un patrón, sí pone ese patrón a juego con el auto en el que vas. Cuatro pasos, una sola vez:

1. Con iRacing cerrado, abre `Documents\iRacing\app.ini` y pon `loadTrueForceAPI=0`.
2. Arranca iRacing y pon su force feedback en **desactivado** en las opciones. Deja su número de intensidad donde está: el plugin lee ese número y escala con él las fuerzas del simulador, así que un 0 ahí te deja con el volante muerto.
3. Pon el modo de la parte de arriba del panel en **Normal**.
4. En la pestaña FFB, marca **Tomar el control del force feedback de iRacing**. ([Qué hace](force-handover.md).)

Si el volante se queda callado después, uno de los dos interruptores de iRacing (pasos 1 y 2) sigue activado.

La misma pestaña incluye también para iRacing un tope suave en el límite de giro del auto y la suavización de los golpes en los pianos, los dos activados por defecto, cada uno con su propia intensidad.

## Usar MAIRA

Usar MAIRA y TF4ALL a la vez no está soportado. Cierra MAIRA y luego pon el modo en **Normal** cuando estés listo.

Para que los dos funcionen juntos hacen falta cambios del lado de MAIRA. Se los hemos ofrecido a su autor y estamos esperando respuesta.
