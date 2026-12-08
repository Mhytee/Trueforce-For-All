---
lang: pl
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# RaceRoom

RaceRoom publikuje w telemetrii siłę na kierownicy, którą oblicza. Gdy to jest włączone, plugin odczytuje tę siłę i sam przenosi ją na kierownicę, z efektami na wierzchu, a diody obrotów i ekran kierownicy przestają ją przerywać.

Dwa kroki:

1. W RaceRoom wyłącz force feedback. Suwak intensywności nie ma znaczenia.
2. Na karcie FFB zaznacz **Przejmij force feedback w RaceRoom**. ([Co to robi](force-handover.md).)

Krok 1 to także to, co uwalnia diody obrotów i ekran: z wyłączonym force feedbackiem RaceRoom przestaje sterować diodami kierownicy.

Uruchom SimHub przed RaceRoom. Jeśli diody albo ekran nic nie robią, zwykle to jest przyczyna.

## Jak dobrać siłę

Przejedź kilka czystych okrążeń. Gdy przycisk **Zastosuj** obok **Maksimum samochodu** na karcie FFB pokaże liczbę, naciśnij go. Każdy samochód ma własną liczbę. Obniż trochę **Maksimum samochodu**, żeby było ciężej, podnieś, żeby lżej.

Żeby zmieniać to bez otwierania panelu, przypisz **Auto siła** oraz **Siła szczytowa w górę** i **Siła szczytowa w dół** do dowolnych elementów sterowania na karcie „Sterowanie”. ([Co możesz przypisać](bindings.md).)

## Stojąca kierownica

Ta droga gubi opór postojowy RaceRoom, więc plugin dodaje własny: mocny na postoju, znikający wraz z nabieraniem prędkości. Ustaw go w **Tarcie postojowe** na karcie FFB i zaznacz tam **Sprężyna postojowa**, jeśli chcesz też ciągnięcia do środka.

## Jeśli kierownica ciągnie w złą stronę

Opcja **Invert FFB** w RaceRoom odwraca siłę, którą czyta plugin. Zostaw ją włączoną. Jeśli kierownica ciągnie w zakręt zamiast do środka, to jest przyczyna.

## Powrót

Odznacz pole i włącz z powrotem force feedback w RaceRoom. RaceRoom wraca, jak wcześniej, do przechwytywania USB.
