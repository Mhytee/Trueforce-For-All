---
lang: ko
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# 포스 핸드오버

일부 시뮬레이터는 자신이 계산한 스티어링 포스를 공개합니다. 그런 경우 플러그인은 USB 연결에서 캡처하는 대신 그 포스를 읽어 Trueforce를 통해 휠로 전달합니다. 느낌은 시뮬레이터 본래의 것이 그대로 유지되고, 그 위에 플러그인의 효과가 더해집니다.

이것은 플러그인이 스티어링 포스를 직접 만드는 [텔레메트리 기반 FFB](telemetry-ffb.md)와 반대입니다. 둘 다 FFB 탭에 있으며, 탭의 문구는 지금 플레이 중인 게임에 맞춰 바뀝니다.

## 작동하는 곳

- **iRacing**: 자체 포스 피드백을 꺼도 스티어링 토크를 계속 공개합니다. [설정](iracing-setup.md).
- **RaceRoom**: 스티어링 포스를 텔레메트리로 공개합니다. [설정](raceroom-setup.md).
- **Le Mans Ultimate**: 스티어링 샤프트 토크를 공유 메모리로 공개합니다. [설정](lmu-setup.md).
- **Assetto Corsa**: [TF4ALL CSP Bridge](csp-bridge.md)를 통해, 게임 내 게인과 모든 CSP 조정을 거친 게임의 최종 포스를 넘겨줍니다. [설정](assetto-corsa-setup.md).

## 넘겨받는 이유

휠의 다른 기능을 제어할 수 있게 됩니다. 레브 라이트와 Dynamic OLED는 게임의 포스와 하나의 통로를 공유하므로, 평소처럼 쓰면 포스가 끊깁니다. 플러그인이 포스를 전달하면 끊길 것이 없습니다. [이유](force-and-lights.md).

## 설정은 시뮬레이터마다 다르며 그대로 옮길 수 없습니다

iRacing에서는 강도를 0으로 **설정하지 마세요**. 플러그인이 그 숫자를 읽기 때문에 0이면 휠이 죽은 듯 움직이지 않습니다. 포스 피드백을 끄고 숫자는 그대로 두세요.

RaceRoom에서는 포스 피드백을 사용 안 함으로 하세요. 강도 슬라이더는 그대로 두어도 됩니다.

Le Mans Ultimate에서는 Vendor Specific Force Feedback을 Off로 설정하고 강도는 그대로 두세요.

다른 시뮬레이터의 설정을 재사용하지 말고 해당 시뮬레이터 전용 설정 가이드를 따르세요.
