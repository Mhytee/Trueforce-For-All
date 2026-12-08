---
lang: es
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Datos del auto

Los datos del auto son lo que es cierto sobre el auto que conduces: su nombre, la disposición de su motor, dónde empieza su línea roja. Pertenecen al auto y no a un preset, y están en la parte de arriba del plugin.

Tres cosas los leen. El **Pulso del motor** construye su orden de encendido a partir de la disposición, el **Zumbido de línea roja** salta al entrar en la línea roja y tus **Luces de RPM** se encienden hasta ella.

## De dónde salen los números

Algunos juegos le dicen al plugin estos detalles por sí mismos. Para los que no, el plugin lleva su propia lista de autos. Lo que siga faltando puede venir de lo que otras personas han rellenado, y si nada tiene respuesta, el plugin lo calcula a partir de las vueltas que ve usar al auto.

La línea junto a un valor dice de dónde ha salido: del juego, de la comunidad o de una estimación. Un valor que fijas tú no lleva etiqueta, porque ya lo sabes.

## Qué puedes fijar

- **Nombre del auto.** Para autos que el juego nombra mal o no nombra.
- **Motor.** La disposición, desde un monocilíndrico hasta un rotativo de cuatro rotores. Automático elige lo habitual para ese número de cilindros.
- **Línea roja.** Donde el cuentarrevoluciones se pone rojo y cambiarías de marcha. **Fijar** la guarda.
- **Líneas rojas por marcha.** Para autos que quieren el aviso de cambio en otro punto en ciertas marchas. El editor aparece cuando el plugin está en **Avanzado**, con el interruptor en la parte de arriba de la pestaña **Efectos** ([cómo funciona](tuning-effects.md)), y un auto que ya tiene valores por marcha guardados lo muestra también en Sencillo.

Conduce el auto un momento primero. El plugin identifica el motor a partir de la telemetría y asocia tu respuesta a ese motor, así que un auto que viene en varias versiones conserva sus propios datos para cada una.

## Rellenarlos ayuda a todos

Fijar un valor lo ofrece a la comunidad, y la próxima persona que conduzca ese auto lo recibe sin hacer el trabajo. De ahí salieron las respuestas de la comunidad desde el principio. Con las funciones de comunidad desactivadas, se queda en tu PC.
