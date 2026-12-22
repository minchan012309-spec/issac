# 꿈꾸던 순채가 되었나요

1인칭 토스트 알바 게임입니다. 한 판은 3분 안에 끝납니다.

개인이 만든 비공식 팬 게임이며, 실제 브랜드나 인물이 만들거나 후원하지 않았습니다. 가게 이름, 메뉴, 손님, 음악은 모두 창작입니다.

![가게](Docs/preview-shop.jpg)
![철판](Docs/preview-grill.jpg)

위 그림은 게임과 같은 모델, 재질, 배치 데이터를 Blender로 렌더링한 것입니다. Unity 화면은 조명이 조금 다를 수 있습니다.

## 실행

1. Unity Hub에서 **Unity 6000.3 LTS**를 설치하고 이 폴더를 엽니다.
2. 처음 열면 URP 설정, 재질, 씬이 자동으로 만들어집니다. 새 버전을 덮어써도 열 때 다시 만들어집니다. 색이 하얗게 나오면 메뉴에서 `토스트게임 > 프로젝트 다시 설정`을 누릅니다.
3. `Assets/Noreut/Scenes/Main`을 열고 재생합니다.
4. 입력 오류가 나면 `Project Settings > Player > Active Input Handling`을 `Both`로 바꿉니다.
5. 실행 파일은 `토스트게임 > Windows 빌드` 또는 `Mac 빌드`로 만듭니다.
6. 축제 부스에서는 `토스트게임 > 축제 부스용 Windows 빌드`(`Builds/Booth/Soonchae.exe`)를 씁니다. 껐다 켜면 일차, 돈, 가게 꾸미기, 단골, 튜토리얼, 난이도, 조작 설정이 처음으로 돌아가고, 화면과 그래픽, 소리 설정만 남습니다.

## 조작

| 입력 | 동작 |
|---|---|
| WASD, 방향키 | 카운터 안쪽에서 걷기 |
| 마우스 | 둘러보기 |
| 왼쪽 클릭 또는 E | 집기, 다시 눌러서 놓기, 뒤집기, 건네기 |
| 오른쪽 클릭 또는 Q | 든 것을 제자리로 되돌리기 |
| Esc | 일시정지와 설정 |

버릴 것은 집어서 오른쪽 벽의 투입구에 넣습니다. `설정 > 게임 > 도우미 고용`을 켜면 다음에 할 일이 보입니다.

## 하루

1. 출근: 카드 찍기, 철판 불 켜기, 영업중 팻말
2. 영업: 오전 7시부터 토스트를 굽고 음료를 팝니다. 음료는 캔을 꺼내거나 컵을 꼭지에 받쳐 따릅니다.
3. 퇴근: 목표 손님을 채우면 불 끄기, 팻말, 카드 찍기, 정산

토스트 13종과 음료 4종이 날마다 하나씩 열립니다. 비 오는 날, 음료 행사, 오늘의 메뉴, 사장님 방문, 월급날 같은 일이 생기고, 단골 여섯 명은 자주 올수록 하는 말과 팁이 달라집니다.

## 난이도

뒤집기는 항상 직접 합니다. 배달 주문은 어려움에만 나옵니다.

| | 굽기 | 손님 | 하루 목표 |
|---|---|---|---|
| 쉬움 (기본) | 타지 않음 | 한 명씩 오고, 떠나지 않음 | 4명 |
| 보통 | 아주 천천히 탐 | 140초쯤 기다림 | 6명 |
| 어려움 | 다 익으면 타기 시작 | 주문이 몰리고 일찍 떠남, 장갑 관리 | 6~8명 |

목표를 채워도 문 닫을 때까지 손님이 계속 옵니다. 쉬움은 앞 손님을 다 챙겨야 다음 손님이 오고, 시간이 지나도 4명을 다 챙길 때까지 문을 닫지 않습니다. 빠르게 하면 3분, 천천히 하면 5분쯤 걸립니다.

## 재료

