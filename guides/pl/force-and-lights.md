---
lang: pl
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Gdzie działają diody obrotów i ekran

Diody obrotów i ekran twojej kierownicy działają w jednych grach, a w innych nie, a czasem plugin w ogóle ich nie rusza. Oto, co o tym decyduje.

## Dzielenie kierownicy z grą

Twoja kierownica słucha w dwóch miejscach. Force feedback, pasek świateł i ekran przychodzą jednym połączeniem. Trueforce przychodzi własnym.

Gdy na połączeniu Trueforce jest wartość siły, kierownica ją preferuje i ignoruje każdą siłę wysyłaną drugim kanałem. Gra dalej wysyła swój FFB, a kierownica dalej go odbiera, tylko ignoruje go na rzecz sygnału Trueforce.

Na tym polega cały trik. Plugin czyta to, co wysyła gra, wkłada to do Trueforce, dokłada na wierzch własne efekty i nigdy nie musi walczyć z grą o kierownicę.

Ta metoda działa we wszystkich grach, o ile same nie wysyłają sygnału Trueforce.

## Dlaczego diody są trudną częścią

Siła z gry nadal dociera do kierownicy, mimo że jest ignorowana. Jeśli wyślemy polecenie dla diod albo ekranu, gdy do kierownicy dociera siła, force feedback urywa się na mniej więcej półtorej sekundy.

To, że Trueforce jest preferowaną siłą, tu nie pomaga. Liczy się to, czy siła z gry w ogóle jeszcze dociera.

Pytanie nie brzmi więc, czy nasza siła wygrywa. Tylko czy to połączenie jest ciche.

## Gdzie twoje diody będą działać

Dwie sytuacje uciszają to połączenie i właśnie w nich plugin steruje twoimi diodami:

- **[FFB z telemetrii](telemetry-ffb.md)**, gdzie plugin buduje siłę, a gra nie wysyła żadnej.
- **[Przekazanie siły](force-handover.md)**, gdzie symulator przekazuje swoją siłę pluginowi zamiast kierownicy. iRacing, RaceRoom, Le Mans Ultimate oraz Assetto Corsa przez CSP Bridge.

W każdym innym przypadku plugin zostawia twoje diody tak, jak są, zamiast odbierać ci czucie samochodu. Ustawienie pojedynczego wzoru to co innego: to jeden zapis, a nie ciągły strumień, więc kolory samochodu mogą trafić nawet do gry, w której diody obrotów pozostają ciemne. Wzory wymagają kierownicy z programowalnym paskiem: G PRO i RS50 go mają, pasek G923 ma stały wygląd.

## Nad czym pracujemy

Nad sposobami dotarcia do diod i ekranu bez przechodzenia w ogóle przez zatłoczone połączenie, w tym nad własnym sterownikiem trasowania USB i pośredniczącym urządzeniem kierownicy. Nic nie jest jeszcze gotowe do ogłoszenia.
