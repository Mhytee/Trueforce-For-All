---
lang: pl
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Strojenie efektów

Każdy efekt jest fabrycznie dostrojony, więc być może zechcesz ruszać tylko wzmocnienie. Przechodzenie przez nie po kolei to sposób, żeby poznać, jak czuć każdy z nich, i znaleźć tych kilka, które chcesz zmienić.

## Prosty i Zaawansowany

Jeden przełącznik, **Prosty** albo **Zaawansowany**, ustala, ile pluginu widzisz; jest na górze kart **Efekty**, **FFB z telemetrii** i **LIGHTSYNC i OLED**. Prosty pokazuje ustawienia, które zmienia większość ludzi, a Zaawansowany pokazuje wszystko. Świeża instalacja startuje w trybie Prosty.

Na karcie **Efekty** tryb Prosty pokazuje włącznik i wzmocnienie każdego efektu, czyli wszystko, czym rusza większość. Zaawansowany pokazuje też wszystkie elementy sterowania opisane niżej.

Przełączanie nigdy nie zmienia odczuć z kierownicy. Element sterowania, którego nie widzisz, zachowuje swoją wartość i nadal działa, więc wszystko dostrojone w trybie Zaawansowany zostaje dokładnie takie, jak było.

## Po jednym

1. Na karcie **Efekty** wyłącz wszystko oprócz tego, nad którym pracujesz.
2. Wywołaj go. Większość efektów ma obok przycisk **Test**; naciśnij go ponownie, żeby zatrzymać test. Większość testów odtwarza przez efekt, z twoimi ustawieniami, chwilę nagraną na torze, więc reagują na twoje dostrojenie. Jazda nadal jest najwierniejszym sposobem, żeby poczuć efekt.
3. Ruszaj jego **Wzmocnienie**, aż będzie tam, gdzie chcesz.
4. Wyłącz ten, włącz następny i od nowa.

Na koniec włącz je wszystkie z powrotem.

## Pozostałe elementy sterowania

Wzmocnienie to głośność efektu i jest w trybie Prosty. Reszta jest w trybie **Zaawansowany**:

- **Częstotliwość** to jego wysokość: niska czuje się jak ciężar i uderzenie, wysoka jak tekstura i brzęczenie. Najbardziej zmienia charakter efektu, więc to ją warto wypróbować najpierw.
- **Przebieg** to charakter i ma go większość efektów. Sinus jest okrągły i gładki, Prostokąt i Piła mają ostre krawędzie i zgrzytają, Trójkąt jest pośrodku, a Szum to szorstkie kotłowanie bez wysokości.
- **Dolnoprzepustowy** wycina wysokie częstotliwości, zostawiając korpus efektu.
- **Górnoprzepustowy** wycina niskie częstotliwości.
- **Tempo pulsu** to to, jak szybko puls się otwiera i zamyka, a **Długość pulsu** to to, ile z każdego jest wypełnione. Wolno i krótko daje urywany rytm; szybko i pełno daje brzęczenie.
- **Czas trwania** i **Amplituda**, w efektach, które je mają, ustalają, jak długo trwa pojedyncze uderzenie i jak mocno uderza.

Na grzechotanie albo brzęczenie, które przechodzi przez wszystkie efekty naraz, rozwiązanie jest w jednym miejscu, a nie w każdym efekcie: zobacz [Trueforce EQ](trueforce-eq.md).

## Puls silnika

Puls silnika jest budowany z kolejności zapłonu samochodu. Każdy cylinder zapala w swoim miejscu cyklu silnika, więc V8 z wałem crossplane bulgocze nierówno, V-twin zostawia swoją przerwę, a silnik wankla buczy płasko.

Dlatego pierwszą rzeczą do ustawienia jest układ silnika. Ustawia się go na górze pluginu, w **Dane samochodu** aktywnego samochodu, więc idzie za samochodem, gdziekolwiek go zabierzesz. Większość samochodów jest już znana. Lista sięga od jednego cylindra, przez rzędowe dwucylindrowe 180 i 360 stopni, rzędowe szóstki, rzędowe czwórki crossplane, boksery, V6 z równym i nierównym zapłonem, V4 z Twin Pulse Panigale włącznie, V8 crossplane i flat-plane, V10, V12, silniki W i V-twiny w trzech kątach, aż po wankle z maksymalnie czterema wirnikami.

Poza wzmocnieniem i przebiegiem, wszystko w trybie **Zaawansowany**:

- **Ton** jest obliczany z liczby cylindrów i obrotów, więc nie wymaga ustawiania. Suwak przesuwa go w górę albo w dół, jeśli chcesz, żeby silnik był wyżej albo niżej niż w rzeczywistości.
- **Dół pasma** dodaje warstwę, która pomaga niskiemu dudnieniu pozostać obecnym przy wysokich obrotach.
- **Wzmocnienie wysokich obrotów** podnosi wzmocnienie wraz ze wzrostem obrotów, od połowy w górę, żeby górna część zakresu uderzała tak mocno jak dolna.
- **Samochody elektryczne** dostają przytłumiony szum albo ciszę. Prawdziwe auta elektryczne nie są ciche i wiele odtwarza syntetyczny dźwięk, więc szum to zwykły wybór.

## Brzęczenie czerwonego pola

Brzęczenie odzywa się, gdy wchodzisz w czerwone pole, więc jest tylko tak trafne, jak trafne jest czerwone pole. Jeśli pojawia się za wcześnie albo za późno, czerwone pole samochodu ustawia się w tych samych **Dane samochodu** co układ silnika.

**Przesunięcie czerwonego pola** w trybie **Zaawansowany** to preferencja na wierzchu. Ujemne odpala brzęczenie przed czerwonym polem jako wczesny sygnał zmiany biegu, dodatnie po nim, a 0 dokładnie na nim.

## Presety i udostępnianie

**★ Zapisz** na górze panelu zapisuje twoje dostrojenie do aktywnego presetu gry, a **Zapisz jako nowy…** zachowuje je pod własną nazwą. Wiersz samochodu obok robi to samo dla samochodu, którym jedziesz, więc jeden samochód może mieć własne odczucia bez ruszania presetu gry.

Przycisk udostępniania obok oferuje preset społeczności, a na karcie **Presety** przeglądasz to, co udostępnili inni. Twoje własne presety też tam są, gotowe do zmiany nazwy, duplikowania, ustawienia jako domyślne dla gry albo przeniesienia do pliku i z pliku.