- 재료 선택은 막지 않습니다. 틀리게 만들면 점수와 값이 떨어집니다.
- 구울 재료는 같은 것을 여러 번 눌러 4개까지 집고, 철판에 한꺼번에 놓습니다. 도마에서는 6개까지 같이 만들 수 있습니다.
- 버터는 직접 바릅니다. 버터 솔을 집어 철판 위 식빵을 누르면 구워지는 식빵에 모두 발립니다. 안 바르면 점수가 깎입니다.
- 뒤집기도 한 번 누르면 다 익은 같은 재료를 함께 뒤집습니다.
- 구운 재료는 도마 옆 대기 트레이 6칸에 둘 수 있습니다. 트레이에서는 더 익지 않습니다.
- 양배추는 공처럼 봉긋하고 도톰하게 올라가고, 소스가 그 위로 흐릅니다.
- 양배추와 콘샐러드는 굽는 중인 계란에 섞어도 됩니다.
- 소스는 키위, 프렌치, 마요, 케첩, 머스타드, 매콤, 설탕입니다.
- 버리거나 문 닫을 때 남은 재료는 재료값이 빠집니다.
- 안내와 주문서, 손님 줄은 모두 먼저 온 순서입니다. 맨 왼쪽이 첫 손님입니다.

## 저사양 컴퓨터

처음 켤 때 컴퓨터에 맞는 품질을 고릅니다. 내장 그래픽이면 `매우 낮음`입니다. 장사 중에 초당 47장 밑으로 4초쯤 떨어지면 한 단계씩 알아서 내리고, `매우 낮음`에서도 느리면 3D 해상도를 더 줄입니다.

- `매우 낮음`: 그림자, 빛 반사, 후처리를 끕니다. 3D는 세로 720줄까지만 그리고 글씨는 또렷하게 둡니다. (낮음 900줄, 보통 1080줄, 높음 1440줄)
- 손님, 음식, 소리는 첫 화면이 떠 있는 동안 미리 읽어 둡니다. 장사 중에 처음 나올 때 멈칫하지 않습니다.
- 유니티 에디터에서 재생하면 빌드한 게임보다 많이 느립니다. 저사양 컴퓨터에서는 `토스트게임 > Windows 빌드`로 만든 파일을 실행하세요.
- `설정 > 화면`에서 초당 장수를 켜서 볼 수 있습니다.

## 구조

- `Assets/Noreut/Scripts/Core`: 익힘, 레시피, 채점, 주문, 정산 규칙 (Unity 의존 없음)
- `Assets/Noreut/Scripts/Game`: 조작, 손, 손님, UI, 소리
- `Assets/Noreut/Scripts/Editor`: 자동 설정과 빌드 메뉴
- `Assets/Noreut/Resources/Data`: 가게 배치(`layout.json`)와 재질(`materials.json`)
- `Tools`: 모델, 텍스처, 소리, 로고를 만드는 스크립트 (`bpy numpy scipy pillow scikit-image`, `ffmpeg` 필요)
- `Tools/CoreTests`: 규칙 테스트. `Core/*.cs`와 함께 콘솔 앱으로 컴파일해 실행

## 폰트

화면과 간판은 Wanted Sans, 주문서는 IBM Plex Sans KR입니다. SIL Open Font License 1.1입니다. 로고는 폰트를 쓰지 않고 `Tools/logo.py`에서 획을 직접 그렸습니다.

## 외부 에셋

[Poly Haven](https://polyhaven.com) CC0: oak_veneer_01, black_walnut_veneer_01, floor_tiles_06, brick_wall_001, curly_teddy_natural, stone_alley_03(재질과 거리). modern_ceiling_lamp_01, potted_plant_04, wooden_table_02, painted_wooden_chair_01, wall_clock, standing_chalkboard_01, cardboard_box_01, wooden_cutting_board, long_life_food, multi_cleaner_5_litre, security_camera_01(소품).

손님: [Microsoft Rocketbox](https://github.com/microsoft/Microsoft-Rocketbox) (MIT, `Resources/Models/Rocketbox-LICENSE.md`). `Tools/Blender/people.py`로 얼굴과 옷을 조합해 변환했습니다.

손: [WebXR Input Profiles](https://github.com/immersive-web/webxr-input-profiles) generic-hand (MIT, `Tools/assets/hand_LICENSE.md`). `Tools/Blender/hands.py`로 장갑과 소매를 입혔습니다.

나머지 모델, 텍스처, 소리는 `Tools`의 스크립트로 직접 만들었습니다.

## 스팀 출시 전에 할 일

- [ ] Unity에서 하루 이상 플레이해 보고 Windows 빌드 확인
- [ ] 제목에 쓰인 실제 인물에게 이름 사용 허락 받기
- [ ] 실제 게임 화면으로 스크린샷과 예고편 만들기 (Blender 그림은 스크린샷으로 쓸 수 없음)
- [ ] 상점 설문에서 AI로 만든 콘텐츠 사용 여부 밝히기
- [ ] 상점 이미지는 `Docs/steam`에 있음
