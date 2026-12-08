---
lang: de
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Die Effekte abstimmen

Jeder Effekt ist ab Werk abgestimmt, also willst du vielleicht nur die Verstärkung verschieben. Sie einzeln durchzugehen ist der Weg, um zu lernen, wie sich jeder anfühlt, und die wenigen zu finden, die du ändern willst.

## Einfach und Erweitert

Ein Schalter, **Einfach** oder **Erweitert**, legt fest, wie viel vom Plugin du siehst; er sitzt oben in den Tabs **Effekte**, **Telemetrie-FFB** und **LIGHTSYNC & OLED**. Einfach zeigt die Einstellungen, die die meisten ändern, Erweitert zeigt alles. Eine frische Installation startet in Einfach.

Im Tab **Effekte** zeigt Einfach bei jedem Effekt Ein/Aus und die Verstärkung, was die meisten überhaupt verstellen. Erweitert zeigt zusätzlich jedes Bedienelement weiter unten.

Das Umschalten ändert nie, wie sich das Lenkrad anfühlt. Ein Bedienelement, das du nicht siehst, behält seinen Wert und wirkt weiter, also bleibt alles, was in Erweitert abgestimmt wurde, genau wie es war.

## Einer nach dem anderen

1. Schalte im Tab **Effekte** alles ab außer dem einen, an dem du arbeitest.
2. Löse ihn aus. Die meisten Effekte haben daneben eine Schaltfläche **Test**; drück sie noch einmal, um den Test zu stoppen. Die meisten Tests spielen einen auf der Strecke aufgenommenen Moment mit deinen Einstellungen durch den Effekt ab, also reagieren sie auf deine Abstimmung. Fahren ist trotzdem der ehrlichste Weg, einen Effekt zu spüren.
3. Verschiebe seine **Verstärkung**, bis sie sitzt, wo du sie willst.
4. Schalte diesen ab, den nächsten an, und von vorn.

Schalte am Ende alle wieder ein.

## Die anderen Bedienelemente

Die Verstärkung ist, wie laut ein Effekt ist, und sie steht in Einfach. Der Rest steht in **Erweitert**:

- **Frequenz** ist seine Tonhöhe: tief fühlt sich nach Gewicht und Stoß an, hoch nach Textur und Surren. Sie verändert das Gefühl eines Effekts am stärksten, also probierst du sie zuerst.
- **Wellenform** ist der Charakter, und die meisten Effekte haben eine. Sinus ist rund und weich, Rechteck und Sägezahn sind hart und kratzig, Dreieck liegt dazwischen, und Rauschen ist ein rauer Strudel ohne Tonhöhe.
- **Tiefpass** schneidet die hohen Frequenzen heraus und lässt den Körper des Effekts übrig.
- **Hochpass** schneidet die tiefen Frequenzen heraus.
- **Pulsrate** ist, wie schnell der Puls öffnet und schließt, und **Pulslänge**, wie viel von jedem gefüllt ist. Langsam und kurz ist abgehackt; schnell und voll ist ein Surren.
- **Dauer** und **Amplitude** legen bei den Effekten, die sie haben, fest, wie lange ein einzelner Stoß dauert und wie hart er trifft.

Für ein Klappern oder Surren, das durch alle Effekte zugleich kommt, liegt die Lösung an einer Stelle statt in jedem Effekt: siehe [Trueforce EQ](trueforce-eq.md).

## Motorpuls

Der Motorpuls wird aus der Zündfolge des Fahrzeugs gebaut. Jeder Zylinder zündet an seiner eigenen Stelle im Motorzyklus, also bollert ein Crossplane-V8, ein V2 lässt seine Lücke, und ein Wankel summt gleichmäßig.

Deshalb ist das Motorlayout das Erste, was stimmen muss. Es wird oben im Plugin in den **Fahrzeugdaten** des aktiven Fahrzeugs eingestellt, sodass es dem Fahrzeug überallhin folgt. Die meisten Fahrzeuge sind bereits bekannt. Die Liste reicht vom Einzylinder über Parallel-Twins mit 180 und 360 Grad, Reihensechser, Crossplane-Reihenvierer, Boxer, gleichmäßig und ungleichmäßig zündende V6, V4 einschließlich Twin Pulse der Panigale, Crossplane- und Flat-Plane-V8, V10, V12, W-Motoren und V2 mit drei Winkeln bis zu Wankelmotoren mit bis zu vier Scheiben.

Jenseits von Verstärkung und Wellenform, alles in **Erweitert**:

- **Tonhöhe** wird aus Zylinderzahl und Drehzahl berechnet, braucht also keine Einstellung. Der Regler verschiebt sie nach oben oder unten, wenn du den Motor höher oder tiefer als in echt willst.
- **Körper im Tiefton** fügt eine Schicht hinzu, die hilft, dass das tiefe Grollen bei hoher Drehzahl präsent bleibt.
- **Hochdrehzahl-Verstärkung** hebt die Verstärkung an, während die Drehzahl steigt, ab der Hälfte, sodass das obere Ende so hart trifft wie das untere.
- **Elektroautos** bekommen ein gedämpftes Summen oder Stille. Echte E-Autos sind nicht still, und viele spielen synthetischen Klang ab, daher ist das Summen die übliche Wahl.

## Das Drehzahlgrenzen-Summen

Das Summen setzt ein, wenn du die Drehzahlgrenze erreichst, also ist es nur so richtig wie die Drehzahlgrenze. Kommt es zu früh oder zu spät, wird die Drehzahlgrenze des Fahrzeugs in denselben **Fahrzeugdaten** eingestellt wie das Motorlayout.

**Versatz zur Drehzahlgrenze** in **Erweitert** ist die Vorliebe obendrauf. Negativ lässt das Summen vor der Drehzahlgrenze als frühen Schalthinweis einsetzen, positiv danach, und 0 sitzt genau darauf.

## Presets und Teilen

**★ Speichern** oben im Fenster schreibt deine Abstimmung in das aktive Spiel-Preset, und **Als neu speichern…** behält sie unter einem eigenen Namen. Die Fahrzeugzeile daneben macht dasselbe für das Fahrzeug, in dem du sitzt, sodass ein Fahrzeug sein eigenes Gefühl haben kann, ohne das Spiel-Preset zu stören.

Die Teilen-Schaltfläche daneben bietet ein Preset der Community an, und im Tab **Presets** stöberst du in dem, was andere geteilt haben. Deine eigenen Presets liegen auch dort, bereit zum Umbenennen, Duplizieren, Festlegen als Standard eines Spiels oder zum Verschieben in und aus einer Datei.
