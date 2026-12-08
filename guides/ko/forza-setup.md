---
lang: ko
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Forza

Forza는 텔레메트리를 **한 곳에만** 보냅니다. 플러그인이 최선의 성능을 내려면 그곳이 SimHub가 아니라 플러그인이어야 합니다.

플러그인으로 바로 보내면 텔레메트리에 더 섬세한 노면 질감과 공중에 뜬 느낌이 담기고, [텔레메트리 기반 FFB](telemetry-ffb.md)를 실행하기에 충분한 정보가 들어옵니다. SimHub를 거쳐도 플러그인은 작동하지만, 만들 재료가 더 적습니다.

## Forza가 플러그인으로 보내게 하기

1. Forza에서 **Settings**를 열고 **HUD and Gameplay**로 들어가 **UDP Race Telemetry**를 찾으세요.
2. **Data Out**을 ON으로 하세요.
3. **DATA OUT IP ADDRESS**를 `127.0.0.1`로 설정하세요.
4. **DATA OUT IP PORT**를 ‘설정’ 탭에 있는 플러그인 UDP 텔레메트리 설정의 **포트** 칸과 같게 설정하세요. 바꾸지 않았다면 `5300`입니다.

작동하면 **상태** 줄에서 패킷 수가 올라가기 시작합니다. 계속 0이면 ‘**패킷이 수신되지 않나요?**’를 열어 순서대로 해결 방법을 확인하세요.
