---
lang: de
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Kraftübergabe

Manche Sims veröffentlichen die Lenkkraft, die sie berechnen. Wo sie das tun, liest das Plugin diese Kraft und bringt sie über Trueforce zum Lenkrad, statt sie von der USB-Verbindung abzunehmen. Das Gefühl bleibt das der Sim, mit den Effekten des Plugins obendrauf.

Das ist das Gegenteil von [Telemetriebasiertes FFB](telemetry-ffb.md), bei dem das Plugin die Lenkkraft selbst aufbaut. Beides liegt im Tab FFB, und der Tab passt seinen Wortlaut an das Spiel an, in dem du gerade bist.

## Wo es funktioniert

- **iRacing**, das sein Lenkmoment weiter veröffentlicht, selbst wenn sein eigenes Force Feedback abgeschaltet ist. [Einrichtung](iracing-setup.md).
- **RaceRoom**, das seine Lenkkraft in der Telemetrie veröffentlicht. [Einrichtung](raceroom-setup.md).
- **Le Mans Ultimate**, das das Drehmoment seiner Lenksäule im Shared Memory veröffentlicht. [Einrichtung](lmu-setup.md).
- **Assetto Corsa**, über [die TF4ALL CSP Bridge](csp-bridge.md), die die fertige Kraft des Spiels nach deiner Verstärkung im Spiel und jeder CSP-Anpassung übergibt. [Einrichtung](assetto-corsa-setup.md).

## Warum übergeben

So können wir die anderen Bereiche des Lenkrads steuern. Die Drehzahllichter und das Dynamic OLED teilen sich eine Leitung mit der Kraft des Spiels, sodass ihre normale Nutzung die Kraft unterbricht. Trägt das Plugin die Kraft, gibt es nichts zu unterbrechen. [Warum](force-and-lights.md).

## Die Einrichtung ist je nach Sim anders und lässt sich nicht übertragen

Setze in iRacing seine Stärke **nicht** auf 0: Das Plugin liest diese Zahl, und eine 0 hinterlässt dir ein totes Lenkrad. Schalte sein Force Feedback ab und lass die Zahl in Ruhe.

Schalte in RaceRoom das Force Feedback ab. Sein Intensitätsregler kann bleiben, wo er ist.

Setze in Le Mans Ultimate Vendor Specific Force Feedback auf Off und lass die Stärke, wo sie ist.

Folge der eigenen Einrichtungsanleitung der jeweiligen Sim, statt Einstellungen einer anderen zu übernehmen.
