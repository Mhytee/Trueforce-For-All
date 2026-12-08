---
lang: pl
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Wzory świateł

## Tworzenie i zmiana wzorów

Na karcie **LIGHTSYNC i OLED** obok wyboru wzoru są **Edytuj** i **Nowy**. Każdy z nich otwiera poniżej **Edytor wzorów**, a zwinięcie jego nagłówka znowu go chowa. Czterech wbudowanych przebiegów kierownicy nie da się zmienić, więc **Edytuj** przy jednym z nich otwiera twoją kopię, która wypełnia się tak samo.

## Twoje pięć pierwszych wzorów zapisuje się w samej kierownicy

Przenieś wzór do pierwszej piątki, zmień ich kolejność albo edytuj jeden, który już tam jest, a kierownica zaktualizuje się odpowiednio. Wzory zostają w kierownicy przy zamkniętym SimHub i w innych grach. Jeśli kierownica ma wzór, którego nie ma na twojej liście, na przykład zmieniony w G HUB, zostaje on dodany do listy w tym miejscu, a nie nadpisany.

## Reszta biblioteki wymaga otwartego SimHub

Kierownica sama trzyma tylko pięć wzorów. Żeby przełączać rozszerzoną bibliotekę, przypisz **Następny wzór obrotów** do dowolnego elementu sterowania, który widzi SimHub; przypisanie jest na karcie „Sterowanie” razem ze [wszystkim innym, co warto przypisać](bindings.md). Bez przypisania biblioteka i tak działa. Po prostu zmieniasz wzory w panelu.

## Kierownica może sama dopasować się do samochodu, którym jedziesz

Zaznacz **Dopasuj kierownicę do prowadzonego samochodu**, a przy objętych samochodach kierownica po wejściu do auta przyjmie kolory i kierunek wypełniania prawdziwego samochodu. Samochód bez wpisu zachowuje wybrany przez ciebie wzór. [Skąd pochodzą dane i co jeszcze ustawiają](lovely-car-data.md).

## Poprawne kolory na wieńcu

Trzy kolory w diodzie LED nie świecą równie jasno, więc kolor, który wygląda dobrze na ekranie, na wieńcu może wyglądać jak coś innego. Plugin koryguje to w sekcji Korekta kolorów, w trybie Zaawansowany. Jest wstępnie ustawiona, ale można ją ręcznie dopasować do twojej kierownicy. Działa przez przyciemnianie kanałów kolorów zamiast ich wzmacniania, więc dokładność kosztuje trochę jasności.

## Dostrajanie do twojej kierownicy

Sekcja Korekta kolorów ma przyciski **Pokaż żółty** i **Pokaż biały**, które zapalają wszystkie dziesięć diod w dwóch kolorach najszybciej zdradzających zabarwienie. Oceniaj na wieńcu, a nie na ekranie, i przesuwaj o kilka procent naraz.

1. Naciśnij **Pokaż żółty**. Wygląda na zielony albo limonkowy? Obniżaj suwak **Zielony**, aż będzie wyglądał na żółty.
2. Naciśnij **Pokaż biały**. Przyłóż kartkę papieru obok wieńca i porównaj.
3. Biały wygląda na niebieski albo cyjanowy? Obniż suwak **Niebieski**.
4. Biały wygląda na różowy albo ciepły? Obniż suwak **Czerwony**. Jeśli przez to inny kanał będzie najwyżej, nic się nie stało; zmienia się tylko to, które kolory płacą za korektę.
5. Sprawdzaj ponownie po każdej zmianie. Kanał tylko trochę za mocny potrzebuje małej zmiany, a łatwo przesadzić w przeciwne zabarwienie.

Żeby wyłączyć korektę, wyrównaj wszystkie trzy suwaki. Żeby wrócić do ustawień, z którymi plugin jest dostarczany, użyj **Resetuj** zamiast przeciągać je na 100%: wartość ustawiona ręcznie jest zapamiętywana jako twój świadomy wybór, a 100% to wybór jak każdy inny.

## Każdy wzór sam decyduje, czy dostrajanie się stosuje

- **Wł.** Dla kolorów wybranych na ekranie, żeby dotarły do kierownicy, wyglądając tak jak tutaj.
- **Wył.** Dla wzoru zdjętego z kierownicy albo dostrojonego na oko na wieńcu. Te uwzględniają już balans kolorów kierownicy, a podwójne dostrajanie by je zmieniło.
