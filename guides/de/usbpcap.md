---
lang: de
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Warum braucht es USBPcap, und ist das sicher?

USBPcap ist ein quelloffener USB-Aufnahmetreiber, der unserem Installationsprogramm beiliegt.

Das Plugin nutzt ihn, um den eigenen Force-Feedback-Verkehr deines Lenkrads vom USB-Bus zu lesen, damit es diese Kraft in den Trueforce-Stream tragen kann. Das hält dein normales Force Feedback am Leben, während das Plugin das Lenkrad steuert. Ohne ihn wird das Lenkrad im Spiel kraftlos, und nur die Trueforce-Effekte bleiben übrig.

Manche Sims übergeben dem Plugin ihre Kraft direkt und brauchen dafür keine Aufnahme: iRacing, RaceRoom, Le Mans Ultimate und Assetto Corsa mit der TF4ALL CSP Bridge.

Die Aufnahme achtet außerdem auf einen zweiten Trueforce-Stream am Lenkrad; daran erkennt das Plugin, dass es [dem eigenen Trueforce eines Spiels](native-trueforce.md) Platz machen muss.

Er liest USB-Verkehr auf diesem PC, und nichts, was er aufnimmt, verlässt den Rechner. Normalerweise hört er nur deinem Lenkrad zu. Bei manchen Lenkrädern muss das Plugin die Aufnahme auf den ganzen USB-Controller ausweiten und den Verkehr des Lenkrads selbst heraussuchen. Die Statuszeile der FFB-Durchleitung zeigt dann **(whole-bus)**. USBPcap ist weit über dieses Projekt hinaus verbreitet, und du kannst es jederzeit separat deinstallieren.

Wenn dein Lenkrad im Spiel kraftlos geworden ist, ist USBPcap der übliche Grund: [Force Feedback: lasch, schwach oder stumm](ffb-not-working.md) führt dich durch.
