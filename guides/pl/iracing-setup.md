---
lang: pl
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# iRacing

To włącza efekty pluginu, diody obrotów i ekran kierownicy w iRacing. Siła pozostaje własną siłą iRacing: symulator nadal ją oblicza, a plugin dostarcza ją do kierownicy.

Dopóki tego nie skonfigurujesz, plugin w iRacing zostaje na **Tylko Lightsync** i nie rusza symulatora. Na kierownicy, której diody przyjmują wzór, nadal ustawia ten wzór pod samochód, którym jedziesz. Cztery kroki, jeden raz:

1. Przy zamkniętym iRacing otwórz `Documents\iRacing\app.ini` i ustaw `loadTrueForceAPI=0`.
2. Uruchom iRacing i w opcjach ustaw jego force feedback na **wył.** Liczbę siły zostaw tak, jak jest: plugin odczytuje tę liczbę i skaluje nią siły symulatora, więc 0 da ci martwą kierownicę.
3. Ustaw tryb na górze panelu na **Normalny**.
4. Na karcie FFB zaznacz **Przejmij force feedback w iRacing**. ([Co to robi](force-handover.md).)

Jeśli kierownica potem nadal milczy, jeden z dwóch przełączników iRacing (kroki 1 i 2) jest wciąż włączony.

Na tej samej karcie są też dla iRacing soft lock na granicy skrętu samochodu i łagodzenie uderzeń o tarki, oba domyślnie włączone, każde z własną siłą.

## Używanie MAIRA

Jednoczesne uruchamianie MAIRA i TF4ALL nie jest obsługiwane. Zamknij MAIRA, a potem ustaw tryb na **Normalny**, gdy będziesz gotowy.

Do współpracy obu potrzebne są zmiany po stronie MAIRA. Zaproponowaliśmy je autorowi MAIRA i czekamy na odpowiedź.
