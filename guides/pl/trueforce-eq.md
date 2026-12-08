---
lang: pl
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Trueforce EQ

Niektóre częstotliwości sprawiają, że rig grzechocze, przycisk brzęczy albo mocowanie dzwoni, a innych twoja kierownica prawie nie oddaje. Trueforce EQ tłumi albo podbija wibracje pluginu na wybranych przez ciebie częstotliwościach, we wszystkich efektach naraz.

## Gdzie to jest

Na karcie **Efekty** przełącz na **Zaawansowany** i otwórz **Trueforce EQ** pod **Wzmocnienie główne**.

To jedna krzywa dla twojej kierownicy i rigu, a nie część presetu, więc idzie za tobą do każdej gry i każdego samochodu. Kształtuje tylko wibracje pluginu; własny force feedback gry pozostaje nietknięty. Na start jest **Czysty bas** (zobacz Presety niżej). Wybierz **Płaska**, żeby niczego nie zmieniać.

## Poskramianie grzechotania

1. Jedź albo naciśnij **Test** przy efekcie, który wywołuje grzechotanie.
2. Obserwuj wykres. Niebieskie słupki to to, co kierownica dostaje w tej chwili, a blada linia to to, co dostawałaby bez EQ. Grzechotanie zwykle widać jako słupek wyższy od sąsiadów.
3. Kliknij dwukrotnie wykres w tym miejscu, żeby dodać tam punkt, albo naciśnij **Dodaj pasmo**.
4. Przeciągaj punkt w dół, aż grzechotanie ustanie. Przewiń kółkiem nad nim, żeby zmienić jego szerokość: wąski usuwa grzechotanie i zostawia resztę odczuć w spokoju.
5. Pojedź jeszcze raz. Jeśli efekt wydaje się teraz cienki, cięcie jest za szerokie albo za głębokie.

Podbijanie działa tak samo, przeciągając w górę, dla zakresu, który kierownica oddaje słabo. Rób to delikatnie: duże podbicie może obudzić grzechotanie, którego wcześniej nie było.

## Rodzaje punktów

- **Dzwon** podbija albo tłumi wokół jednej częstotliwości. Większość poprawek to dzwon.
- **Półka niskich** i **Półka wysokich** podnoszą albo obniżają wszystko poniżej albo powyżej punktu.
- **Obcięcie niskich** i **Obcięcie wysokich** usuwają wszystko poniżej albo powyżej punktu. Obcięcie zaparkowane na krawędzi wykresu jest wyłączone, dopóki go nie przeciągniesz do środka. **Nachylenie** ustawia, jak stromo opadają.

Tabela pod wykresem wymienia każdy punkt z jego liczbami, jeśli wolisz wpisywać niż przeciągać. Każdy można tam wyłączyć bez utraty wartości.

## Presety

Lista nad wykresem zaczyna się od **Płaska** i **Czysty bas**. Płaska nic nie zmienia. Czysty bas napina dół: usuwa dudnienie zbyt niskie, żeby je czuć, tnie zamulone pasmo wokół 200 Hz i wysuwa naprzód teksturę nad nim.

**Zapisz…** zachowuje twoją własną krzywą na liście za wbudowanymi. Zmień preset, a będzie pokazany jako edytowany, dopóki go nie zapiszesz albo nie wybierzesz ponownie.

## Klawisze

Strzałki przesuwają wybrany punkt, z Shift o większe kroki. Alt i przeciąganie zmienia szerokość dzwonu. Delete albo prawy przycisk myszy usuwa punkt, a Ctrl+Z albo **↶** cofa.

Odznacz **Trueforce EQ**, żeby go pominąć. Krzywa zostaje zachowana na czas, gdy znów go włączysz.
