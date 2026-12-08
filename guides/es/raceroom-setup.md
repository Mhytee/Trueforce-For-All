---
lang: es
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# RaceRoom

RaceRoom publica en su telemetría la fuerza de dirección que calcula. Con esto activado, el plugin lee esa fuerza y la lleva él mismo al volante, con sus efectos encima, y tus luces de RPM y la pantalla del volante dejan de interrumpirla.

Dos pasos:

1. En RaceRoom, desactiva el force feedback. El deslizador de intensidad no importa.
2. En la pestaña FFB, marca **Tomar el control del force feedback de RaceRoom**. ([Qué hace](force-handover.md).)

El paso 1 es también lo que libera las luces de RPM y la pantalla: con su force feedback desactivado, RaceRoom deja de mover las luces del volante.

Arranca SimHub antes que RaceRoom. Si las luces o la pantalla no hacen nada, esa suele ser la causa.

## Acertar con la intensidad

Da un par de vueltas limpias. Cuando el botón **Aplicar** junto a **Máximo del auto** en la pestaña FFB muestre un número, púlsalo. Cada auto guarda su propio número. Baja un poco **Máximo del auto** para más peso y súbelo para menos.

Para cambiarlo sin abrir el panel, asigna **Fuerza automática** y **Subir la fuerza máxima** y **Bajar la fuerza máxima** a cualquier control en la pestaña Controles. ([Lo que puedes asignar](bindings.md).)

## Con el volante parado

Esta vía pierde la resistencia de RaceRoom con el auto parado, así que el plugin añade la suya: firme parado, desaparece al ganar velocidad. Ajústala en **Fricción en parado** en la pestaña FFB, y marca ahí **Resorte en parado** si también quieres un tirón hacia el centro.

## Si el volante tira hacia el lado equivocado

La opción **Invert FFB** de RaceRoom invierte la fuerza que lee el plugin. Déjala activada. Si el volante tira hacia dentro de las curvas en vez de centrarse, esa es la causa.

## Volver atrás

Desmarca la casilla y vuelve a activar el force feedback de RaceRoom. RaceRoom vuelve a la captura USB, como antes.
