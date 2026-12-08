---
lang: pl
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Forza

Forza wysyła telemetrię **tylko w jedno miejsce**. Żeby plugin działał najlepiej, tym miejscem musi być plugin, a nie SimHub.

Skierowana prosto do pluginu, telemetria niesie drobniejszą teksturę nawierzchni, odczucie lotu i dość danych, by działało [FFB z telemetrii](telemetry-ffb.md). Przez SimHub plugin nadal działa, tylko ma mniej materiału do pracy.

## Skieruj Forzę do pluginu

1. W Forzy otwórz **Settings**, potem **HUD and Gameplay** i znajdź **UDP Race Telemetry**.
2. Włącz **Data Out** (ON).
3. Ustaw **DATA OUT IP ADDRESS** na `127.0.0.1`.
4. Ustaw **DATA OUT IP PORT** tak samo jak pole **Port** w ustawieniach telemetrii UDP pluginu, na karcie „Ustawienia”. To `5300`, chyba że go zmieniłeś.

Gdy zadziała, wiersz **Stan** zacznie liczyć pakiety. Jeśli zostaje na zerze, otwórz **Nie przychodzą pakiety?**, gdzie są poprawki po kolei.
