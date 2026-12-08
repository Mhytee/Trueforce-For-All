---
lang: es
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Asignaciones

Casi todo lo que abrirías este panel para cambiar se puede poner en un control y cambiar mientras conduces. Las asignaciones están en la pestaña **Controles**.

Sirve cualquier cosa que SimHub pueda ver: un botón del volante, una caja de botones, una tecla, un mando, un Stream Deck. Haz clic en un campo de esa pestaña, pulsa el control que quieras y la asignación queda hecha. Las asignaciones las guarda SimHub y no tu preset, así que te siguen entre autos y juegos en vez de cambiar a tus espaldas.

## La intensidad, que el dial del volante ya no ajusta

El dial de Trueforce del volante deja de hacer nada mientras el plugin maneja el volante, así que **Subir la ganancia general** y **Bajar la ganancia general** son la forma de cambiar la intensidad una vez en marcha. ([Por qué el dial se queda mudo](weak-effects.md).)

**Paso por pulsación** fija cuánto la mueve cada pulsación. La ganancia general está limitada entre 0 y 2.

## Recorrer la biblioteca de luces

Tu volante guarda cinco patrones y la biblioteca tantos como quieras, así que **Patrón de luces siguiente** (y anterior) es lo que recorre el resto a mitad de sesión. Sin una asignación puedes cambiar de patrón igualmente, pero solo desde este panel, que no es donde estás cuando importa. ([La biblioteca y cómo los intercambia](light-patterns.md).)

## El resto de la lista

- **Subir / bajar el FFB basado en telemetría.** La intensidad de la fuerza que el plugin construye por su cuenta, en los juegos donde lo hace. ([Qué es eso](telemetry-ffb.md).)
- **Fuerza automática.** Ejecuta desde el aro la calibración de fuerza automática del juego actual: en iRacing y Le Mans Ultimate fija la fuerza máxima a partir del pico aprendido, en RaceRoom fija el máximo del auto a partir del pico que ha visto empujar a ese auto, y en Forza reinicia el aprendizaje de la intensidad automática para que la intensidad se vuelva a nivelar para el auto. Una pulsación, sin ir a los ajustes.
- **Pantalla OLED siguiente / anterior.** Recorre las páginas de la pantalla del volante.
- **Pestaña siguiente / anterior del dash.** Recorre las pestañas del dash del teléfono, para manejarlo desde un botón en vez de alargar la mano.
- **Subir / bajar la fuerza máxima.** La fuerza a fondo de escala en iRacing y Le Mans Ultimate: súbela si el volante recorta, bájala si el auto se siente flojo. En RaceRoom el mismo par mueve el máximo del auto, que funciona al revés, así que subir hace que el auto cargue más el volante y bajar lo aligera. ([configuración de iRacing](iracing-setup.md), [configuración de Le Mans Ultimate](lmu-setup.md), [configuración de RaceRoom](raceroom-setup.md).)

Todas ellas aparecen también en la lista Controls and events del propio SimHub, bajo Trueforce For All, si prefieres asignarlas desde ahí.
