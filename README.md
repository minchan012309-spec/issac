# 노릇: 1인칭 토스트 알바

1인칭 알바 브이로그에서 착안한 3D 토스트 가게 게임입니다. 가게 이름, 로고, 메뉴, 캐릭터, 음악은 모두 창작이며 실제 브랜드나 인물과 관계가 없습니다.

![철판](Docs/preview-grill.jpg)
![가게](Docs/preview-shop.jpg)

위 그림은 게임과 같은 모델, 재질, 배치 데이터를 Blender로 렌더링한 것입니다. Unity 화면은 조명이 조금 다를 수 있습니다.

## 실행

1. Unity Hub에서 **Unity 6000.3 LTS**를 설치하고 이 폴더를 엽니다.
2. 처음 열면 URP 설정, 재질, 씬이 자동으로 만들어집니다. 만들어지지 않으면 메뉴에서 `노릇 > 프로젝트 다시 설정`을 누릅니다.
3. `Assets/Noreut/Scenes/Main`을 열고 재생합니다. 가게는 재생할 때 조립됩니다.
4. 입력 오류가 나면 `Project Settings > Player > Active Input Handling`을 `Both`로 바꿉니다.
5. 실행 파일은 `노릇 > Windows 빌드` 또는 `Mac 빌드`로 만듭니다.

## 조작

| 입력 | 동작 |
|---|---|
| 좌클릭 | 집기, 올리기, 뒤집기, 바르기 |
| 우클릭 | 구운 재료나 토스트 들기, 도구 내려놓기 |
| 주문서나 손님 클릭 | 포장한 토스트 건네기 |
| 1 2 3 4 5 | 식빵, 계란, 햄, 베이컨, 불고기 |
| Q W E R | 양배추, 치즈, 피클, 콘 |
| A S D F G | 달콤, 케첩, 마요, 매콤, 설탕 |
| B V C X | 버터, 포장지, 장갑 교체, 버리기 |

## 구조

- `Assets/Noreut/Scripts/Core`: 익힘, 레시피, 채점, 주문, 정산 규칙 (Unity 의존 없음)
- `Assets/Noreut/Scripts/Game`: 조작, 손, 손님, UI, 소리
- `Assets/Noreut/Scripts/Editor`: 자동 설정과 빌드 메뉴
- `Assets/Noreut/Resources/Data`: 가게 배치(`layout.json`)와 재질(`materials.json`)
- `Tools`: 모델, 텍스처, 소리를 만드는 스크립트 (`bpy numpy scipy pillow scikit-image`, `ffmpeg` 필요)
- `Tools/CoreTests`: 규칙 테스트. `Core/*.cs`와 함께 콘솔 앱으로 컴파일해 실행

## 폰트

연성(간판), 나눔고딕(본문), 나눔고딕코딩(주문서), 나눔펜(소스통). 모두 SIL Open Font License 1.1입니다.

## 외부 에셋

[Poly Haven](https://polyhaven.com) CC0: oak_veneer_01, black_walnut_veneer_01, floor_tiles_06, brick_wall_001, curly_teddy_natural, cobblestone_street_night. 

손님: [Microsoft Rocketbox](https://github.com/microsoft/Microsoft-Rocketbox) (MIT, `Resources/Models/Rocketbox-LICENSE.md`). `Tools/Blender/people.py`로 변환했습니다.

나머지 모델, 텍스처, 소리는 `Tools`의 스크립트로 직접 만들었습니다.
