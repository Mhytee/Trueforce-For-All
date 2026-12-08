---
lang: pl
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Assetto Corsa

Assetto Corsa może przekazać pluginowi własny force feedback. Kierownica jest dokładnie taka, jak ją ustawiłeś, a zmiany Dynamicznego OLED i wzorów LIGHTSYNC działają dalej, nie przerywając siły. Potrzebny jest do tego Custom Shaders Patch (CSP) i mały skrypt, TF4ALL CSP Bridge, który plugin zainstaluje za ciebie. ([Czym jest bridge](csp-bridge.md).)

## Instalacja

Otwórz Ustawienia, znajdź sekcję **Mody do gier** i kliknij **Zainstaluj** przy TF4ALL CSP Bridge. Plugin proponuje też instalację, gdy pierwszy raz zobaczy Assetto Corsa, a poradnik w Pomocy ma ten sam przycisk. Każde z nich robi to samo:

1. Znajduje twoją instalację Assetto Corsa.
2. Kopiuje skrypt bridge do `Assetto Corsa\extension\lua\ffb-postprocess\tf4all`.
3. Wybiera go w FFB Tweaks w CSP.

Najpierw zamknij Content Manager. Trzyma on własną kopię strony FFB Tweaks i zapisuje ją z powrotem na zmiany z zewnątrz, więc plugin odmawia instalacji lub usunięcia skryptu, dopóki Content Manager jest otwarty; zamknij go i kliknij **Ponów**.

Potem raz uruchom ponownie Assetto Corsa, bo CSP czyta swoje skrypty tylko przy starcie. Od tej pory wszystko dzieje się samo: gdy skrypt jest zainstalowany, plugin używa własnej siły gry, a gdy go nie ma, wraca do przechwytywania USB.

Zostaw wzmocnienie force feedbacku w grze tam, gdzie ci odpowiada. Plugin czyta gotową siłę gry (po twoim wzmocnieniu i każdej poprawce FFB w CSP), więc twoje ustawienia przechodzą. Użyj FFBClip albo własnego wyczucia, żeby ustawić wzmocnienie, które wypełnia zakres bez clippingu.

## Jeśli instalacja mówi, że skrypt jest już wybrany

CSP pozwala naraz tylko na jeden skrypt postprocessingu FFB. Jeśli masz już jakiś wybrany i włączony w FFB Tweaks, instalacja się zatrzymuje i zostawia twoją konfigurację nietkniętą (skrypt wybrany, ale wyłączony, się nie liczy). Masz dwie możliwości:

- **Zostaw swój skrypt.** Plugin dalej działa przez swoją zwykłą ścieżkę USB, więc twój force feedback jest w porządku. Po prostu nie dostaniesz w Assetto Corsa korzyści dla OLED i zmiany wzorów.
- **Przejdź na bridge.** W Content Manager otwórz Settings, Custom Shaders Patch, FFB Tweaks i wybierz `tf4all` jako dodatkowy skrypt postprocessingu (albo wyłącz istniejący), a potem kliknij ponownie **Zainstaluj**.

Same poprawki FFB w CSP (efekt podsterowności, tłumiki, tarki i reszta) nie są skryptem postprocessingu. Działają w obu przypadkach, bo plugin czyta siłę po ich zastosowaniu.

## Usuwanie

**Usuń** w sekcji Mody do gier kasuje skrypt z Assetto Corsa i odznacza go w FFB Tweaks w CSP. Twój force feedback dalej działa przez przechwytywanie USB. Skrypt przestaje się ładować przy następnym uruchomieniu gry.

## Instalacja ręczna

Jeśli plugin nie znajdzie twojej instalacji Assetto Corsa (na przykład kopii spoza Steam), zainstaluj skrypt ręcznie:

1. Pobierz folder `tf4all` z [projektu na GitHubie](https://github.com/Mhytee/Trueforce-For-All), z `gamemods/AssettoCorsaCsp`, i skopiuj go do `Assetto Corsa\extension\lua\ffb-postprocess`.
2. W Content Manager otwórz Settings, Custom Shaders Patch, FFB Tweaks i wybierz `tf4all` jako dodatkowy skrypt postprocessingu.
3. Rozpocznij sesję i jedź.
