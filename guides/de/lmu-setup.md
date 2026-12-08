---
lang: de
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Le Mans Ultimate

Le Mans Ultimate veröffentlicht das Lenkmoment, das es berechnet, in seinem Shared Memory. Ist das hier an, liest das Plugin dieses Moment und bringt es selbst zum Lenkrad, mit seinen Effekten obendrauf, und deine Drehzahllichter und der Bildschirm des Lenkrads unterbrechen es nicht mehr.

Drei Schritte:

1. Im Spiel, **Settings > Controls > Force Feedback**: Setze **Vendor Specific Force Feedback** auf Off. Das ist das spieleigene Trueforce, und das Plugin tritt auf Nur Lightsync zurück, solange es an ist. Stärke und Effekte des Force Feedback können bleiben, wie sie sind.
2. **Settings > Wheel and Pedals > Calibration**: Schalte **Use LEDs** aus, damit das Spiel die Lichter des Lenkrads nicht mehr steuert und die Drehzahllichter und der Bildschirm des Plugins es können.
3. Setze im Tab FFB das Häkchen bei **Force Feedback für Le Mans Ultimate übernehmen**. ([Was es tut](force-handover.md).)

Starte SimHub vor dem Spiel. Wenn die Lichter oder der Bildschirm nichts tun, ist das die übliche Ursache.

SimHub muss das Spiel auslesen: Auf der Seite Games von SimHub muss Le Mans Ultimate als konfiguriert erscheinen. SimHub liest es über ein Plugin, das es in das Spiel installiert, und ohne das hält das Plugin das Lenkrad freigegeben, wie bei einer Pause.

## Die Stärke richtig einstellen

Fahr ein paar saubere Runden. Sobald die Schaltfläche **Auto** neben **Spitzenkraft des Fahrzeugs** im Tab FFB eine Zahl zeigt, drück sie. Das ist die Spitze, die das Fahrzeug erreicht hat, in Nm, und jedes Fahrzeug behält seine eigene. Nimm sie zurück, damit sich das Fahrzeug schwerer anfühlt, hoch, damit es leichter wird.

Um das zu ändern, ohne das Fenster zu öffnen, lege **Auto-Kraft** sowie **Spitzenkraft rauf** und **Spitzenkraft runter** im Tab Steuerung auf ein beliebiges Bedienelement. ([Was du belegen kannst](bindings.md).)

## Soft Lock

Das Spiel meldet die Drehung des Lenkrads nicht, also misst das Plugin in jedem Fahrzeug während der ersten Sekunden gleichmäßiger Kurvenfahrt, wo der Lenkanschlag des Fahrzeugs auf dem Weg des Lenkrads liegt. Bis sich das eingependelt hat, dreht das Lenkrad frei über den Anschlag hinaus.

## Ein stehendes Lenkrad

Dieser Weg verliert den Parkwiderstand des Spiels, also fügt das Plugin seinen eigenen hinzu: fest im Stand, verschwunden, sobald du Fahrt aufnimmst. Stimme ihn unter **Standreibung** im Tab FFB ab, und setze dort das Häkchen bei **Standfeder**, wenn du auch einen Zug zur Mitte willst.

## Zurück zum alten Zustand

Entferne das Häkchen. Mit weiterhin abgeschaltetem Vendor Specific Force Feedback kehrt Le Mans Ultimate wie zuvor zur USB-Aufnahme zurück.
