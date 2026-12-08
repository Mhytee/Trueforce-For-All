---
lang: es
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# El puente TF4ALL CSP

El puente TF4ALL CSP es un pequeño script que se ejecuta dentro de Assetto Corsa y entrega directamente al plugin el force feedback del juego. [Instalarlo](assetto-corsa-setup.md) lleva un clic.

## Por qué hace falta un script

Assetto Corsa no publica su fuerza de dirección final en ningún sitio que el plugin pueda leer. Custom Shaders Patch tiene un lugar donde ese número existe: la ranura de posprocesado del FFB, que CSP ofrece a los scripts que quieren dar forma a la fuerza de camino al volante.

El puente se coloca en esa ranura. No da forma a nada. Lee la fuerza en el momento en que el juego ha terminado con ella y se la entrega al plugin.

## Qué consigues

- **El volante se siente exactamente como lo ajustaste.** La fuerza que entrega el puente es la final, después de tu ganancia en el juego y de cada ajuste de FFB de CSP, así que tu ajuste llega intacto.
- **Los cambios de la OLED dinámica y de los patrones de LED dejan de costar fuerza.** Con el plugin llevando la fuerza, el FFB del volante no se corta cuando escribimos en los LED o en la OLED dinámica. [Por qué](force-and-lights.md).
- **Tus luces coinciden con el auto.** El puente también lee de los archivos del auto los datos de sus luces de cambio: las vueltas a las que se enciende cada luz, los colores que usa y lo rápido que parpadea en la línea roja.

## Lo que no hace

No cambia los ajustes de force feedback de tu juego, ni en el juego ni en CSP, y quitarlo deja Assetto Corsa exactamente como estaba.

## Mantenerlo al día

El plugin trae el script y actualiza solo una copia instalada. La primera vez que entres en Assetto Corsa después de una actualización del puente CSP, Assetto Corsa necesita un reinicio, porque CSP solo lee sus scripts al arrancar.
