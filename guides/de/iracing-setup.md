---
lang: de
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# iRacing

Damit werden die Effekte, Drehzahllichter und der Lenkradbildschirm des Plugins in iRacing eingeschaltet. Die Kraft bleibt die von iRacing: Die Sim berechnet sie weiter, und das Plugin liefert sie an das Lenkrad.

Bis das eingerichtet ist, bleibt das Plugin in iRacing auf **Nur Lightsync** und lässt die Sim in Ruhe. Bei einem Lenkrad, dessen Lichter ein Muster annehmen, stellt es dieses Muster trotzdem passend zum Fahrzeug ein, in dem du sitzt. Vier Schritte, einmalig:

1. Öffne bei geschlossenem iRacing `Documents\iRacing\app.ini` und setze `loadTrueForceAPI=0`.
2. Starte iRacing und schalte sein Force Feedback in den Optionen **aus**. Lass den Stärkewert, wo er ist: Das Plugin liest diese Zahl und skaliert die Kräfte der Sim damit, also gibt dir eine 0 dort ein totes Lenkrad.
3. Setze den Modus oben im Fenster auf **Normal**.
4. Setze im Tab FFB das Häkchen bei **Force Feedback für iRacing übernehmen**. ([Was es tut](force-handover.md).)

Bleibt das Lenkrad danach still, ist einer der beiden iRacing-Schalter (Schritt 1 und 2) noch an.

Derselbe Tab bietet für iRacing auch einen Soft Lock am Lenkanschlag des Fahrzeugs und eine Dämpfung von Randsteinstößen, beide standardmäßig an, jeweils mit eigener Stärke.

## MAIRA gleichzeitig nutzen

MAIRA und TF4ALL gleichzeitig laufen zu lassen, wird nicht unterstützt. Schließe MAIRA und setze den Modus auf **Normal**, wenn du bereit bist.

Damit beide zusammenarbeiten, braucht es Änderungen auf der Seite von MAIRA. Wir haben sie dem Autor von MAIRA angeboten und warten auf eine Antwort.
