---
lang: de
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Forza-Telemetrie an SimHub weiterleiten

## SimHub ebenfalls am Laufen halten

Weil Forza nur an einen Ort sendet, kommt die Telemetrie nicht mehr bei SimHub an, sobald du Forza auf das Plugin richtest. Dashboards, ShakeIt-Bass-Shaker, alles, was SimHub aus der Forza-Telemetrie antreibt, verstummt.

Die Weiterleitung gibt das zurück. Das Plugin reicht jedes empfangene Paket direkt an SimHub weiter, sodass du den direkten Feed **und** alles hast, was SimHub vorher getan hat.

Eine Sache ist keine reine Kopie. Forza leert seine Pakete während Wiederholungen, Rückspulen und kurzen Menüwechseln, und SimHub liest das als Verbindungsabbruch des Spiels: Dashboards werden zurückgesetzt und ShakeIt baut sich mitten in der Sitzung neu auf. Deshalb hält das Plugin bei Lücken unter fünfzehn Sekunden die zuletzt bekannten Fahrzeug- und Motordaten in der weitergeleiteten Kopie fest, und SimHub macht weiter, als wäre nichts passiert.

1. Klicke in SimHub oben in der linken Seitenleiste auf **Home**. Dort sollte Forza als aktives Spiel stehen; falls nicht, klicke auf **Change game**. Öffne **Game config** und notiere den angezeigten UDP-Port, oft `8000`. Nur ablesen, nichts ändern.
2. Setze das Häkchen bei **Zusätzlich an SimHub weiterleiten** in den UDP-Telemetrie-Einstellungen des Plugins, setze den Weiterleitungs-Host auf `127.0.0.1` und den Weiterleitungs-Port auf diese Zahl.
3. Fahr einen Moment und beobachte die Zeile **Weitergeleitet**. Sobald sie Pakete zählt, sind die Dashboards und Shaker von SimHub zurück.

Lass die Weiterleitung aus, wenn du SimHub in Forza für nichts nutzt.
