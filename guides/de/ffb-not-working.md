---
lang: de
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Force Feedback: lasch, schwach oder stumm

Fang mit **Selbsttest ausführen** im Tab Einstellungen an. Er sendet ein Test-Summen, meldet, was am Lenkrad ankommt, und nennt zum Schluss das eine Problem, das am meisten im Weg steht. Was du während dieses Summens spürst, sagt dir, welcher der folgenden Fälle bei dir vorliegt.

## Du spürst unsere Effekte, aber im Spiel ist das Lenkrad kraftlos

Das deutet auf [USBPcap](usbpcap.md) hin. Es nimmt das Force Feedback des Spiels vom USB-Bus ab. Wenn es nicht aufnimmt, erreicht die Kraft des Spiels das Lenkrad nie, sondern nur unsere Effekte.

1. Starte SimHub als Administrator, und zwar über die eigene Einstellung **Run as administrator** von SimHub statt per Rechtsklick auf die exe, und starte SimHub dann neu.
2. Starte den PC neu, wenn USBPcap gerade erst installiert wurde. Sein Aufnahmetreiber wird beim Hochfahren eingebunden.
3. Beende G HUB über den Infobereich der Taskleiste. Es kann mit dem Plugin in Konflikt geraten.
4. Prüfe, ob das eigene Force Feedback des Spiels an ist und ob im Spiel dieses Lenkrad ausgewählt ist.
5. Stecke das Lenkrad neu ein oder schließe es an einen USB-2.0-Anschluss hinten am Mainboard an, statt an einen Hub oder einen Anschluss an der Gehäusefront.

Wenn der Tab Einstellungen meldet, dass USBPcap ganz fehlt, startet die Schaltfläche **Neu installieren** daneben das mitgelieferte Installationsprogramm.

## Das Lenkrad ist kraftlos und [Telemetriebasiertes FFB](telemetry-ffb.md) ist für dieses Spiel an

Dann bauen wir die Kraft selbst, und zwar aus der Telemetrie. Kommt diese Telemetrie nicht beim Plugin an, gibt es nichts zu senden, und das Lenkrad wird zusammen mit den Effekten leicht.

Wenn die Telemetrie nicht mehr beim Plugin ankommt, sagt der Tab FFB das und bietet eine Schaltfläche **Einrichten** an. Richte entweder die Telemetrie des Spiels auf das Plugin aus, oder schalte Telemetriebasiertes FFB für dieses Spiel ab und lass das eigene Force Feedback des Spiels durch.

## Du spürst gar nichts

Dann steuert das Plugin das Lenkrad nicht.

1. Prüfe, ob der Modus oben im Fenster auf **Normal** steht und nicht auf Aus oder Nur Lightsync. Das Plugin wechselt von selbst zu Nur Lightsync, wenn ein Spiel neben ihm sein eigenes Trueforce streamt; ein Pop-up und die bernsteinfarbene Zeile unter dem Status sagen das, und [Spiele mit eigenem Trueforce](native-trueforce.md) zeigt die Abhilfe.
2. Beende G HUB vollständig über den Infobereich der Taskleiste. Solange es offen ist, kann es mit dem Plugin in Konflikt geraten.
3. Zieh das Lenkrad ab und steck es wieder ein.
4. Bei einem PlayStation-G923 öffne G HUB einmal, um das Lenkrad zurück in den PC-Modus zu bringen, und schließe es dann wieder. Dieses Lenkrad kann nach einem Neustart oder Neueinstecken aus dem PC-Modus fallen.
5. Starte SimHub neu und prüfe dann, ob die Diagnose im Tab Einstellungen das Lenkrad als erkannt meldet.

Wenn das Lenkrad reagiert, sich aber alles schwach anfühlt, ist das ein anderes Problem: siehe [Die Effekte fühlen sich schwach an](weak-effects.md).
