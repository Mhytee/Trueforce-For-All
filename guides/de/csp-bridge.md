---
lang: de
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Die TF4ALL CSP Bridge

Die TF4ALL CSP Bridge ist ein kleines Skript, das in Assetto Corsa läuft und das Force Feedback des Spiels direkt an das Plugin übergibt. [Sie zu installieren](assetto-corsa-setup.md) braucht einen Klick.

## Warum ein Skript nötig ist

Assetto Corsa veröffentlicht seine fertige Lenkkraft nirgends, wo das Plugin sie lesen könnte. Custom Shaders Patch hat eine Stelle, an der diese Zahl existiert: den Slot für das FFB-Postprocessing, den CSP Skripten anbietet, die die Kraft auf ihrem Weg zum Lenkrad formen wollen.

Die Bridge sitzt in diesem Slot. Sie formt nichts. Sie liest die Kraft in dem Moment, in dem das Spiel mit ihr fertig ist, und übergibt sie an das Plugin.

## Was du davon hast

- **Das Lenkrad fühlt sich genau so an, wie du es abgestimmt hast.** Die Kraft, die die Bridge übergibt, ist die fertige, nach deiner Verstärkung im Spiel und jeder FFB-Anpassung von CSP, also kommt deine Abstimmung unverändert durch.
- **Wechsel am Dynamic OLED und an den LED-Mustern kosten keine Kraft mehr.** Trägt das Plugin die Kraft, setzt das FFB des Lenkrads nicht aus, wenn wir auf die LEDs oder das Dynamic OLED schreiben. [Warum](force-and-lights.md).
- **Deine Lichter passen zum Fahrzeug.** Die Bridge liest auch die Schaltlicht-Daten des Fahrzeugs aus seinen Dateien: bei welcher Drehzahl jedes Licht angeht, welche Farben es nutzt und wie schnell es an der Drehzahlgrenze blinkt.

## Was sie nicht tut

Sie ändert die Force-Feedback-Einstellungen deines Spiels nicht, weder im Spiel noch in CSP, und wenn du sie entfernst, ist Assetto Corsa genau wieder wie vorher.

## Aktuell halten

Das Plugin liefert das Skript mit und aktualisiert eine installierte Kopie selbst. Beim ersten Start von Assetto Corsa nach einem Update der CSP Bridge braucht Assetto Corsa einen Neustart, weil CSP seine Skripte nur beim Start liest.
