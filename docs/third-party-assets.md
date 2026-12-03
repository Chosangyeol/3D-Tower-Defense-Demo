# 에셋 스토어에서 가져온 파일

모델과 동작의 일부는 Unity 에셋 스토어의 무료·보유 에셋이다. 라이선스상 원본 파일을 저장소에 올리지 않으므로
`Assets/09. Models/ThirdParty/`는 `.gitignore`에 들어 있다. 파일이 없어도 게임은 돌아가며, 그 자리는 기본 도형으로 보인다.

## 쓰는 패키지

| 패키지 (에셋 스토어 이름) | 제작자 | `ThirdParty` 아래의 폴더 | 쓰는 곳 |
|---|---|---|---|
| Goblin Cannon | VSQUAD | `TowerDefence_Vsquad` | 일반 적, 대포, 집 |
| Mini Legion Rock Golem PBR HP Polyart | Dungeon Mason | `Mini Legion Rock Golem PBR HP Polyart` | 탱커 |
| Giant Monster Model - Golem, Giant Animations FREE | Kevin Iglesias | `Kevin Iglesias` | 파쇄 거인, 최종 보스 |
| Little Ghost lowpoly(FREE) | SR Studios Kerala | `Little_GhostLP(FREE)` | 비행 적 |
| Lowpoly Magician RIO | VertexModeler Team | `Magician_RIO` | 플레이어 |
| Human Basic Motions | Kevin Iglesias | `Kevin Iglesias` | 플레이어의 서 있기·달리기·공중 동작 |
| Human Melee Animations | Kevin Iglesias | `Kevin Iglesias` | 플레이어의 시전 동작 |
| FREE - RPG Weapons | Blink | `Blink` | 플레이어의 지팡이 |
| RPG Poly Pack - Lite | Gigel | `RPGPP_LT` | 바위, 나무 |
| Mini Arena Medieval - Cute Series (Built-in) | RG Poly | `Medieval Cute Series` | 기지, 농장 |

패키지 전체가 아니라 게임에서 쓰는 파일과 그 의존 파일만 옮겼다(101개, 약 59MB). 스크립트는 옮기지 않았다.

플레이어의 동작 파일은 `Kevin Iglesias/Human Animations/Animations/Male/` 아래의 다음 것을 쓴다. 두 패키지를 같은 폴더에 합친다.

- `Idles/HumanM@Idle01.fbx`, `Movement/Run/HumanM@Run01_Forward`·`Backward`·`Left`·`Right.fbx`, `Movement/Jump/HumanM@Fall01.fbx` (Human Basic Motions)
- `Combat/1H/HumanM@Attack1H01_R.fbx` (Human Melee Animations)

## 다른 PC에서 준비하기

1. Package Manager의 My Assets에서 위의 패키지를 내려받아 이 프로젝트에 가져온다.
2. 가져온 폴더를 표의 이름대로 `Assets/09. Models/ThirdParty/` 아래로 옮긴다. 반드시 **Unity 에디터 안에서** 옮긴다
   (`.meta`가 함께 움직여야 한다).
3. 참조는 파일의 GUID로 이어지므로, 같은 패키지면 따로 설정할 것이 없다.

- 패키지의 폴더를 `ThirdParty` 밖에 두면 저장소에 올라갈 수 있으니 옮기고 남은 폴더는 지운다.
- 패키지의 새 판에서 파일이 바뀌었으면 일부가 도형으로 보일 수 있다. `02. Datas/Models`의 데이터에서 다시 지정한다.
- 에셋 스토어의 파일을 새로 쓰게 되면 이 표에 더한다.

## 게임에 붙이는 방식

- 프리팹과 씬에는 기본 도형이 그대로 있고, `ModelView`가 실행할 때 모형을 만들어 붙인다.
- 어떤 모형을 어떤 크기와 동작으로 쓰는지는 `02. Datas/Models`의 `ModelDefinition`에 있다.
- 패키지의 머티리얼은 Built-in 파이프라인용이라, `04. Materials/Models`에 URP용을 따로 만들어 바꿔 끼운다.
  이 머티리얼은 저장소에 올라가며, 텍스처는 `ThirdParty`의 파일을 참조한다.
