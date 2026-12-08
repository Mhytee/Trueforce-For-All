---
lang: pl
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Force feedback: bez życia, słaby albo cichy

Zacznij od **Uruchom autotest** na karcie „Ustawienia”. Autotest wysyła testowe brzęczenie, pokazuje, co dociera do kierownicy, i na końcu wskazuje jeden problem, który blokuje najbardziej. To, co poczujesz podczas tego brzęczenia, powie ci, który z poniższych przypadków dotyczy ciebie.

## Czujesz nasze efekty, ale w grze kierownica jest bezwładna

To wskazuje na [USBPcap](usbpcap.md). Przechwytuje on force feedback gry z magistrali USB. Gdy nie przechwytuje, siła z gry nigdy nie dociera do kierownicy, docierają tylko nasze efekty.

1. Uruchom SimHub jako administrator, używając własnego ustawienia SimHub **Run as administrator** zamiast klikać plik exe prawym przyciskiem, a potem uruchom SimHub ponownie.
2. Uruchom ponownie komputer, jeśli USBPcap był dopiero co zainstalowany. Jego sterownik przechwytywania podłącza się przy starcie systemu.
3. Zamknij G HUB z zasobnika systemowego. Może przechwytywać force feedback kierownicy.
4. Sprawdź, czy force feedback samej gry jest włączony i czy w grze wybrana jest ta kierownica.
5. Podłącz kierownicę ponownie albo przełóż ją do portu USB 2.0 z tyłu płyty głównej zamiast do huba lub portu na przednim panelu.

Jeśli karta „Ustawienia” mówi, że USBPcap w ogóle nie ma, przycisk **Zainstaluj ponownie** obok uruchamia dołączony instalator.

## Kierownica jest bezwładna, a [FFB z telemetrii](telemetry-ffb.md) jest włączone w tej grze

Wtedy siłę budujemy my, a budujemy ją z telemetrii. Jeśli telemetria nie dociera do pluginu, nie ma czego wysłać i kierownica robi się lekka razem z efektami.

Gdy telemetria przestaje docierać do pluginu, karta FFB o tym mówi i proponuje przycisk **Skonfiguruj**. Albo skieruj telemetrię gry do pluginu, albo wyłącz FFB z telemetrii w tej grze i przepuść force feedback samej gry.

## Nie czujesz niczego

Wtedy plugin nie steruje kierownicą.

1. Sprawdź, czy tryb na górze panelu to **Normalny**, a nie „Wyłączony” ani „Tylko Lightsync”. Plugin sam przechodzi na „Tylko Lightsync”, gdy gra równolegle przesyła własne Trueforce; mówią o tym okienko i bursztynowa linia pod statusem, a rozwiązanie jest w poradniku [Gry z natywnym Trueforce](native-trueforce.md).
2. Zamknij G HUB całkowicie z zasobnika systemowego. Gdy jest otwarty, zajmuje kierownicę.
3. Odłącz kierownicę i podłącz ją z powrotem.
4. W G923 w wersji na PlayStation otwórz raz G HUB, aby przywrócić kierownicę do trybu PC, a potem znów go zamknij. Ta kierownica może wypaść z trybu PC po ponownym uruchomieniu lub ponownym podłączeniu.
5. Uruchom ponownie SimHub, a potem sprawdź, czy Diagnostyka na karcie „Ustawienia” pokazuje, że kierownica jest wykryta.

Jeśli kierownica reaguje, ale wszystko wydaje się słabe, to inny problem: zobacz [Efekty są za słabe](weak-effects.md).
