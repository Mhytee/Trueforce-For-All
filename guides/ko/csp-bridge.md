---
lang: ko
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# TF4ALL CSP Bridge

TF4ALL CSP Bridge는 Assetto Corsa 안에서 실행되며 게임의 포스 피드백을 플러그인에 직접 넘겨주는 작은 스크립트입니다. [설치](assetto-corsa-setup.md)는 클릭 한 번이면 됩니다.

## 스크립트가 필요한 이유

Assetto Corsa는 완성된 스티어링 포스를 플러그인이 읽을 수 있는 곳 어디에도 공개하지 않습니다. Custom Shaders Patch에는 그 숫자가 존재하는 곳이 한 군데 있습니다. 바로 FFB 후처리 슬롯으로, CSP는 휠로 가는 도중에 포스를 다듬고 싶은 스크립트에 이 슬롯을 제공합니다.

브리지는 그 슬롯에 들어갑니다. 아무것도 다듬지 않습니다. 게임이 포스를 마무리한 순간 그것을 읽어 플러그인에 넘겨줍니다.

## 얻는 것

- **휠이 조정한 그대로 느껴집니다.** 브리지가 넘겨주는 것은 게임 내 게인과 모든 CSP FFB 조정을 거친 완성된 포스이므로, 조정한 내용이 그대로 전달됩니다.
- **Dynamic OLED와 LED 패턴을 바꿔도 포스를 잃지 않습니다.** 플러그인이 포스를 전달하면, 우리가 LED나 Dynamic OLED에 쓸 때 휠의 FFB가 끊기지 않습니다. [이유](force-and-lights.md).
- **라이트가 차량에 맞춰집니다.** 브리지는 차량 파일에서 시프트 라이트 데이터도 읽습니다. 각 라이트가 켜지는 회전수, 사용하는 색, 레드존에서 깜박이는 속도입니다.

## 하지 않는 일

게임 안에서든 CSP에서든 게임의 포스 피드백 설정을 바꾸지 않으며, 제거하면 Assetto Corsa가 원래 상태 그대로 돌아갑니다.

## 최신 상태 유지

플러그인이 스크립트를 함께 제공하며 설치된 사본을 스스로 업데이트합니다. CSP Bridge가 업데이트된 뒤 처음 Assetto Corsa에 들어갈 때는 Assetto Corsa를 다시 시작해야 합니다. CSP가 스크립트를 시작할 때만 읽기 때문입니다.
