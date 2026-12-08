---
lang: es
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# ¿Es seguro con los anti-cheat?

Sí. En todos los simuladores que admite TF4ALL, el plugin funciona completamente fuera del juego. **Nunca** inyecta código, lee ni escribe la memoria del juego, ni se engancha al juego de ninguna forma.

Lo que hace en su lugar:

- Habla con tu volante por USB.
- Lee la telemetría que el juego ya emite, a través de SimHub, memoria compartida o UDP.
- Captura el audio del juego con el propio loopback de Windows.

Apagar el Trueforce nativo de un juego, si decides hacerlo, se hace editando un archivo de configuración o cambiando un ajuste antes de arrancar. Nunca tocando el juego en marcha.

El puente de Assetto Corsa es un script de Custom Shaders Patch que CSP carga igual que sus propios ajustes de FFB. El plugin nunca toca el proceso del juego, y Assetto Corsa no tiene antitrampas.

El mod de telemetría de Farming Simulator funciona igual: un mod normal que marcas en la propia lista de mods del juego y que envía física que el juego no publica de otro modo. Ninguno de los dos lo inyecta el plugin: el juego carga el mod desde su lista de mods, CSP carga el script, y nada se mete en un proceso en marcha.
