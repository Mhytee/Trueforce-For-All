---
lang: pl
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Efekty są za słabe

Pokrętło na kierownicy przestaje cokolwiek robić, gdy plugin steruje Trueforce. Kiedy przejmujemy ten strumień, własne skalowanie intensywności kierownicy wypada z obiegu, więc podkręcenie go niczego nie zmienia i skręcenie w dół też nie.

Całą intensywność ustawia się zamiast tego w pluginie i można ją przypisać do dowolnego elementu sterowania, więc nigdy nie musisz otwierać panelu tylko po to: zobacz [co możesz przypisać](bindings.md).

W samym panelu:

- Najpierw **Wzmocnienie główne**, bo podnosi wszystko naraz.
- Potem **wzmocnienie poszczególnych efektów**, których chcesz więcej.

G923 ma przekładnię zębatą i z natury jest cichszy niż G PRO i RS50, więc zwykle potrzebuje większego wzmocnienia niż one.

Jeśli przy wysokim wzmocnieniu głównym nadal jest płasko, problem może w ogóle nie dotyczyć wzmocnienia: zobacz [Force feedback: bez życia, słaby albo cichy](ffb-not-working.md) na wypadek, gdy własnej siły gry nie ma wcale, a nie jest tylko cicha.
