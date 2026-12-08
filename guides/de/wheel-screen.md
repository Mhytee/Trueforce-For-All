---
lang: de
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Der Bildschirm des Lenkrads

Der kleine Bildschirm in der Mitte des Lenkrads kann Geschwindigkeit, Gang und Rundendelta zeigen, sodass du sie liest, ohne den Blick von der Strecke zu nehmen. Er liegt im Tab LIGHTSYNC & OLED unter **Telemetrie auf dem Bildschirm des Lenkrads anzeigen**, beim G PRO und beim RS50.

## Dein Fahrbildschirm

Elf fertige Bildschirme decken die üblichen Kombinationen ab: Geschwindigkeit über Gang, Gang über Geschwindigkeit, eines davon allein, beschriftet oder schlicht, und Varianten mit Rundendelta. Die Geschwindigkeit wird in km/h oder mph angezeigt.

**Eigenes bauen** öffnet den Bildschirm für dich. Wähle zuerst ein Layout, denn das Lenkrad entscheidet, wie groß jeder Platz gezeichnet wird und wo er sitzt: zwei nebeneinander mit einem riesigen, zwei übereinander, vier Zeilen oder die Layouts mit Anzeige. Dann füllst du jeden Platz mit Gang, Geschwindigkeit, Rundendelta, Position, Runde von gesamt, letzter Rundenzeit oder eigenem Text. Ein Anzeige-Platz kann Gas, Bremse, Kupplung, Handbremse, Drehzahl, Kraftausgabe, Trueforce-Textur, Grip vorn oder hinten oder Lenkung zeigen.

**Nichts** behält während der Fahrt die eigene Anzeige des Lenkrads und lässt alles weiter unten trotzdem seinen Moment haben.

## Momente

Was auch gerade angezeigt wird, der Bildschirm macht Platz für Dinge, die man mitbekommen sollte:

- **Ein Schaltvorgang**, der den eingelegten Gang aufblitzen lässt, groß mit der Geschwindigkeit daneben oder zentriert mit Beschriftung.
- **Eine beendete Runde**, wenn du die Linie überquerst. Eine persönliche Bestzeit bekommt die Zeit für sich allein; jede andere Runde bekommt die Zeit mit dem Delta darunter.
- **Eine Begrüßung** in deinem eigenen Wortlaut, wenn der Bildschirm bei jedem SimHub-Start zum ersten Mal erscheint.

Alle drei sind zu Beginn an. In Erweitert kann jede abgeschaltet und die Begrüßung umformuliert werden.

Er meldet auch das Plugin: ein Preset, das geladen wird, eine Verstärkung, die über eine belegte Taste geändert wird, die automatische Stärke, die sich bei einem Fahrzeug einpendelt. Jedes davon nimmt den Bildschirm für einen Moment und gibt ihn sofort zurück.

**Lenkrad-OLED weiter** und **Lenkrad-OLED zurück** blättern von jedem Bedienelement aus, auf das du sie legst, durch die Seiten. ([Was du belegen kannst](bindings.md))

## Wo es funktioniert

Der Bildschirm funktioniert überall dort, wo deine Drehzahllichter funktionieren, aus demselben Grund: Beide gehen über den Kanal zum Lenkrad, den das Force Feedback des Spiels nutzt. [Warum, und welche Spiele das sind](force-and-lights.md).
