---
lang: de
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Fahrzeugdaten

Fahrzeugdaten sind das, was über das Fahrzeug stimmt, das du fährst: sein Name, sein Motorlayout, wo seine Drehzahlgrenze beginnt. Sie gehören zum Fahrzeug statt zu einem Preset und stehen oben im Plugin.

Drei Dinge lesen sie. **Motorpuls** baut seine Zündfolge aus dem Layout, das **Drehzahlgrenzen-Summen** setzt ein, wenn du die Drehzahlgrenze erreichst, und deine **Drehzahllichter** leuchten darauf hin auf.

## Woher die Zahlen kommen

Manche Spiele teilen dem Plugin diese Details selbst mit. Für die Spiele, die das nicht tun, hat das Plugin eine eigene Fahrzeugliste. Was dann noch fehlt, kann aus dem kommen, was andere eingetragen haben, und wenn nichts eine Antwort hat, schätzt das Plugin anhand der Drehzahlen, die das Fahrzeug nutzt.

Die Zeile neben einem Wert sagt, woher er stammt: aus dem Spiel, aus der Community oder als Schätzung. Ein Wert, den du selbst gesetzt hast, trägt keine Kennzeichnung, weil du es ja schon weißt.

## Was du festlegen kannst

- **Fahrzeugname.** Für Fahrzeuge, die das Spiel schlecht oder gar nicht benennt.
- **Motor.** Das Layout, vom Einzylinder bis zum Vierscheiben-Wankel. Auto trifft die übliche Wahl für die Zylinderzahl.
- **Drehzahlgrenze.** Wo der Drehzahlmesser rot wird und du hochschalten würdest. **Setzen** speichert sie.
- **Drehzahlgrenzen pro Gang.** Für Fahrzeuge, die den Schalthinweis in bestimmten Gängen an einer anderen Stelle wollen. Der Editor erscheint, wenn das Plugin auf **Erweitert** steht, mit dem Schalter oben im Tab **Effekte** ([wie er funktioniert](tuning-effects.md)), und ein Fahrzeug, das schon Werte pro Gang gespeichert hat, zeigt ihn auch in Einfach.

Fahr das Fahrzeug zuerst einen Moment. Das Plugin erkennt den Motor aus der Telemetrie und heftet deine Antwort an diesen Motor, sodass ein Fahrzeug, das es in mehreren Ausbaustufen gibt, für jede seine eigenen Daten behält.

## Ausfüllen hilft allen

Einen Wert festzulegen bietet ihn der Community an, und die nächste Person, die dieses Fahrzeug fährt, bekommt ihn ohne Arbeit. Genau daher stammen die Antworten der Community überhaupt. Mit abgeschalteten Community-Funktionen bleibt er auf deinem PC.
