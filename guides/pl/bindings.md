---
lang: pl
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Przypisania

Większość tego, po co otworzyłbyś ten panel, można zamiast tego przypisać do elementu sterowania i zmieniać w trakcie jazdy. Przypisania są na karcie **Sterowanie**.

Działa wszystko, co widzi SimHub: przycisk na kierownicy, button box, klawisz klawiatury, gamepad, Stream Deck. Kliknij pole na tej karcie, naciśnij wybrany element sterowania i przypisanie gotowe. Przypisania przechowuje SimHub, a nie twój preset, więc idą za tobą między samochodami i grami, zamiast zmieniać się pod tobą.

## Siła, której pokrętło kierownicy już nie ustawia

Pokrętło Trueforce na kierownicy przestaje cokolwiek robić, gdy plugin steruje kierownicą, więc siłę w trakcie jazdy zmienia się przez **Wzmocnienie główne w górę** i **Wzmocnienie główne w dół**. ([Dlaczego pokrętło milknie](weak-effects.md).)

**Krok na naciśnięcie** ustawia, o ile przesuwa je każde naciśnięcie. Wzmocnienie główne jest ograniczone do zakresu od 0 do 2.

## Przełączanie biblioteki diod

Kierownica trzyma pięć wzorów, a biblioteka tyle, ile chcesz, więc **Następny wzór obrotów** (i poprzedni) to sposób na przejście przez resztę w trakcie sesji. Bez przypisania nadal możesz zmienić wzór, ale tylko w tym panelu, a nie tu jesteś, gdy to ma znaczenie. ([Biblioteka i jak podmienia wzory](light-patterns.md).)

## Reszta listy

- **FFB z telemetrii w górę / w dół.** Siła, którą plugin buduje sam, w grach, w których to robi. ([Co to jest](telemetry-ffb.md).)
- **Auto siła.** Uruchamia z wieńca kalibrację auto siły bieżącej gry: w iRacing i Le Mans Ultimate ustawia maksymalną siłę z wyuczonego szczytu, w RaceRoom ustawia maksimum samochodu ze szczytu, który widziała u tego samochodu, a w Forzie resetuje uczenie automatycznej siły, żeby siła wyrównała się na nowo dla samochodu. Jedno naciśnięcie, bez wycieczki do ustawień.
- **OLED kierownicy dalej / wstecz.** Przechodzi przez strony ekranu kierownicy.
- **Następna / poprzednia karta dasha.** Przechodzi przez karty dasha na telefonie, żeby można było nim sterować przyciskiem, zamiast po niego sięgać.
- **Siła szczytowa w górę / w dół.** Pełna skala siły w iRacing i Le Mans Ultimate: podnieś ją, jeśli kierownica wpada w clipping, obniż, jeśli samochód wydaje się słaby. W RaceRoom ta sama para przesuwa maksimum samochodu, które działa odwrotnie, więc w górę mocniej dociąża kierownicę, a w dół ją odciąża. ([Konfiguracja iRacing](iracing-setup.md), [konfiguracja Le Mans Ultimate](lmu-setup.md), [konfiguracja RaceRoom](raceroom-setup.md).)

Każda z nich pojawia się też na własnej liście SimHub Controls and events, pod Trueforce For All, jeśli wolisz przypisywać stamtąd.
