---
lang: ko
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# 왜 USBPcap이 필요하며, 안전한가요?

USBPcap은 오픈 소스 USB 캡처 드라이버로, 설치 프로그램에 함께 들어 있습니다.

플러그인은 이것으로 USB 버스에서 휠 자체의 포스 피드백 통신을 읽어, 그 포스를 Trueforce 스트림에 실어 보냅니다. 플러그인이 휠을 구동하는 동안에도 평소의 포스 피드백이 살아 있는 것은 이 덕분입니다. 이것이 없으면 게임에서 휠에 힘이 빠지고 Trueforce 효과만 남습니다.

일부 시뮬레이터는 포스를 플러그인에 직접 넘겨주므로 이를 위한 캡처가 필요 없습니다. iRacing, RaceRoom, Le Mans Ultimate, 그리고 TF4ALL CSP Bridge를 쓰는 Assetto Corsa입니다.

캡처는 휠의 두 번째 Trueforce 스트림도 지켜봅니다. 플러그인이 [게임 자체의 Trueforce](native-trueforce.md)에 자리를 내줘야 할 때를 아는 것은 이 덕분입니다.

이 PC의 USB 통신만 읽으며, 캡처한 것은 무엇도 이 컴퓨터를 떠나지 않습니다. 평소에는 휠만 듣습니다. 일부 휠에서는 플러그인이 캡처를 USB 컨트롤러 전체로 넓히고 그중에서 휠의 통신을 직접 골라내야 합니다. 그렇게 했을 때는 FFB 패스스루 상태 줄에 ‘**(whole-bus)**’라고 표시됩니다. USBPcap은 이 프로젝트 밖에서도 널리 쓰이며, 언제든지 따로 제거할 수 있습니다.

게임에서 휠에 힘이 빠졌다면 보통 원인은 USBPcap입니다. [포스 피드백: 힘이 없음, 약함, 또는 무음](ffb-not-working.md)에서 단계별로 안내합니다.
