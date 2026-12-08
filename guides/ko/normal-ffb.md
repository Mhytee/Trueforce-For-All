---
lang: ko
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# 이것이 평소의 포스 피드백을 바꾸거나 대체하나요?

직접 요청하지 않는 한 바뀌지 않습니다. 기본적으로 휠 자체의 포스 피드백은 설정도 그대로인 채 이전과 똑같이 전달되고, 플러그인의 효과는 그 위에 더해집니다.

예외는 **텔레메트리 기반 FFB**로, 게임의 포스를 그대로 통과시키는 대신 일부러 텔레메트리에서 스티어링 포스를 만들어 냅니다.

- **Forza** 시리즈에서는 직접 켤 때까지 꺼져 있습니다.
- **Farming Simulator**에서는 스스로 작동합니다. 대체하는 센터링 스프링이 이 게임이 제공하는 전부이기 때문입니다.

**iRacing**과, TF4ALL CSP Bridge를 쓰는 **Assetto Corsa**에서는 포스가 시뮬레이터 자체의 것이며, 플러그인에 바로 넘겨져 휠로 전달되므로 조정한 그대로 느껴집니다. **RaceRoom**과 **Le Mans Ultimate**도 같은 방식으로 넘겨주지만, 공개하는 것은 자체 강도 설정 이전의 포스이므로 무게는 플러그인 쪽에서 설정합니다. ([넘겨받기의 작동 방식](force-handover.md) 참고)
