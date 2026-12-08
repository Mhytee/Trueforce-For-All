---
lang: es
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Juegos con Trueforce nativo

Unos pocos juegos traen Trueforce de serie en PC. En ellos, el plugin se pone por defecto en **Solo Lightsync**, en vez de pelearse con el juego por el mismo canal del volante.

Puedes tomar el control si prefieres ajustar la sensación tú mismo en vez de aceptar lo que el juego deja fijo: apaga el Trueforce propio del juego y luego pon el modo de la parte de arriba del panel en **Normal**.

> [!WARNING]
> Un deslizador a 0 no es apagado. Varios de estos juegos mantienen viva la API de Trueforce incluso en cero. El plugin puede ver ese flujo en la captura USB: si sigue ahí cuando eliges **Normal**, el plugin vuelve a Solo Lightsync durante la sesión en vez de chirriar a su lado, y el panel de estado lo dice. Solo un interruptor de verdad o un ajuste de configuración libera el volante.

Donde existe un interruptor de apagado de verdad:

- iRacing: `loadTrueForceAPI=0` en `app.ini` ([configuración completa](iracing-setup.md))
- Dirt Rally 2.0: un interruptor de Trueforce en el juego
- GRID (2019): un interruptor de Trueforce en el juego
- Automobilista 2: la opción de lanzamiento de Steam `disableTF`
- Le Mans Ultimate: **Vendor Specific Force Feedback** en Off, en Settings > Controls > Force Feedback ([configuración completa](lmu-setup.md))

Assetto Corsa Competizione, EVO y Rally ofrecen un deslizador y ningún interruptor de apagado que alguien haya encontrado, así que el plugin se aparta en ellos. El Assetto Corsa normal no es uno de estos juegos: no trae Trueforce, así que el plugin funciona ahí con normalidad y lee su telemetría directamente.

La tabla completa, incluidos los títulos que nadie ha probado todavía, está en el [README de GitHub](https://github.com/Mhytee/Trueforce-For-All#readme).
