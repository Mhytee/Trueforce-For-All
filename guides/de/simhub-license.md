---
lang: de
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Muss ich für SimHub bezahlen?

Nein. SimHub ist kostenlos, und das Plugin funktioniert ohne Lizenz.

Was eine Lizenz ändert, ist die **Telemetrierate**. Bei Spielen, die das Plugin nicht direkt liest, kommen die Zahlen über SimHub, und ohne Lizenz läuft dieser Feed mit 10 Hz. Jeder Effekt wird aus diesen Zahlen gebaut, also kommen sie bei 10 Hz in sichtbaren Stufen an, und das Gefühl wird grob. Eine Lizenz hebt ihn auf 60 Hz, ein großer Schritt nach vorn.

Assetto Corsa, die Forza-Titel und Farming Simulator kann das Plugin stattdessen direkt lesen, mit ihrer eigenen Rate, und dort macht eine Lizenz keinen Unterschied. Zwei davon müssen zuerst eingerichtet werden:

- Forza sendet seine Telemetrie erst, wenn [Data Out eingeschaltet und auf das Plugin gerichtet ist](forza-setup.md). Bis dahin fällt das Plugin auf den Feed von SimHub zurück, samt Lizenzrate.
- Farming Simulator braucht aus demselben Grund den installierten [Mod TF4ALL Enhanced Telemetry](farming-sim.md).

Assetto Corsa braucht dafür nichts: Es wird direkt gelesen, sobald das Spiel startet.

iRacing liegt dazwischen. Die Lenkkraft, die es übergibt, erreicht das Plugin aus dem eigenen veröffentlichten Moment der Sim, also funktionieren die Übergabe und die Effekte darauf in jedem Fall. Seine übrigen Zahlen kommen weiterhin über SimHub, also hebt eine Lizenz diese genauso an wie überall sonst. Dasselbe gilt für RaceRoom und Le Mans Ultimate.
