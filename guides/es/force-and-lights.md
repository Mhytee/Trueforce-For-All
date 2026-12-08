---
lang: es
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Dónde funcionan tus luces de RPM y tu pantalla

Las luces de RPM y la pantalla de tu volante funcionan en unos juegos y en otros no, y a veces el plugin no las toca en absoluto. Esto es lo que lo decide.

## Compartir el volante con el juego

Tu volante escucha en dos sitios. El force feedback, la barra de luces y la pantalla llegan todos por una misma conexión. Trueforce llega por la suya.

Cuando hay un valor de fuerza en la conexión de Trueforce, el volante lo prefiere e ignora cualquier fuerza que llegue por el otro canal. El juego sigue enviando su propio FFB y el volante lo sigue recibiendo, solo que lo ignora en favor de la señal de Trueforce.

Ese es todo el truco. El plugin lee lo que envía el juego, lo integra en Trueforce, añade sus propios efectos encima y nunca tiene que pelearse con el juego por el volante.

Este método funciona en todos los juegos, siempre que no envíen ellos mismos señal de Trueforce.

## Por qué las luces son la parte difícil

El volante sigue recibiendo la fuerza del juego, aunque la ignore. Si enviamos una orden de luces o de pantalla mientras al volante le llega fuerza, el force feedback se corta durante un segundo y medio, más o menos.

Que Trueforce sea la fuerza preferida no ayuda aquí. Lo que importa es si la fuerza del juego sigue llegando o no.

Así que la pregunta no es si nuestra fuerza gana. Es si esa conexión está en silencio.

## Dónde funcionarán tus luces

Dos situaciones dejan esa conexión en silencio, y son las dos en las que el plugin maneja tus luces:

- **[FFB basado en telemetría](telemetry-ffb.md)**, donde el plugin construye la fuerza y el juego no envía ninguna.
- **[Traspaso de la fuerza](force-handover.md)**, donde el simulador entrega su fuerza al plugin en vez de al volante. iRacing, RaceRoom, Le Mans Ultimate y Assetto Corsa a través del puente CSP.

En cualquier otro caso el plugin deja tus luces como están en vez de costarte la sensación del auto. Poner un solo patrón es distinto: es una sola escritura y no un flujo constante, así que los colores de un auto pueden llegar igualmente en un juego cuyas luces de RPM siguen apagadas. Los patrones necesitan un volante cuya tira sea programable: el G PRO y el RS50 la tienen, la tira del G923 tiene un aspecto fijo.

## Lo que estamos explorando

Formas de llegar a las luces y a la pantalla sin pasar en absoluto por la conexión ocupada, como un controlador USB de enrutamiento propio y un dispositivo de volante intermediario. Todavía no hay nada listo para anunciar.
