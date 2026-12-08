---
lang: pl
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Gry z natywnym Trueforce

Kilka gier ma Trueforce na PC wbudowane. Plugin domyślnie przechodzi w nich na **Tylko Lightsync**, zamiast walczyć z grą o ten sam kanał kierownicy.

Możesz przejąć kontrolę od gry, jeśli wolisz sam dostroić odczucia, zamiast akceptować to, co gra ma na sztywno: wyłącz własne Trueforce gry, a potem ustaw tryb na górze panelu na **Normalny**.

> [!WARNING]
> Suwak na 0 to nie jest wyłączenie. Kilka z tych gier utrzymuje API Trueforce aktywne nawet przy zerze. Plugin widzi ten strumień w przechwytywaniu USB: jeśli nadal tam jest, gdy wybierzesz **Normalny**, plugin wraca na czas sesji do Tylko Lightsync, zamiast piszczeć obok niego, a panel statusu o tym mówi. Kierownicę oddaje tylko prawdziwy przełącznik albo ustawienie w konfiguracji.

Gdzie istnieje prawdziwy wyłącznik:

- iRacing: `loadTrueForceAPI=0` w `app.ini` ([pełna konfiguracja](iracing-setup.md))
- Dirt Rally 2.0: przełącznik Trueforce w grze
- GRID (2019): przełącznik Trueforce w grze
- Automobilista 2: opcja uruchamiania Steam `disableTF`
- Le Mans Ultimate: **Vendor Specific Force Feedback** na Off, w Settings > Controls > Force Feedback ([pełna konfiguracja](lmu-setup.md))

Assetto Corsa Competizione, EVO i Rally mają suwak i żadnego wyłącznika, który ktokolwiek by znalazł, więc plugin w nich nie wchodzi w drogę. Zwykłe Assetto Corsa w ogóle nie należy do tych gier: nie ma Trueforce, więc plugin działa tam normalnie i czyta jego telemetrię bezpośrednio.

Pełna tabela, łącznie z tytułami, których nikt jeszcze nie testował, jest w [README na GitHubie](https://github.com/Mhytee/Trueforce-For-All#readme).
