---
lang: ko
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# SimHub 비용을 내야 하나요?

아니요. SimHub는 무료이며, 플러그인은 라이선스 없이도 작동합니다.

라이선스로 바뀌는 것은 **텔레메트리 속도**입니다. 플러그인이 직접 읽지 않는 게임에서는 수치가 SimHub를 거쳐 들어오는데, 라이선스가 없으면 그 피드가 10 Hz로 동작합니다. 모든 효과는 그 수치로 만들어지므로, 10 Hz에서는 수치가 눈에 띄는 계단처럼 들어와 느낌이 거칠어집니다. 라이선스가 있으면 60 Hz로 올라가며, 이는 큰 향상입니다.

Assetto Corsa, Forza 시리즈, Farming Simulator는 플러그인이 각자의 속도로 직접 읽을 수 있어, 라이선스가 차이를 만들지 않습니다. 그중 두 가지는 먼저 설정이 필요합니다.

- Forza는 [Data Out을 켜고 플러그인으로 보내게 한](forza-setup.md) 뒤에야 텔레메트리를 보냅니다. 그 전까지 플러그인은 SimHub의 피드로 돌아가며, 속도도 라이선스에 따릅니다.
- Farming Simulator도 같은 이유로 [TF4ALL Enhanced Telemetry 모드](farming-sim.md)를 설치해야 합니다.

Assetto Corsa는 이를 위해 아무것도 필요 없습니다. 게임이 시작되자마자 직접 읽힙니다.

iRacing은 그 중간입니다. iRacing이 넘겨주는 스티어링 포스는 시뮬레이터가 직접 공개하는 토크에서 플러그인에 도달하므로, 넘겨받기와 그 위의 효과는 어느 경우든 작동합니다. 나머지 수치는 여전히 SimHub를 거쳐 들어오므로, 다른 곳과 똑같이 라이선스가 속도를 올려 줍니다. RaceRoom과 Le Mans Ultimate도 마찬가지입니다.
