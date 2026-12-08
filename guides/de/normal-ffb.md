---
lang: de
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Ändert oder ersetzt das mein normales Force Feedback?

Nicht, solange du es nicht willst. Standardmäßig kommt das eigene Force Feedback deines Lenkrads genau so durch wie vorher, mit deinen Einstellungen, und die Effekte des Plugins werden darübergelegt.

Die Ausnahme ist **Telemetriebasiertes FFB**, das die Lenkkraft bewusst aus der Telemetrie aufbaut, statt die des Spiels durchzureichen:

- In den **Forza**-Titeln bleibt es aus, bis du es einschaltest.
- In **Farming Simulator** läuft es von selbst, weil die Zentrierfeder, die es ersetzt, alles ist, was das Spiel bietet.

In **iRacing** und in **Assetto Corsa** mit der TF4ALL CSP Bridge ist die Kraft die der Sim selbst, direkt an das Plugin übergeben und zum Lenkrad getragen, sodass sie sich genau so anfühlt, wie du sie abgestimmt hast. **RaceRoom** und **Le Mans Ultimate** übergeben ihre auf dieselbe Weise, aber was sie veröffentlichen, ist die Kraft vor ihrer eigenen Stärkeeinstellung, daher wird das Gewicht auf der Seite des Plugins eingestellt. ([Wie die Übergabe funktioniert](force-handover.md).)
