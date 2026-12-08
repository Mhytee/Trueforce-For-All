---
lang: pl
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Przekazanie siły

Niektóre symulatory publikują siłę na kierownicy, którą obliczają. Tam, gdzie to robią, plugin odczytuje tę siłę i przenosi ją na kierownicę przez Trueforce, zamiast przechwytywać ją z połączenia USB. Odczucia pozostają własne dla symulatora, a efekty pluginu są nałożone na wierzch.

To przeciwieństwo [FFB z telemetrii](telemetry-ffb.md), w którym plugin sam buduje siłę na kierownicy. Oba są na karcie FFB, a karta zmienia swoje opisy zależnie od gry, w której jesteś.

## Gdzie to działa

- **iRacing**, który publikuje moment na kierownicy nawet przy wyłączonym własnym force feedbacku. [Konfiguracja](iracing-setup.md).
- **RaceRoom**, który publikuje siłę na kierownicy w telemetrii. [Konfiguracja](raceroom-setup.md).
- **Le Mans Ultimate**, który publikuje moment na wale kierowniczym w pamięci współdzielonej. [Konfiguracja](lmu-setup.md).
- **Assetto Corsa**, przez [TF4ALL CSP Bridge](csp-bridge.md), który przekazuje gotową siłę gry po twoim wzmocnieniu w grze i każdej poprawce CSP. [Konfiguracja](assetto-corsa-setup.md).

## Po co ją przekazywać

Pozwala nam to sterować innymi częściami kierownicy. Diody obrotów i Dynamiczny OLED dzielą jeden kanał z siłą gry, więc ich zwykłe używanie ją przerywa. Gdy siłę przenosi plugin, nie ma czego przerywać. [Dlaczego](force-and-lights.md).

## Konfiguracja różni się w każdym symulatorze i nie da się jej przenieść

W iRacing **nie** ustawiaj siły na 0: plugin odczytuje tę liczbę, a 0 zostawia cię z martwą kierownicą. Wyłącz force feedback w grze i zostaw liczbę w spokoju.

W RaceRoom wyłącz force feedback. Suwak intensywności może zostać tam, gdzie jest.

W Le Mans Ultimate ustaw Vendor Specific Force Feedback na Off i zostaw siłę tam, gdzie jest.

Postępuj według poradnika konfiguracji danego symulatora, zamiast przenosić ustawienia z innego.
