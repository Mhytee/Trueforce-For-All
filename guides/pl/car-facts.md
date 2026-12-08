---
lang: pl
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Dane samochodu

Dane samochodu to to, co jest prawdą o samochodzie, którym jedziesz: jego nazwa, układ silnika, miejsce, gdzie zaczyna się jego czerwone pole. Należą do samochodu, a nie do presetu, i są na górze pluginu.

Czytają je trzy rzeczy. **Puls silnika** buduje swój wzorzec zapłonu z układu, **Brzęczenie czerwonego pola** odzywa się, gdy wchodzisz w czerwone pole, a twoje **Diody obrotów** zapalają się aż do niego.

## Skąd biorą się liczby

Niektóre gry same podają pluginowi te szczegóły. Dla gier, które tego nie robią, plugin ma własną listę samochodów. To, czego nadal brakuje, może pochodzić z tego, co wpisali inni, a jeśli nigdzie nie ma odpowiedzi, plugin zgaduje na podstawie obrotów, których używa samochód.

Wiersz obok wartości mówi, skąd ona pochodzi: z gry, od społeczności albo z szacunku. Wartość ustawiona przez ciebie nie ma etykiety, bo już ją znasz.

## Co możesz ustawić

- **Nazwa samochodu.** Dla samochodów, które gra nazywa słabo albo wcale.
- **Silnik.** Układ, od jednego cylindra po czterowirnikowy. Auto wybiera zwykły wariant dla danej liczby cylindrów.
- **Czerwone pole.** Gdzie obrotomierz robi się czerwony i zmieniłbyś bieg w górę. **Ustaw** je zapisuje.
- **Czerwone pole dla biegów.** Dla samochodów, które chcą sygnału zmiany biegu w innym miejscu na niektórych biegach. Edytor widać, gdy plugin jest w trybie **Zaawansowany**, z przełącznikiem na górze karty **Efekty** ([jak działa](tuning-effects.md)), a samochód, który ma już zapisane wartości dla biegów, pokazuje go też w trybie Prosty.

Najpierw pojeździj chwilę tym samochodem. Plugin rozpoznaje silnik z telemetrii i przypina twoją odpowiedź do tego silnika, więc samochód w kilku wersjach zachowuje własne dane dla każdej z nich.

## Uzupełnianie pomaga wszystkim

Ustawienie wartości proponuje ją społeczności, a następna osoba, która pojedzie tym samochodem, dostanie ją bez wysiłku. Właśnie stąd w ogóle wzięły się odpowiedzi społeczności. Przy wyłączonych funkcjach społeczności zostaje na twoim komputerze.
