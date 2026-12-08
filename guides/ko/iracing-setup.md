---
lang: ko
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# iRacing

이것으로 iRacing에서 플러그인의 효과, 레브 라이트, 휠 화면이 켜집니다. 포스는 iRacing 자체의 것 그대로입니다. 시뮬레이터가 계속 계산하고, 플러그인이 그것을 휠에 전달합니다.

설정하기 전까지 플러그인은 iRacing에서 **Lightsync 전용**으로 머물며 시뮬레이터를 건드리지 않습니다. 패턴을 받을 수 있는 라이트가 있는 휠이라면, 타고 있는 차량에 맞춰 그 패턴은 설정합니다. 네 단계, 한 번만 하면 됩니다.

1. iRacing을 닫은 상태에서 `Documents\iRacing\app.ini`를 열고 `loadTrueForceAPI=0`으로 설정하세요.
2. iRacing을 시작하고 옵션에서 포스 피드백을 **끄기**로 하세요. 강도 숫자는 그대로 두세요. 플러그인이 그 숫자를 읽어 시뮬레이터의 포스를 그만큼 조절하므로, 0이면 휠이 죽은 듯 움직이지 않습니다.
3. 패널 맨 위의 모드를 **일반**으로 설정하세요.
4. FFB 탭에서 **iRacing 포스 피드백 넘겨받기**를 체크하세요. ([하는 일](force-handover.md))

그 뒤에도 휠이 조용하다면 iRacing의 두 스위치(1단계와 2단계) 중 하나가 아직 켜져 있습니다.

같은 탭에는 iRacing용으로 차량 조향 한계에서의 소프트 락과 연석 충격 완화도 있으며, 둘 다 기본으로 켜져 있고 각각 자체 강도가 있습니다.

## MAIRA를 함께 쓸 때

MAIRA와 TF4ALL을 동시에 실행하는 것은 지원하지 않습니다. MAIRA를 닫은 다음, 준비가 되면 모드를 **일반**으로 설정하세요.

둘을 함께 작동시키려면 MAIRA 쪽에서 변경이 필요합니다. MAIRA 작성자에게 변경을 제안했으며 답을 기다리고 있습니다.
