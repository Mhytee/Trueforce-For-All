---
lang: de
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Wo deine Drehzahllichter und der Bildschirm funktionieren

Die Drehzahllichter und der Bildschirm deines Lenkrads funktionieren in manchen Spielen und in anderen nicht, und manchmal lässt das Plugin sie ganz in Ruhe. Das hier entscheidet darüber.

## Das Lenkrad mit dem Spiel teilen

Dein Lenkrad hört an zwei Stellen zu. Force Feedback, die Lichtleiste und der Bildschirm kommen alle über eine Verbindung. Trueforce kommt über eine eigene.

Liegt auf der Trueforce-Verbindung ein Kraftwert an, bevorzugt das Lenkrad ihn und ignoriert jede Kraft, die über den anderen Kanal kommt. Das Spiel sendet sein eigenes FFB weiter, und das Lenkrad empfängt es auch weiter, ignoriert es aber zugunsten des Trueforce-Signals.

Das ist der ganze Trick. Das Plugin liest, was das Spiel sendet, faltet es in Trueforce ein, legt seine eigenen Effekte darüber und muss nie mit dem Spiel um das Lenkrad kämpfen.

Diese Methode funktioniert in allen Spielen, solange sie nicht selbst ein Trueforce-Signal senden.

## Warum die Lichter der schwierige Teil sind

Die Kraft des Spiels kommt weiterhin am Lenkrad an, auch wenn sie ignoriert wird. Senden wir einen Licht- oder Bildschirmbefehl, während Kraft am Lenkrad ankommt, setzt das Force Feedback für etwa anderthalb Sekunden aus.

Dass Trueforce die bevorzugte Kraft ist, hilft hier nicht. Entscheidend ist, ob die Kraft des Spiels überhaupt noch ankommt.

Die Frage ist also nicht, ob unsere Kraft gewinnt. Sondern ob diese Verbindung still ist.

## Wo deine Lichter funktionieren

Zwei Situationen machen diese Verbindung still, und genau in diesen beiden steuert das Plugin deine Lichter:

- **[Telemetriebasiertes FFB](telemetry-ffb.md)**, wo das Plugin die Kraft aufbaut und das Spiel keine sendet.
- **[Kraftübergabe](force-handover.md)**, wo die Sim ihre Kraft dem Plugin statt dem Lenkrad übergibt. iRacing, RaceRoom, Le Mans Ultimate und Assetto Corsa über die CSP Bridge.

Überall sonst lässt das Plugin deine Lichter, wie sie sind, statt dich das Gefühl für das Fahrzeug kosten zu lassen. Ein einzelnes Muster zu setzen ist etwas anderes: Das ist ein einziger Schreibvorgang statt eines ständigen Stroms, also können die Farben eines Fahrzeugs auch in einem Spiel ankommen, in dem die Drehzahllichter dunkel bleiben. Muster brauchen ein Lenkrad mit programmierbarer Leiste: Das G PRO und das RS50 haben eine, die Leiste des G923 hat ein festes Aussehen.

## Woran wir arbeiten

Wege, die Lichter und den Bildschirm zu erreichen, ohne überhaupt über die belebte Verbindung zu gehen, darunter ein eigener USB-Routing-Treiber und ein Proxy-Lenkradgerät. Noch ist nichts reif für eine Ankündigung.
