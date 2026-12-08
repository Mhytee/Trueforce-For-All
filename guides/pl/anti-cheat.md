---
lang: pl
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Czy to jest bezpieczne dla anti-cheatów?

Tak. W każdym symulatorze obsługiwanym przez TF4ALL plugin działa całkowicie poza grą. **Nigdy** nie wstrzykuje kodu, nie czyta ani nie zapisuje pamięci gry i w żaden sposób nie podpina się pod grę.

Co robi zamiast tego:

- Rozmawia z twoją kierownicą przez USB.
- Czyta telemetrię, którą gra i tak nadaje, przez SimHub, pamięć współdzieloną albo UDP.
- Przechwytuje dźwięk gry przez własny loopback Windows.

Wyłączenie natywnego Trueforce gry, jeśli tego chcesz, odbywa się przez edycję pliku konfiguracyjnego albo przełączenie ustawienia przed uruchomieniem. Nigdy przez ingerencję w działającą grę.

Most do Assetto Corsa to skrypt Custom Shaders Patch, ładowany przez CSP tak samo jak jego własne poprawki FFB. Plugin nigdy nie dotyka procesu gry, a Assetto Corsa nie ma anti-cheata.

Mod telemetrii do Farming Simulator działa tak samo: to zwykły mod, który zaznaczasz na własnej liście modów gry i który wysyła fizykę, której gra inaczej nie publikuje. Żadnego z nich nie wstrzykuje plugin: mod ładuje gra ze swojej listy modów, skrypt ładuje CSP i nic nie sięga do działającego procesu.
