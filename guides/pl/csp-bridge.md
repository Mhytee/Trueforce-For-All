---
lang: pl
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# TF4ALL CSP Bridge

TF4ALL CSP Bridge to mały skrypt, który działa w Assetto Corsa i przekazuje force feedback gry bezpośrednio do pluginu. [Instalacja](assetto-corsa-setup.md) to jedno kliknięcie.

## Po co skrypt

Assetto Corsa nie publikuje gotowej siły na kierownicy nigdzie, gdzie plugin mógłby ją odczytać. Custom Shaders Patch ma jedno miejsce, w którym ta liczba istnieje: slot postprocessingu FFB, który CSP udostępnia skryptom chcącym kształtować siłę w drodze do kierownicy.

Bridge siedzi w tym slocie. Niczego nie kształtuje. Odczytuje siłę w chwili, gdy gra skończyła z nią pracę, i przekazuje ją do pluginu.

## Co ci to daje

- **Kierownica jest dokładnie taka, jak ją ustawiłeś.** Siła przekazywana przez bridge jest gotowa, po twoim wzmocnieniu w grze i każdej poprawce FFB w CSP, więc twoje ustawienia przechodzą nietknięte.
- **Zmiany Dynamicznego OLED i wzorów LED przestają kosztować siłę.** Gdy siłę przenosi plugin, FFB kierownicy nie urywa się, kiedy piszemy do LED albo Dynamicznego OLED. [Dlaczego](force-and-lights.md).
- **Twoje diody pasują do samochodu.** Bridge odczytuje też z plików samochodu dane jego lampek zmiany biegu: przy jakich obrotach zapala się każda dioda, jakich kolorów używa i jak szybko miga na czerwonym polu.

## Czego nie robi

Nie zmienia ustawień force feedbacku twojej gry, ani w grze, ani w CSP, a jego usunięcie przywraca Assetto Corsa dokładnie do poprzedniego stanu.

## Aktualizacje

Plugin dostarcza skrypt i sam aktualizuje zainstalowaną kopię. Za pierwszym razem, gdy wejdziesz do Assetto Corsa po aktualizacji CSP Bridge, Assetto Corsa trzeba uruchomić ponownie, bo CSP czyta swoje skrypty tylko przy starcie.
