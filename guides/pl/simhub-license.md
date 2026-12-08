---
lang: pl
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Czy muszę płacić za SimHub?

Nie. SimHub jest darmowy, a plugin działa bez licencji.

Licencja zmienia **częstotliwość telemetrii**. W grach, których plugin nie czyta bezpośrednio, liczby przychodzą przez SimHub, a bez licencji ten strumień działa z częstotliwością 10 Hz. Każdy efekt jest budowany z tych liczb, więc przy 10 Hz przychodzą one widocznymi skokami, a odczucia wychodzą topornie. Licencja podnosi to do 60 Hz, co jest dużym krokiem naprzód.

Assetto Corsa, gry Forza i Farming Simulator plugin może czytać bezpośrednio, z ich własną częstotliwością, i tam licencja nie ma znaczenia. Dwie z nich trzeba najpierw skonfigurować:

- Forza wysyła telemetrię dopiero wtedy, gdy [Data Out jest włączone i skierowane do pluginu](forza-setup.md). Do tego czasu plugin korzysta ze strumienia SimHub, razem z częstotliwością zależną od licencji.
- Farming Simulator z tego samego powodu potrzebuje zainstalowanego [moda TF4ALL Enhanced Telemetry](farming-sim.md).

Assetto Corsa nie potrzebuje do tego niczego: jest czytane bezpośrednio, gdy tylko gra wystartuje.

iRacing jest pośrodku. Siła na kierownicy, którą przekazuje, trafia do pluginu z momentu publikowanego przez sam symulator, więc przekazanie i efekty na nim działają w każdym przypadku. Reszta jego liczb nadal przychodzi przez SimHub, więc licencja podnosi je dokładnie tak samo jak gdzie indziej. To samo dotyczy RaceRoom i Le Mans Ultimate.
