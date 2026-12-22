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

## 조작

| 입력 | 동작 |
|---|---|
| WASD, 방향키 | 카운터 안쪽에서 걷기 |
| 마우스 | 둘러보기 |
| 왼쪽 클릭 또는 E | 십자선이 가리키는 것을 집기, 올리기, 건네기 |
| Esc | 일시정지와 설정 |

물건을 가리키면 윤곽선과 함께 할 수 있는 일이 십자선 아래에 뜹니다. `설정 > 게임 > 도우미 고용`을 켜면 다음에 할 일이 노랗게 반짝입니다.

첫날은 튜토리얼이 클릭할 곳을 화살표로 알려 줍니다. 순서는 식빵과 속재료 굽기, 다 익으면 도마로, 재료 올리기, 식빵 덮기, 포장지, 건네기입니다.

## 난이도

배달 주문은 어려움에만 나옵니다. 쉬움과 보통은 매장 손님만 받습니다.

| | 굽기 | 손님 | 하루 목표 |
|---|---|---|---|
| 쉬움 (기본) | 저절로 뒤집히고 타지 않음 | 떠나지 않음 | 2~3명 |
| 보통 | 저절로 뒤집히고 천천히 탐 | 100초쯤 기다림 | 2~5명 |
| 어려움 | 직접 뒤집고 탐 | 주문이 몰리고 일찍 떠남, 장갑 관리 | 4~9명 |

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

[Poly Haven](https://polyhaven.com) CC0: oak_veneer_01, black_walnut_veneer_01, floor_tiles_06, brick_wall_001, curly_teddy_natural, stone_alley_03(재질과 거리). modern_ceiling_lamp_01, potted_plant_01, potted_plant_04, wooden_table_02, painted_wooden_chair_01, wall_clock, standing_chalkboard_01, cardboard_box_01, plastic_crate_02, wooden_cutting_board, long_life_food, multi_cleaner_5_litre, security_camera_01(소품).

손님: [Microsoft Rocketbox](https://github.com/microsoft/Microsoft-Rocketbox) (MIT, `Resources/Models/Rocketbox-LICENSE.md`). `Tools/Blender/people.py`로 얼굴과 옷을 조합해 변환했습니다.

나머지 모델, 텍스처, 소리는 `Tools`의 스크립트로 직접 만들었습니다.

## 스팀 출시 전에 할 일

- [ ] Unity에서 하루 이상 플레이해 보고 Windows 빌드 확인
- [ ] 제목에 쓰인 실제 인물에게 이름 사용 허락 받기
- [ ] 실제 게임 화면으로 스크린샷과 예고편 만들기 (Blender 그림은 스크린샷으로 쓸 수 없음)
- [ ] 상점 설문에서 AI로 만든 콘텐츠 사용 여부 밝히기
- [ ] 상점 이미지는 `Docs/steam`에 있음
