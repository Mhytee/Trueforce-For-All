---
lang: ko
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Trueforce를 기본 지원하는 게임

몇몇 게임은 PC에서 자체적으로 Trueforce를 지원합니다. 그런 게임에서는 휠의 같은 채널을 두고 게임과 다투는 대신, 플러그인이 기본적으로 **Lightsync 전용**으로 동작합니다.

게임이 고정해 둔 느낌을 그대로 받아들이기보다 직접 조정하고 싶다면 게임에서 넘겨받을 수 있습니다. 게임 자체의 Trueforce를 끈 다음, 패널 맨 위의 모드를 **일반**으로 설정하세요.

> [!WARNING]
> 슬라이더를 0으로 두는 것은 끄는 것이 아닙니다. 이런 게임 중 일부는 0에서도 Trueforce API를 계속 살려 둡니다. 플러그인은 USB 캡처에서 그 스트림을 볼 수 있습니다. **일반**을 고를 때 스트림이 여전히 있으면, 플러그인은 그 옆에서 잡음을 내는 대신 해당 세션 동안 ‘Lightsync 전용’으로 돌아가고 상태 패널에 그렇게 표시합니다. 휠을 넘겨주는 것은 진짜 스위치나 설정 파일 항목뿐입니다.

진짜 끄기 스위치가 있는 게임:

- iRacing: `app.ini`에서 `loadTrueForceAPI=0` ([전체 설정](iracing-setup.md))
- Dirt Rally 2.0: 게임 내 Trueforce 켜기/끄기 스위치
- GRID (2019): 게임 내 Trueforce 켜기/끄기 스위치
- Automobilista 2: Steam 실행 옵션 `disableTF`
- Le Mans Ultimate: Settings > Controls > Force Feedback에서 **Vendor Specific Force Feedback**을 Off로 ([전체 설정](lmu-setup.md))

Assetto Corsa Competizione, EVO, Rally에는 슬라이더만 있고 지금까지 누구도 끄기 스위치를 찾지 못했으므로, 플러그인은 이 게임들에서 관여하지 않습니다. 일반 Assetto Corsa는 아예 이런 게임에 속하지 않습니다. Trueforce가 없으므로 플러그인이 평소대로 작동하며 텔레메트리를 직접 읽습니다.

아직 아무도 테스트하지 않은 타이틀까지 포함한 전체 표는 [GitHub의 README](https://github.com/Mhytee/Trueforce-For-All#readme)에 있습니다.
