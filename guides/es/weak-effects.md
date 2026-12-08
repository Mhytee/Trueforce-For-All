---
lang: es
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Los efectos se sienten flojos

El dial del volante deja de hacer nada mientras el plugin maneja Trueforce. En cuanto tomamos ese flujo, el escalado de intensidad propio del volante queda fuera del circuito, así que subirlo no cambia nada y bajarlo tampoco.

Toda la intensidad se ajusta en el plugin, y se puede asignar a cualquier control para no tener que abrir nunca el panel para eso: mira [lo que puedes asignar](bindings.md).

En el propio panel:

- Primero la **Ganancia general**, porque sube todo a la vez.
- Luego la **ganancia de cada efecto** que quieras más fuerte.

El G923 es de engranajes y por naturaleza más silencioso que el G PRO y el RS50, así que suele pedir más ganancia que ellos.

Si sigue sintiéndose plano con la Ganancia general alta, puede que el problema no sea la ganancia: mira [Force feedback: flojo, débil o mudo](ffb-not-working.md) para el caso en que la fuerza del propio juego falta en vez de ser floja.
