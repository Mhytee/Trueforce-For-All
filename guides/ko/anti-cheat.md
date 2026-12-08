---
lang: ko
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# 안티치트에 안전한가요?

네. TF4ALL이 지원하는 모든 시뮬레이터에서 플러그인은 완전히 게임 바깥에서 실행됩니다. 코드를 주입하거나, 게임 메모리를 읽거나 쓰거나, 어떤 식으로든 게임에 후킹하는 일은 **절대** 없습니다.

대신 하는 일:

- USB로 휠과 통신합니다.
- 게임이 이미 내보내는 텔레메트리를 SimHub, 공유 메모리, UDP를 통해 읽습니다.
- Windows 자체 루프백으로 게임 오디오를 캡처합니다.

원한다면 게임의 기본 Trueforce를 끌 수 있는데, 이것도 실행 전에 설정 파일을 편집하거나 설정을 바꾸는 방식으로 합니다. 실행 중인 게임을 건드리는 일은 결코 없습니다.

Assetto Corsa 브리지는 Custom Shaders Patch 스크립트로, CSP가 자체 FFB 조정과 같은 방식으로 불러옵니다. 플러그인은 게임 프로세스를 절대 건드리지 않으며, Assetto Corsa에는 안티치트가 없습니다.

Farming Simulator 텔레메트리 모드도 같은 방식입니다. 게임 자체의 모드 목록에서 체크하는 일반 모드로, 게임이 원래 공개하지 않는 물리 데이터를 보냅니다. 둘 다 플러그인이 주입하는 것이 아닙니다. 모드는 게임이 모드 목록에서 불러오고, 스크립트는 CSP가 불러오며, 실행 중인 프로세스에 손대는 것은 없습니다.
