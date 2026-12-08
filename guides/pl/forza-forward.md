---
lang: pl
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Przekazywanie telemetrii Forzy do SimHub

## Żeby SimHub też dalej działał

Ponieważ Forza wysyła dane tylko w jedno miejsce, skierowanie jej do pluginu oznacza, że telemetria przestaje docierać do SimHub. Dashboardy, bass shakery ShakeIt, wszystko, czym SimHub steruje na podstawie telemetrii Forzy, cichnie.

Przekazywanie to przywraca. Plugin przekazuje każdy odebrany pakiet prosto do SimHub, więc masz bezpośredni strumień **i** wszystko, co SimHub robił wcześniej.

Jedna rzecz nie jest zwykłą kopią. Forza zeruje pakiety podczas powtórek, przewijania i mignięć menu, a SimHub odczytuje to jako rozłączenie gry: dashboardy się resetują, a ShakeIt przebudowuje się w środku sesji. Dlatego przy przerwach krótszych niż piętnaście sekund plugin trzyma w przekazywanej kopii ostatnie znane dane samochodu i silnika, a SimHub działa dalej, jakby nic się nie stało.

1. W SimHub kliknij **Home** na górze lewego paska bocznego. Powinna tam być Forza jako aktywna gra; jeśli nie, kliknij **Change game**. Otwórz **Game config** i zanotuj pokazany port UDP, często `8000`. Tylko go odczytaj, niczego nie zmieniaj.
2. Zaznacz **Przekazuj też do SimHub** w ustawieniach telemetrii UDP pluginu, ustaw host przekazywania na `127.0.0.1`, a port przekazywania na tę liczbę.
3. Pojeździj chwilę i obserwuj wiersz **Przekazano**. Gdy zacznie liczyć pakiety, dashboardy i shakery SimHub wracają.

Zostaw przekazywanie wyłączone, jeśli w Forzie nie używasz SimHub do niczego.
