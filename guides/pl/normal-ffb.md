---
lang: pl
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Czy to zmieni albo zastąpi mój zwykły force feedback?

Nie, chyba że sam o to poprosisz. Domyślnie własny force feedback twojej kierownicy dochodzi dokładnie tak jak wcześniej, z nienaruszonymi ustawieniami, a efekty pluginu nakładają się na niego.

Wyjątkiem jest **FFB z telemetrii**, które celowo buduje siłę na kierownicy z telemetrii, zamiast przepuszczać siłę z gry:

- W grach **Forza** pozostaje wyłączone, dopóki go nie włączysz.
- W **Farming Simulator** działa samo, bo sprężyna centrująca, którą zastępuje, to wszystko, co oferuje ta gra.

W **iRacing**, a także w **Assetto Corsa** z TF4ALL CSP Bridge, siła pochodzi z samego symulatora: trafia bezpośrednio do pluginu i jest przenoszona na kierownicę, więc czuć ją dokładnie tak, jak ją ustawiłeś. **RaceRoom** i **Le Mans Ultimate** przekazują swoją siłę tak samo, ale publikują ją przed własnym ustawieniem siły, więc ciężar ustawia się po stronie pluginu. ([Jak działa przekazanie](force-handover.md).)
