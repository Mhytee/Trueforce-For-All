---
lang: pl
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Dlaczego potrzebny jest USBPcap i czy to bezpieczne?

USBPcap to sterownik przechwytywania USB o otwartym kodzie, dołączony do naszego instalatora.

Plugin używa go do odczytu ruchu force feedback twojej kierownicy z magistrali USB, żeby móc przenieść tę siłę do strumienia Trueforce. To dzięki temu twój zwykły force feedback działa, gdy plugin steruje kierownicą. Bez niego kierownica w grze robi się bezwładna i zostają tylko efekty Trueforce.

Niektóre symulatory przekazują pluginowi swoją siłę bezpośrednio i nie potrzebują do tego przechwytywania: iRacing, RaceRoom, Le Mans Ultimate oraz Assetto Corsa z TF4ALL CSP Bridge.

Przechwytywanie pilnuje też drugiego strumienia Trueforce na kierownicy; dzięki temu plugin wie, kiedy ustąpić [własnemu Trueforce gry](native-trueforce.md).

Czyta ruch USB na tym komputerze i nic z tego, co przechwyci, nie opuszcza maszyny. Zwykle słucha tylko twojej kierownicy. Przy niektórych kierownicach plugin musi rozszerzyć przechwytywanie na cały kontroler USB i sam wyłowić z niego ruch kierownicy. Wiersz statusu przekazywania FFB pokazuje wtedy **(whole-bus)**. USBPcap jest szeroko używany poza tym projektem i w każdej chwili możesz go osobno odinstalować.

Jeśli kierownica w grze zrobiła się bezwładna, zwykle przyczyną jest USBPcap: poradnik [Force feedback: bez życia, słaby albo cichy](ffb-not-working.md) przeprowadzi cię przez to.
