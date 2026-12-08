---
lang: de
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# RaceRoom

RaceRoom veröffentlicht die Lenkkraft, die es berechnet, in seiner Telemetrie. Ist das hier an, liest das Plugin diese Kraft und bringt sie selbst zum Lenkrad, mit seinen Effekten obendrauf, und deine Drehzahllichter und der Bildschirm des Lenkrads unterbrechen sie nicht mehr.

Zwei Schritte:

1. Schalte in RaceRoom das Force Feedback ab. Der Intensitätsregler spielt keine Rolle.
2. Setze im Tab FFB das Häkchen bei **Force Feedback für RaceRoom übernehmen**. ([Was es tut](force-handover.md).)

Schritt 1 gibt auch die Drehzahllichter und den Bildschirm frei: Mit abgeschaltetem Force Feedback steuert RaceRoom die Lichter des Lenkrads nicht mehr.

Starte SimHub vor RaceRoom. Wenn die Lichter oder der Bildschirm nichts tun, ist das die übliche Ursache.

## Die Stärke richtig einstellen

Fahr ein paar saubere Runden. Sobald die Schaltfläche **Anwenden** neben **Maximum des Fahrzeugs** im Tab FFB eine Zahl zeigt, drück sie. Jedes Fahrzeug behält seine eigene Zahl. Nimm **Maximum des Fahrzeugs** zurück für mehr Gewicht, hoch für weniger.

Um das zu ändern, ohne das Fenster zu öffnen, lege **Auto-Kraft** sowie **Spitzenkraft rauf** und **Spitzenkraft runter** im Tab Steuerung auf ein beliebiges Bedienelement. ([Was du belegen kannst](bindings.md).)

## Ein stehendes Lenkrad

Dieser Weg verliert den Parkwiderstand von RaceRoom, also fügt das Plugin seinen eigenen hinzu: fest im Stand, verschwunden, sobald du Fahrt aufnimmst. Stimme ihn unter **Standreibung** im Tab FFB ab, und setze dort das Häkchen bei **Standfeder**, wenn du auch einen Zug zur Mitte willst.

## Wenn das Lenkrad in die falsche Richtung zieht

Die Option **Invert FFB** von RaceRoom kehrt die Kraft um, die das Plugin liest. Lass sie an. Wenn das Lenkrad in Kurven hineinzieht, statt sich zu zentrieren, ist das die Ursache.

## Zurück zum alten Zustand

Entferne das Häkchen und schalte das Force Feedback von RaceRoom wieder ein. RaceRoom kehrt wie zuvor zur USB-Aufnahme zurück.
