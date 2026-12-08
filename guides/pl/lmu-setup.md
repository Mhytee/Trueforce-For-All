---
lang: pl
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Le Mans Ultimate

Le Mans Ultimate publikuje w pamięci współdzielonej moment na kierownicy, który oblicza. Gdy to jest włączone, plugin odczytuje ten moment i sam przenosi go na kierownicę, z efektami na wierzchu, a diody obrotów i ekran kierownicy przestają go przerywać.

Trzy kroki:

1. W grze, **Settings > Controls > Force Feedback**: ustaw **Vendor Specific Force Feedback** na Off. To własne Trueforce gry i dopóki jest włączone, plugin cofa się do Tylko Lightsync. Siła i efekty force feedbacku mogą zostać bez zmian.
2. **Settings > Wheel and Pedals > Calibration**: wyłącz **Use LEDs**, żeby gra przestała sterować diodami kierownicy, a diody obrotów i ekran pluginu mogły to robić.
3. Na karcie FFB zaznacz **Przejmij force feedback w Le Mans Ultimate**. ([Co to robi](force-handover.md).)

Uruchom SimHub przed grą. Jeśli diody albo ekran nic nie robią, zwykle to jest przyczyna.

SimHub musi odczytywać grę: na stronie Games w SimHub Le Mans Ultimate musi być oznaczone jako skonfigurowane. SimHub czyta grę przez plugin, który instaluje w grze, a bez niego plugin trzyma kierownicę zwolnioną, jak podczas pauzy.

## Jak dobrać siłę

Przejedź kilka czystych okrążeń. Gdy przycisk **Auto** obok **Siła szczytowa samochodu** na karcie FFB pokaże liczbę, naciśnij go. To szczyt, który osiągnął samochód, w Nm, i każdy samochód ma własny. Obniż go trochę, żeby samochód był cięższy, podnieś, żeby lżejszy.

Żeby zmieniać to bez otwierania panelu, przypisz **Auto siła** oraz **Siła szczytowa w górę** i **Siła szczytowa w dół** do dowolnych elementów sterowania na karcie „Sterowanie”. ([Co możesz przypisać](bindings.md).)

## Soft lock

Gra nie podaje obrotu kierownicy, więc plugin w każdym samochodzie mierzy w pierwszych sekundach równego pokonywania zakrętów, gdzie na skoku kierownicy wypada pełny skręt samochodu. Dopóki to się nie ustali, kierownica obraca się swobodnie poza ten punkt.

## Stojąca kierownica

Ta droga gubi opór postojowy gry, więc plugin dodaje własny: mocny na postoju, znikający wraz z nabieraniem prędkości. Ustaw go w **Tarcie postojowe** na karcie FFB i zaznacz tam **Sprężyna postojowa**, jeśli chcesz też ciągnięcia do środka.

## Powrót

Odznacz pole. Przy wciąż wyłączonym Vendor Specific Force Feedback Le Mans Ultimate wraca, jak wcześniej, do przechwytywania USB.
