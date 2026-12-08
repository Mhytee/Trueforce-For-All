---
lang: de
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Assetto Corsa

Assetto Corsa kann dem Plugin sein eigenes Force Feedback übergeben. Das Lenkrad fühlt sich genau so an, wie du es abgestimmt hast, und Wechsel am Dynamic OLED und an den LIGHTSYNC-Mustern funktionieren weiter, ohne die Kraft zu unterbrechen. Dafür braucht es den Custom Shaders Patch (CSP) und ein kleines Skript, die TF4ALL CSP Bridge, die das Plugin für dich installiert. ([Was die Bridge ist](csp-bridge.md).)

## Installieren

Öffne Einstellungen, suche den Bereich **Spiel-Mods** und klicke bei der TF4ALL CSP Bridge auf **Installieren**. Das Plugin bietet die Installation auch an, wenn es Assetto Corsa zum ersten Mal sieht, und die Hilfe-Anleitung hat dieselbe Schaltfläche. Alle tun dasselbe:

1. Sie finden deine Assetto-Corsa-Installation.
2. Sie kopieren das Bridge-Skript nach `Assetto Corsa\extension\lua\ffb-postprocess\tf4all`.
3. Sie wählen es unter den FFB Tweaks von CSP aus.

Schließe zuerst Content Manager. Er hält eine eigene Kopie der Seite FFB Tweaks und schreibt sie über Änderungen von außen zurück, deshalb verweigert das Plugin das Installieren oder Entfernen des Skripts, solange Content Manager offen ist; schließe ihn und klicke auf **Erneut versuchen**.

Starte Assetto Corsa danach einmal neu, weil CSP seine Skripte nur beim Start liest. Von da an läuft alles automatisch: Solange das Skript installiert ist, nutzt das Plugin die eigene Kraft des Spiels, und wenn nicht, fällt es auf die USB-Aufnahme zurück.

Lass die Force-Feedback-Verstärkung im Spiel, wo sie dir gefällt. Das Plugin liest die fertige Kraft des Spiels (nach deiner Verstärkung und jeder FFB-Anpassung von CSP), also kommt deine Abstimmung durch. Nutze FFBClip oder dein eigenes Urteil, um eine Verstärkung zu wählen, die den Bereich füllt, ohne zu clippen.

## Wenn die Installation meldet, dass schon ein Skript gewählt ist

CSP erlaubt nur ein FFB-Postprocessing-Skript gleichzeitig. Wenn du unter FFB Tweaks schon eines gewählt und eingeschaltet hast, bricht die Installation ab und lässt deine Einrichtung unangetastet (ein Skript, das gewählt, aber ausgeschaltet ist, zählt nicht). Du hast zwei Möglichkeiten:

- **Dein Skript behalten.** Das Plugin arbeitet weiter über seinen normalen USB-Weg, dein Force Feedback ist also in Ordnung. Du bekommst nur in Assetto Corsa die Vorteile beim OLED und bei Musterwechseln nicht.
- **Zur Bridge wechseln.** Öffne in Content Manager Settings, Custom Shaders Patch, FFB Tweaks und wähle `tf4all` als zusätzliches Postprocessing-Skript (oder schalte das vorhandene aus), dann klicke erneut auf **Installieren**.

Die FFB-Anpassungen von CSP selbst (Untersteuer-Effekt, Dämpfer, Randsteine und der Rest) sind kein Postprocessing-Skript. Sie funktionieren in beiden Fällen weiter, weil das Plugin die Kraft liest, nachdem sie angewendet wurden.

## Entfernen

**Entfernen** im Bereich Spiel-Mods löscht das Skript aus Assetto Corsa und hebt seine Auswahl in den FFB Tweaks von CSP auf. Dein Force Feedback funktioniert weiter über die USB-Aufnahme. Das Skript wird ab dem nächsten Spielstart nicht mehr geladen.

## Manuelle Installation

Wenn das Plugin deine Assetto-Corsa-Installation nicht findet (zum Beispiel bei einer Kopie, die nicht von Steam stammt), installiere das Skript von Hand:

1. Lade den Ordner `tf4all` aus [dem Projekt auf GitHub](https://github.com/Mhytee/Trueforce-For-All) unter `gamemods/AssettoCorsaCsp` herunter und kopiere ihn nach `Assetto Corsa\extension\lua\ffb-postprocess`.
2. Öffne in Content Manager Settings, Custom Shaders Patch, FFB Tweaks und wähle `tf4all` als zusätzliches Postprocessing-Skript.
3. Starte eine Session und fahr los.
