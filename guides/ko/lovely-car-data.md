---
lang: ko
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# 차량별 레브 라이트 데이터

일부 차량은 자체 레브 라이트 데이터를 갖고 있습니다. 기어별로 실제로 불이 들어오는 RPM, 레드존 경고가 깜박이는 속도, 그리고 실제 차량 스트립의 색과 채움 방향입니다. 기어별 레드존은 변속 신호가 오는 위치를 정합니다. 데이터를 읽으려면 커뮤니티 기능이 켜져 있어야 합니다.

‘LIGHTSYNC & OLED’ 탭에서 **운전 중인 차량에 휠 맞추기**를 체크하면, 차량에 탈 때 휠이 그 차량 고유의 색과 채움 방향을 따르고, 그 차량이 실제로 불을 켜는 지점에서 켜집니다. 항목이 없는 차량은 선택한 패턴과 게임이 보고하는 레드존을 그대로 유지합니다.

데이터는 차량을 처음 운전할 때 도착해 PC에 저장되며, 이후 수정 사항이 전달되도록 약 일주일에 한 번 다시 확인됩니다.

## 데이터 출처

라이트 패턴, 그 바탕이 되는 기어별 레드존, 차량별 깜박임 속도는 [Lovely Sim Racing](https://github.com/Lovely-Sim-Racing/lovely-car-data)에서 온 것이며 CC BY-NC-SA 4.0 라이선스로 공유됩니다. 차량 이름, 엔진 세부 정보, 커뮤니티 레드존 합의값은 CarFacts 데이터베이스에서 오며, 패턴 데이터셋에 없는 차량도 다룹니다.
