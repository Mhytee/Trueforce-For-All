---
lang: ko
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Le Mans Ultimate

Le Mans Ultimate은 자신이 계산한 스티어링 토크를 공유 메모리로 공개합니다. 이것을 켜면 플러그인이 그 토크를 읽어 직접 휠로 전달하고 그 위에 효과를 더하며, 레브 라이트와 휠 화면이 더 이상 포스를 끊지 않습니다.

세 단계:

1. 게임에서 **Settings > Controls > Force Feedback**: **Vendor Specific Force Feedback**을 Off로 설정하세요. 이것은 게임 자체의 Trueforce이며, 켜져 있는 동안 플러그인은 ‘Lightsync 전용’으로 물러납니다. 포스 피드백 강도와 효과는 그대로 두어도 됩니다.
2. **Settings > Wheel and Pedals > Calibration**: **Use LEDs**를 끄세요. 그러면 게임이 휠의 라이트를 더 이상 구동하지 않고, 플러그인의 레브 라이트와 화면이 쓸 수 있게 됩니다.
3. FFB 탭에서 **Le Mans Ultimate 포스 피드백 넘겨받기**를 체크하세요. ([하는 일](force-handover.md))

SimHub를 게임보다 먼저 시작하세요. 라이트나 화면이 아무것도 하지 않는다면 보통 이것이 원인입니다.

SimHub가 게임을 읽고 있어야 합니다. SimHub의 Games 페이지에서 Le Mans Ultimate이 구성됨으로 표시되어야 합니다. SimHub는 게임에 설치하는 플러그인을 통해 게임을 읽으며, 그것이 없으면 플러그인은 일시 정지 때처럼 휠을 놓아 둔 상태로 유지합니다.

## 강도 맞추기

깨끗한 랩을 두어 바퀴 달리세요. FFB 탭의 **차량 최대 포스** 옆 **자동** 버튼에 숫자가 나타나면 누르세요. 그것은 차량이 낸 최대치를 Nm로 나타낸 것이며, 차량마다 따로 저장됩니다. 차량을 더 무겁게 느끼게 하려면 조금 내리고, 더 가볍게 하려면 올리세요.

패널을 열지 않고 바꾸려면 ‘조작’ 탭에서 **자동 포스**와 **최대 포스 올리기**, **최대 포스 내리기**를 아무 컨트롤에나 할당하세요. ([할당할 수 있는 것](bindings.md))

## 소프트 락

게임이 휠의 회전각을 보고하지 않으므로, 플러그인은 차량마다 안정적인 코너링의 처음 몇 초 동안 차량의 조향 한계가 휠 회전 범위의 어디에 오는지 측정합니다. 그것이 자리 잡기 전까지 휠은 한계를 넘어 자유롭게 돌아갑니다.

## 정차 중인 휠

이 방식에서는 게임의 정차 저항이 사라지므로 플러그인이 자체 저항을 더합니다. 정차 중에는 단단하고, 속도가 붙으면 사라집니다. FFB 탭의 **정지 마찰**에서 조정하고, 센터로 당기는 힘도 원한다면 그곳에서 **정지 스프링**도 체크하세요.

## 되돌리기

체크를 해제하세요. Vendor Specific Force Feedback이 계속 꺼져 있으면 Le Mans Ultimate은 이전처럼 USB 캡처로 돌아갑니다.
