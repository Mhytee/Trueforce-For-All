---
lang: de
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Spiele mit eigenem Trueforce

Einige Spiele bringen Trueforce auf dem PC selbst mit. Dort startet das Plugin standardmäßig in **Nur Lightsync**, statt mit dem Spiel um denselben Kanal am Lenkrad zu kämpfen.

Du kannst vom Spiel übernehmen, wenn du das Gefühl lieber selbst abstimmen willst, statt hinzunehmen, was es fest vorgibt: Schalte das eigene Trueforce des Spiels ab und setze dann den Modus oben im Fenster auf **Normal**.

> [!WARNING]
> Ein Regler auf 0 ist nicht aus. Mehrere dieser Spiele halten die Trueforce-API selbst bei null aktiv. Das Plugin sieht diesen Stream in der USB-Aufnahme: Ist er noch da, wenn du **Normal** wählst, fällt das Plugin für die Sitzung auf Nur Lightsync zurück, statt daneben zu pfeifen, und die Statusanzeige sagt das. Nur ein echter Schalter oder eine Einstellung in der Konfiguration gibt das Lenkrad frei.

Wo es einen echten Ausschalter gibt:

- iRacing: `loadTrueForceAPI=0` in `app.ini` ([vollständige Einrichtung](iracing-setup.md))
- Dirt Rally 2.0: ein Trueforce-Schalter im Spiel
- GRID (2019): ein Trueforce-Schalter im Spiel
- Automobilista 2: die Steam-Startoption `disableTF`
- Le Mans Ultimate: **Vendor Specific Force Feedback** auf Off, unter Settings > Controls > Force Feedback ([vollständige Einrichtung](lmu-setup.md))

Assetto Corsa Competizione, EVO und Rally bieten einen Regler und keinen Ausschalter, den bisher jemand gefunden hat, daher hält sich das Plugin dort heraus. Das normale Assetto Corsa gehört gar nicht zu diesen Spielen: Es bringt kein Trueforce mit, also läuft das Plugin dort ganz normal und liest seine Telemetrie direkt.

Die vollständige Tabelle, einschließlich der Titel, die noch niemand getestet hat, steht in der [README auf GitHub](https://github.com/Mhytee/Trueforce-For-All#readme).
