---
lang: pl
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Ekran kierownicy

Mały ekran na środku kierownicy może pokazywać prędkość, bieg i deltę okrążenia, żebyś je odczytał, nie odrywając wzroku od drogi. Jest na karcie „LIGHTSYNC i OLED”, pod **Pokazuj telemetrię na ekranie kierownicy**, w G PRO i RS50.

## Twój ekran do jazdy

Jedenaście gotowych ekranów obejmuje zwykłe zestawienia: prędkość nad biegiem, bieg nad prędkością, jedno z nich osobno, z etykietą albo bez, oraz wersje z deltą okrążenia. Prędkość jest w km/h albo mph.

**Zbuduj własny** otwiera ekran do edycji. Najpierw wybierz układ, bo to kierownica decyduje, jak duży jest każdy slot i gdzie się znajduje: dwa obok siebie z jednym ogromnym, dwa jeden nad drugim, cztery wiersze albo układy ze wskaźnikiem. Potem wypełnij każdy slot biegiem, prędkością, deltą okrążenia, pozycją, okrążeniem z całości, czasem ostatniego okrążenia albo własnym tekstem. Slot ze wskaźnikiem może pokazywać gaz, hamulec, sprzęgło, hamulec ręczny, obroty, siłę wyjściową, teksturę Trueforce, przyczepność przodu albo tyłu lub skręt.

**Nic** zostawia podczas jazdy własny wyświetlacz kierownicy, a wszystko opisane niżej nadal ma swoją chwilę.

## Chwile

Cokolwiek jest wyświetlane, ekran ustępuje miejsca rzeczom, które warto zauważyć:

- **Zmiana biegu**, z błyskiem wrzuconego biegu, duża z prędkością obok albo na środku z etykietą.
- **Ukończone okrążenie**, gdy przekraczasz linię. Rekord osobisty dostaje czas tylko dla siebie; każde inne okrążenie dostaje czas z deltą pod spodem.
- **Powitanie** twoimi słowami, gdy ekran pojawia się pierwszy raz po każdym uruchomieniu SimHub.

Wszystkie trzy są na początku włączone. W trybie Zaawansowany każde można wyłączyć, a powitanie zmienić.

Ekran informuje też o działaniu pluginu: wczytaniu presetu, wzmocnieniu zmienionym przypisanym przyciskiem, automatycznej sile ustalonej dla samochodu. Każde zajmuje ekran na chwilę i od razu go oddaje.

**OLED kierownicy dalej** i **OLED kierownicy wstecz** przechodzą przez strony z dowolnego elementu sterowania, do którego je przypiszesz. ([Co możesz przypisać](bindings.md))

## Gdzie to działa

Ekran działa wszędzie tam, gdzie działają twoje diody obrotów, z tego samego powodu: oba trafiają do kierownicy kanałem, którego używa force feedback gry. [Dlaczego i w których grach](force-and-lights.md).
