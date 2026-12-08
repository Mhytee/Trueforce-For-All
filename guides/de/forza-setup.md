---
lang: de
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Forza

Forza sendet seine Telemetrie **nur an einen Ort**. Damit das Plugin am besten arbeiten kann, muss dieser Ort das Plugin sein und nicht SimHub.

Direkt auf das Plugin gerichtet, liefert die Telemetrie feinere Fahrbahntextur, das Gefühl in der Luft und genug, damit [Telemetriebasiertes FFB](telemetry-ffb.md) laufen kann. Über SimHub funktioniert das Plugin trotzdem, nur mit weniger, woraus es bauen kann.

## Forza auf das Plugin richten

1. Öffne in Forza **Settings**, dann **HUD and Gameplay**, und suche **UDP Race Telemetry**.
2. Schalte **Data Out** auf ON.
3. Setze **DATA OUT IP ADDRESS** auf `127.0.0.1`.
4. Setze **DATA OUT IP PORT** auf denselben Wert wie das Feld **Port** in den UDP-Telemetrie-Einstellungen des Plugins im Tab Einstellungen. Es ist `5300`, sofern du es nicht geändert hast.

Sobald es funktioniert, beginnt die Zeile **Status** Pakete zu zählen. Bleibt sie bei null, öffne **Keine Pakete empfangen?** für die Lösungen der Reihe nach.
