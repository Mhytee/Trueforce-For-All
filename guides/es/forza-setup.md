---
lang: es
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Forza

Forza envía su telemetría a **un solo sitio**. Para que el plugin haga su mejor trabajo, ese sitio tiene que ser el plugin y no SimHub.

Apuntada directamente al plugin, la telemetría trae una textura de la carretera más fina, la sensación en el aire y lo suficiente para que funcione el [FFB basado en telemetría](telemetry-ffb.md). A través de SimHub el plugin sigue funcionando, con menos material para construir.

## Apunta Forza al plugin

1. En Forza, abre **Settings**, luego **HUD and Gameplay**, y busca **UDP Race Telemetry**.
2. Pon **Data Out** en ON.
3. Pon **DATA OUT IP ADDRESS** en `127.0.0.1`.
4. Pon **DATA OUT IP PORT** igual que la casilla **Puerto** de los ajustes de telemetría UDP del plugin, en la pestaña Ajustes. Es `5300` salvo que la hayas cambiado.

Cuando funciona, la línea **Estado** empieza a contar paquetes. Si se queda en cero, abre **¿No llegan paquetes?** para ver las soluciones en orden.
