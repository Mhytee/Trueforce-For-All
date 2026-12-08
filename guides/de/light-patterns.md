---
lang: de
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Lichtmuster

## Muster erstellen und ändern

Im Tab **LIGHTSYNC & OLED** liegen **Bearbeiten** und **Neu** neben der Musterauswahl. Beide öffnen darunter den **Muster-Editor**, und wenn du seine Kopfzeile schließt, wird er wieder weggeräumt. Die vier eingebauten Durchläufe des Lenkrads lassen sich nicht ändern, deshalb öffnet **Bearbeiten** bei einem davon eine eigene Kopie, die genauso füllt.

## Deine ersten fünf Muster werden auf dem Lenkrad selbst gespeichert

Schiebe ein Muster unter die ersten fünf, ordne sie um oder bearbeite eines, das schon dort ist, und das Lenkrad wird entsprechend aktualisiert. Die Muster bleiben auf dem Lenkrad, auch bei geschlossenem SimHub und in anderen Spielen. Hat das Lenkrad ein Muster, das deine Liste nicht hat, etwa eines, das in G HUB geändert wurde, wird es an dieser Stelle in deine Liste aufgenommen, statt überschrieben zu werden.

## Der Rest der Bibliothek braucht ein laufendes SimHub

Das Lenkrad selbst hält nur fünf Muster. Um durch die erweiterte Bibliothek zu schalten, lege **Drehzahlmuster weiter** auf ein beliebiges Bedienelement, das SimHub erkennt; die Belegung liegt im Tab Steuerung zusammen mit [allem anderen, das sich zu belegen lohnt](bindings.md). Ohne Belegung funktioniert die Bibliothek trotzdem. Du wechselst die Muster dann eben im Fenster.

## Das Lenkrad kann sich automatisch an das Fahrzeug anpassen, das du fährst

Setze das Häkchen bei **Mein Lenkrad an das Fahrzeug anpassen, das ich fahre**, und bei erfassten Fahrzeugen übernimmt dein Lenkrad beim Einsteigen die Farben und die Füllrichtung des echten Fahrzeugs. Ein Fahrzeug ohne Eintrag behält das Muster, das du gewählt hast. [Woher die Daten kommen und was sie sonst noch festlegen](lovely-car-data.md).

## Die Farben am Kranz richtig hinbekommen

Die drei Farben in einer LED sind nicht gleich hell, daher kann eine Farbe, die auf dem Bildschirm richtig aussieht, am Kranz wie etwas anderes wirken. Das Plugin korrigiert das über den Bereich Farbabgleich in Erweitert. Er ist voreingestellt, lässt sich aber für dein Lenkrad von Hand anpassen. Er arbeitet, indem er Farbkanäle dimmt statt sie anzuheben, also kostet die Genauigkeit etwas Helligkeit.

## Abstimmung für dein Lenkrad

Der Bereich Farbabgleich hat die Schaltflächen **Gelb anzeigen** und **Weiß anzeigen**, die alle zehn LEDs in den beiden Farben leuchten lassen, die einen Farbstich am schnellsten verraten. Beurteile es am Kranz statt auf dem Bildschirm und verstelle immer nur ein paar Prozent.

1. Drücke **Gelb anzeigen**. Sieht es grün oder limettenfarben aus? Nimm den Regler **Grün** zurück, bis es als Gelb durchgeht.
2. Drücke **Weiß anzeigen**. Halte ein Blatt Papier neben den Kranz und vergleiche.
3. Wirkt das Weiß bläulich oder cyan? Nimm den Regler **Blau** zurück.
4. Wirkt das Weiß rosa oder warm? Nimm den Regler **Rot** zurück. Wenn danach ein anderer Kanal am höchsten steht, ist das in Ordnung; es ändert nur, welche Farben die Korrektur bezahlen.
5. Prüfe nach jeder Änderung neu. Ein Kanal, der nur ein wenig zu stark ist, braucht eine kleine Änderung, und man schießt leicht in den gegenteiligen Farbstich hinaus.

Um die Korrektur abzuschalten, bringe alle drei Regler auf dieselbe Höhe. Um zur Abstimmung zurückzukehren, mit der das Plugin ausgeliefert wird, nutze **Zurücksetzen**, statt sie auf 100 % zu ziehen: Ein Wert, den du von Hand setzt, wird als deine bewusste Wahl gemerkt, und 100 % ist eine Wahl wie jede andere.

## Jedes Muster entscheidet, ob die Abstimmung gilt

- **Ein.** Für Farben, die du auf dem Bildschirm gewählt hast, damit sie auf dem Lenkrad so aussehen wie hier.
- **Aus.** Für ein Muster, das du vom Lenkrad genommen oder am Kranz nach Augenmaß abgestimmt hast. Diese berücksichtigen die Farbbalance des Lenkrads schon, und sie doppelt abzustimmen würde sie verändern.
