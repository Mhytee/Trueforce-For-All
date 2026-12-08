---
lang: de
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Ist das mit Anti-Cheat sicher?

Ja. Bei jeder Sim, die TF4ALL unterstützt, läuft das Plugin vollständig außerhalb des Spiels. Es injiziert **nie** Code, liest oder schreibt keinen Spielspeicher und hängt sich in keiner Weise in das Spiel ein.

Was es stattdessen tut:

- Es spricht über USB mit deinem Lenkrad.
- Es liest Telemetrie, die das Spiel ohnehin sendet, über SimHub, Shared Memory oder UDP.
- Es nimmt den Spielton über das eigene Loopback von Windows auf.

Das eigene Trueforce eines Spiels abzuschalten, falls du das willst, geschieht durch das Bearbeiten einer Konfigurationsdatei oder das Umlegen einer Einstellung vor dem Start. Nie durch einen Eingriff in das laufende Spiel.

Die Assetto-Corsa-Bridge ist ein Skript für den Custom Shaders Patch, das CSP genauso lädt wie seine eigenen FFB-Anpassungen. Das Plugin berührt den Spielprozess nie, und Assetto Corsa hat kein Anti-Cheat.

Der Telemetrie-Mod für Farming Simulator funktioniert genauso: ein normaler Mod, den du in der eigenen Modliste des Spiels anhakst und der Physikdaten sendet, die das Spiel sonst nicht veröffentlicht. Keins von beiden wird vom Plugin injiziert: Das Spiel lädt den Mod aus seiner Modliste, CSP lädt das Skript, und nichts greift in einen laufenden Prozess.
