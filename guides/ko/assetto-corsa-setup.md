---
lang: ko
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Assetto Corsa

Assetto Corsa는 자체 포스 피드백을 플러그인에 넘겨줄 수 있습니다. 휠은 조정한 그대로 느껴지고, Dynamic OLED 디스플레이와 LIGHTSYNC 패턴 변경도 포스를 끊지 않고 계속 작동합니다. 여기에는 Custom Shaders Patch(CSP)와, 플러그인이 대신 설치해 주는 작은 스크립트인 TF4ALL CSP Bridge가 필요합니다. ([브리지란](csp-bridge.md))

## 설치

‘설정’을 열고 **게임 모드** 섹션에서 TF4ALL CSP Bridge의 **설치**를 클릭하세요. 플러그인은 Assetto Corsa를 처음 발견했을 때도 설치를 제안하며, 도움말 가이드에도 같은 버튼이 있습니다. 어느 것이든 하는 일은 같습니다.

1. Assetto Corsa 설치 위치를 찾습니다.
2. 브리지 스크립트를 `Assetto Corsa\extension\lua\ffb-postprocess\tf4all`에 복사합니다.
3. CSP의 FFB Tweaks에서 그것을 선택합니다.

먼저 Content Manager를 닫으세요. Content Manager는 FFB Tweaks 페이지의 자체 사본을 갖고 있다가 외부 변경 위에 덮어쓰므로, Content Manager가 열려 있는 동안 플러그인은 스크립트 설치나 제거를 거부합니다. 닫은 뒤 **다시 시도**를 클릭하세요.

그런 다음 Assetto Corsa를 한 번 다시 시작하세요. CSP는 스크립트를 시작할 때만 읽습니다. 그 뒤로는 자동입니다. 스크립트가 설치되어 있으면 플러그인은 게임 자체의 포스를 쓰고, 설치되어 있지 않으면 USB 캡처로 돌아갑니다.

게임 내 포스 피드백 게인은 원하는 위치에 그대로 두세요. 플러그인은 게임의 완성된 포스(게인과 모든 CSP FFB 조정을 거친 것)를 읽으므로 조정한 내용이 그대로 전달됩니다. FFBClip을 쓰거나 직접 판단해서 클리핑 없이 범위를 채우는 게인을 정하세요.

## 이미 스크립트가 선택되어 있다고 나올 때

CSP는 FFB 후처리 스크립트를 한 번에 하나만 허용합니다. FFB Tweaks에서 이미 다른 스크립트를 선택하고 켜 두었다면 설치는 멈추고 설정은 그대로 둡니다(선택되었지만 꺼져 있는 스크립트는 해당하지 않습니다). 선택지는 두 가지입니다.

- **내 스크립트 유지.** 플러그인은 평소의 USB 경로로 계속 작동하므로 포스 피드백에는 문제가 없습니다. Assetto Corsa에서 OLED와 패턴 변경의 이점만 얻지 못할 뿐입니다.
- **브리지로 전환.** Content Manager에서 Settings, Custom Shaders Patch, FFB Tweaks를 열고 추가 후처리 스크립트로 `tf4all`을 고른 다음(또는 기존 스크립트를 끈 다음) **설치**를 다시 클릭하세요.

CSP의 FFB 조정 자체(언더스티어 효과, 댐퍼, 연석 등)는 후처리 스크립트가 아닙니다. 플러그인이 그것들이 적용된 뒤의 포스를 읽으므로 어느 경우든 계속 작동합니다.

## 제거

게임 모드 섹션의 **제거**는 Assetto Corsa에서 스크립트를 삭제하고 CSP의 FFB Tweaks에서 선택을 해제합니다. 포스 피드백은 USB 캡처로 계속 작동합니다. 스크립트는 다음에 게임을 시작할 때부터 불러와지지 않습니다.

## 수동 설치

플러그인이 Assetto Corsa 설치 위치를 찾지 못하면(예: Steam이 아닌 사본) 스크립트를 직접 설치하세요.

1. [GitHub의 프로젝트](https://github.com/Mhytee/Trueforce-For-All)에서 `gamemods/AssettoCorsaCsp` 아래의 `tf4all` 폴더를 내려받아 `Assetto Corsa\extension\lua\ffb-postprocess`에 복사하세요.
2. Content Manager에서 Settings, Custom Shaders Patch, FFB Tweaks를 열고 추가 후처리 스크립트로 `tf4all`을 선택하세요.
3. 세션을 시작하고 주행하세요.
