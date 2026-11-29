# 프로젝트 작업 규칙

## 프로젝트 개요
- 탑뷰 배치 + 1인칭 전투 하이브리드 타워 디펜스. 현재 목표는 **프로토타입**.
- 전체 구조는 레트로폴리스처럼 마을 운영·건설과 디펜스를 동시에 진행하는 것이다.
- 사용자와는 한국어로 소통한다.
- 기획 상세는 `docs/GDD.md`, 진행 상황은 `docs/devlog/` 참고.

## 확정된 결정
| 항목 | 결정 |
|------|------|
| 엔진 | Unity 6.4 (6000.4.4f1), URP, Input System |
| 플랫폼 | PC 전용 (키보드·마우스 기준) |
| 인원 | 싱글 전용 (멀티플레이 제외) |
| 적 이동 | 메이즈 방식 (고정 경로 폐기). 상하좌우 길찾기, 돌아갈 길이 있으면 돌아감. 데이 아 빌리언즈와 비슷한 방향 |
| 적의 건물 공격 | 벽·성문은 길이 완전히 막혔을 때만(부술 체력이 가장 적은 곳), 타워·생산 시설·연구소는 바로 옆이면 멈춰 부숨. 부서지면 사라짐 |
| 맵 | 40×40칸, 지형과 자원 노드는 판마다 무작위. 지형은 바위(통과 불가, 마법 막힘)·물(통과 불가, 마법 통과)·늪(40% 느려짐)이며 모두 설치 불가. 높낮이는 나중. 판 시작 때 가운데 16×16 구역에서 기지 위치를 고름 |
| 스폰 | 동·서·남·북 4방향, 웨이브의 적 묶음마다 지정하고 동시 출발 가능. 준비 시간에 예상 경로와 방향별 적 수 예고. 타워는 기지까지 남은 거리가 짧은 적 우선 |
| 벽·성문 | 기본 분류. 벽은 끌어서 설치, 위에 타워를 올리지 않고 기능은 추후 연구로. 플레이어는 성문으로 통과, 마법은 벽·성문 통과 |
| 수리·환급 | 설치물 창에서 언제든 수리(낸 비용 × 잃은 체력 × 50%). 환급은 남은 체력만큼 |
| 적의 기지 공격 | 모든 적은 기지 앞에 겹쳐 서서 기지가 무너질 때까지 공격. 웨이브는 모두 처치해야 끝남 |
| 보스 | 10웨이브마다. 웨이브 데이터로 지정, 능력은 `EnemyAbility`로 확장. 소환 군주(10), 파쇄 거인(20), 강화판 최종 보스(30) |
| 한 판의 구성 | 스테이지 없이 30웨이브. 최종 보스 처치로 클리어, 이후 플레이어가 제약을 골라 처음부터 재도전 |
| 웨이브 | 구성은 직접 작성, 강도는 웨이브 배율 × 제약 |
| 증강 | 후보 3개 중 1개, 증강별 최대 중첩. 고르는 동안 게임 정지 |
| 증강 등급 | 일반·상위. 나올 때마다 획득 방식의 확률로 무작위, 후보는 모두 같은 등급. 웨이브·제단 80:20, 보스 30:70 |
| 다시 뽑기 | 한 판 2번. 같은 등급에서 지금 후보를 제외하며, 새 후보 3개를 못 채우면 사용 불가 |
| 증강 획득 | 방식을 데이터로 넣고 빼며 시험. 지금은 정해진 웨이브(5·15·25)와 보스 처치, 제단 구매는 구현 후 꺼 둠 |
| 미정 | 영구 성장, 증강의 최종 획득 방식 |
| 플레이어 무기 | 마법. 프로토타입은 1개: 단일 대상 투사체, 마나 소모·회복 |
| 웨이브 흐름 | 웨이브마다 배치 ↔ 전투 반복. 준비 시간 뒤 자동 시작 + 바로 시작 가능. 첫 웨이브 준비 시간은 넉넉하게. 시점은 수동 전환, 전투 중 설치·제거 가능 |
| 게임 루프 | A안: 마을 = 전장. 한 맵에서 건설·채집·생산 → 배치 → 1인칭 전투 반복 |
| 자원 시스템 | 채집(1인칭) → 생산 건물로 자동화 → 공용 창고. 운송 시스템 없음 |
| 자원 종류 | 목재, 광석, 마력 결정(희귀: 채집으로만 얻고 연구에만 사용) |
| 자원 획득 | 시작 자원, 처치 보상, 웨이브 완료 보상, 1인칭 채집(E 길게, 노드는 고갈 후 재생) |
| 비용·환급 | 타워 환급은 준비 시간 전액, 웨이브 중 50%. 연구는 환급 없음 |
| 타워 | 3종: 기본 포탑(추적 탄), 대포(쏜 위치에 낙하, 범위 피해), 감속 탑(피해 없는 감속 파동, 공격 간격 > 감속 시간) |
| 타워 증강·연구의 대상 | 모든 타워에 적용되는 것과 특정 타워 전용으로 나눔. 대상을 비우면 모든 타워 |
| 연구 | 타워·건물·플레이어 3탭 트리, 선행을 마치면 다음 단계 해금. 택 1은 그 판 동안 고정. 항목·수치·특수 능력은 추후 확정하므로 데이터로 언제든 수정할 수 있어야 함 |
| 설치 조작 | 분류를 펼친 뒤 칸·1~9로 설치 모드, 설치하면 해제(Shift 유지), 우클릭·ESC·같은 버튼으로 취소. 타워 외 건물에도 재사용 |
| 설치 분류 | 기본(Z, 특수 기능 없는 건물: 자원 채집 시설 등) · 타워(X) · 특수(V, 연구소처럼 특수 기능 건물). 평소에는 분류 버튼만 보이고 누를 때 목록을 펼침 |
| 설치물 창 | 설치물을 클릭하면 하단에 창. "정보" 탭(타워는 능력치) + 기능 탭(연구소는 연구) + 제거 버튼 |
| 채집 시설 | 벌목장(나무)·채광장(광맥)을 노드 위에 건설, 연구로 시설마다 해금, 3레벨(3레벨 해금은 연구소 2레벨). 노드 매장량과 무관하게 항상 주기 생산, 직접 채집도 가능. 채집량·채집 시간 강화는 직접 채집에만 |
| 연구소 | 지어야 연구 가능, 1개, 처음부터 건설 가능. 탑뷰 왼쪽 버튼·U·연구 탭으로 열기. 제거하거나 부서져도 완료한 연구와 해금은 유지 |
| 건물 레벨 | 건물만(타워 제외). 연구로 해금 → 건물마다 비용을 내고 레벨업. 다시 지으면 1레벨, 환급에 레벨업 비용 포함. 연구소 2레벨부터 특수 능력(택 1) 연구 |
| 배속 | 탑뷰에서만 2배속 (F, 버튼). 전투 모드는 항상 1배속, 탑뷰로 돌아오면 고른 배속 유지 |
| 타워 해금 | 처음에는 기본 포탑만. 건물 탭에서 해금하면 설치와 전용 연구가 함께 열림 |
| 프로토타입 범위 | 공통 코어(카메라 전환, 그리드 배치, 적 웨이브, 타워 공격, 1인칭 전투, 승패)는 완료. 이후 자원·비용·채집·연구·연구소·채집 시설을 추가 (그 밖의 마을 건설은 아직 범위 밖) |

아직 미정인 항목은 `docs/GDD.md` 8장 "결정 대기" 참고. 미정 항목을 임의로 확정하지 말고 사용자에게 묻는다.

## 기획서 동기화
- 기획서 원본은 온라인 문서(Claude Docs): https://claude.ai/artifact/Sy9tgfdnFdhfk3gkPFGgF8
- `docs/GDD.md`는 그 사본이다. 직접 수정하지 않는다.
- 온라인 기획서를 수정하면 같은 작업 안에서 `docs/GDD.md`도 갱신하고 커밋·push한다.
  - 상단의 "마지막 동기화" 날짜를 갱신한다.
  - 문서 안의 다이어그램은 Mermaid로 옮긴다.
  - 사용자가 온라인 문서를 직접 수정했다고 하면, 문서를 읽어 `docs/GDD.md`에 반영한다.
- Claude Docs 커넥터가 없는 세션에서는 온라인 문서를 수정할 수 없다. 그 경우 사용자에게 알린다.

## Unity
- 에셋 직렬화는 Force Text 유지. `.meta` 파일은 반드시 함께 커밋.
- 카메라 전환(탑뷰 ↔ 1인칭)은 Cinemachine으로 구현할 계획.
- Unity MCP: Coplay MCP for Unity 사용 (`https://github.com/CoplayDev/unity-mcp.git?path=/MCPForUnity#main`).
  - Unity 에디터가 켜져 있고 MCP for Unity 창에서 서버가 연결된 상태여야 동작한다.
  - `.mcp.json` 등 PC별 경로가 들어간 설정은 커밋하지 않는다.

## 프로젝트 구조
- `Assets/` 최상위 폴더는 번호를 붙인다. 새 폴더는 다음 번호를 쓴다.

| 폴더 | 내용 |
|------|------|
| `00. Scene` | 씬 |
| `01. Scripts` | 코드. 기능별 하위 폴더 |
| `02. Datas` | ScriptableObject 데이터. 종류별 하위 폴더 |
| `03. Prefabs` | 프리팹. 종류별 하위 폴더 |
| `04. Materials` | 머티리얼. 용도별 하위 폴더 |
| `05. Input` | 입력 설정 |
| `06. Settings` | 렌더 파이프라인 설정 |

- 하위 분류가 더 필요하면 추가한다.
- 코드의 네임스페이스는 `TowerDefense.<기능 폴더>` (예외: `Input` 폴더는 `TowerDefense.Controls`, `Editor` 폴더는 `TowerDefense.EditorTools`).
- 씬과 프리팹은 에디터에서 직접 관리한다. 씬 생성 메뉴는 폐기했으며 다시 만들지 않는다.

## 코드 규칙
- 게임 데이터 ScriptableObject는 `GameData`를 상속하고 `[GameDataCategory("이름", "폴더", 순서)]`를 붙인다.
  - 그러면 데이터 관리 창(`Tools > Tower Defense > Data Manager`)에 자동으로 나타나고, 새 에셋은 `02. Datas/<폴더>`에 만들어진다.
  - 에셋을 찾고 만들고 지우는 기능은 `GameDataRepository`에 둔다. 창(`DataManagerWindow`)에는 화면만 둔다.
  - CSV 연동은 직렬화 필드를 자동으로 읽으므로 데이터 클래스마다 코드를 추가하지 않는다. 원본은 ScriptableObject이며 CSV로는 편집·추가만 한다.
  - 필드 이름을 바꾸면 CSV 열 이름도 바뀐다. 이름을 바꿀 때는 `FormerlySerializedAs`를 붙이고, CSV는 다시 내보낸다.
- 입력은 `GameInput` 한 곳에서만 받는다. 컴포넌트에서 키·마우스를 직접 읽거나 `InputAction`을 새로 만들지 않는다.
  - 키는 `Assets/05. Input/GameControls.inputactions`에서 정의한다 (`Global`, `Build`, `Combat` 맵).
  - 설정 화면에서 키를 바꿀 수 있도록 바인딩 저장·불러오기를 `GameInput`이 맡는다.
- 그리드에 설치하는 것은 `StructureDefinition` / `Structure`를 상속하고 `BuildMenu`의 목록에 넣는다. 설치·선택·제거는 `PlacementController`와 `StructureBuilder`가 공통으로 처리하므로 종류마다 따로 만들지 않는다.
  - 건물은 `BuildingDefinition` / `Building`을 사용한다. 레벨별 비용과 설명은 건물 데이터에 둔다.
    특수 기능이 있는 건물은 `special`을 켠다. 설치 분류는 `StructureDefinition.Category`가 정한다.
  - 자원을 생산하는 건물은 `ProductionBuildingDefinition` / `ProductionBuilding`을 사용한다.
  - 어느 칸에 놓을 수 있는지는 `StructureDefinition.FitsCell`이 정한다. 기본은 빈 칸이고, 자원 노드처럼 특정 설치물만 받는 칸은 `BuildGrid.AddSite`로 부지를 만든다.
  - 설치물이 자원을 늘릴 때는 `Structure.Wallet`을 사용한다.
  - 설치 수 제한은 `maxCount`, 지금 설치된 것은 `StructureRegistry`로 확인한다.
  - 맵 위에 놓는 화면은 `IMapOverlay`를 구현한다. 클릭은 `PlacementController`가 한곳에서 전달하므로 화면이 따로 입력을 받지 않는다.
  - 설치물의 특수 기능은 `StructureTab`을 상속해서 만들고 `StructureWindow`의 탭 목록에 넣는다.
- 게임 속도(`Time.timeScale`)는 `GameSpeed`, `GamePause`, `MatchController`만 바꾼다.
  - 반복되는 타이머는 프레임 때문에 늦어진 시간을 다음 간격에서 빼서, 배속이나 프레임 속도에 결과가 달라지지 않게 한다.
    (`WaitForSeconds`를 이어 쓰거나 타이머를 0에서 자르면 배속에서 느려진다)
  - 조작·화면처럼 배속과 무관해야 하는 것은 unscaled 시간을 쓴다.
- 체력과 피해는 `Health` / `IDamageable`을 사용한다. 소속(`Team`)이 다른 대상에게만 피해를 준다.
- 선택 화면처럼 게임을 멈출 때는 `GamePause`를 사용한다. 시간, 입력(포인터·클릭 제외), 커서를 함께 처리한다.
  - 시간이 멈춰도 `Update`는 돌기 때문에, 시간과 관계없이 상태가 바뀌는 코드는 `Time.deltaTime`이 0일 때를 확인한다.

## 데이터 구조
- 조정하는 수치는 컴포넌트에 넣지 않고 `02. Datas`의 ScriptableObject에 둔다.

| 데이터 | 클래스 | 읽는 곳 |
|--------|--------|---------|
| 타워 | `TowerDefinition` | `Tower`, 배치 |
| 건물 | `BuildingDefinition` | `Building`, 배치, 레벨업 |
| 채집 시설 | `ProductionBuildingDefinition` | `ProductionBuilding`. 지을 수 있는 노드, 생산 주기, 레벨별 생산량. 데이터 창에서는 "건물" 종류에 속한다 |
| 타워 공격 방식 | `TowerAttack` | `Tower`. 새 방식은 `TowerAttack`을 상속하고, 조정하는 수치는 타워 데이터에 둔다 |
| 적 (보스 포함) | `EnemyDefinition` | `Enemy`: 이동, 기지 공격, 보스 표시 |
| 적 능력 | `EnemyAbility` | `Enemy`. 새 능력은 `EnemyAbility`와 `EnemyAbilityRuntime`을 상속하고, 실행 상태는 Runtime에 둔다 |
| 마법 | `SpellDefinition` | `PlayerSpellCaster` |
| 플레이어 능력치 | `PlayerStatsDefinition` | 이동, 마나 |
| 웨이브 | `WaveDefinition` | 진행 데이터. 묶음마다 나오는 곳 이름(`entrance`, 비우면 첫 번째)과 앞 묶음과 함께 출발(`withPrevious`) |
| 진행 | `CampaignDefinition` | `GameSetup`을 통해 웨이브 순서, 준비 시간, 웨이브 배율, 제약 목록 |
| 맵 | `MapDefinition` | `GameSetup`을 통해 기지 구역, 적이 나오는 곳, 지형·자원 노드의 양과 맵 번호, 시작 자원, 환급·수리 비율, 연구 목록, 연구소 건물 |
| 지형 | `TerrainDefinition` | `TerrainMap`: 통과 여부, 속도, 마법 차단, 모형. 맵 데이터의 지형 목록에 넣어야 나온다 |
| 제약 | `ConstraintDefinition` | `RunConstraints`, 제약 화면 |
| 연구 | `UpgradeDefinition` | `ResearchState`, 연구 화면. 맵 데이터의 연구 목록에 넣어야 나온다 |
| 연구 갈래 | `ResearchBranchDefinition` | 연구 화면의 탭과 세로 줄, 효과를 적용할 타워 |
| 효과 | `GameEffect` | 연구·제약·증강이 함께 사용. `RunModifiers`에 적용 |
| 증강 | `AugmentDefinition` | `AugmentSystem`. 후보 목록은 진행 데이터에 있다 |
| 증강 획득 방식 | `AugmentSource` | `AugmentSystem`. 진행 데이터의 목록에 넣으면 켜진다. 새 방식은 `AugmentSource`와 `AugmentSourceRuntime`을 상속한다 |
| 자원 | `ResourceDefinition` | `ResourceWallet` |
| 자원 노드 | `ResourceNodeDefinition` | `ResourceNode`, `PlayerGatherer`, `MapGenerator`(모형) |

- 지형과 자원 노드는 `MapGenerator`가 `MapLayout`의 배치로 만든다. 씬에 직접 놓지 않는다. 배치 규칙(막히지 않기, 간격)은 `MapLayout`에 둔다.
- 기지는 판을 시작할 때 `BaseSelector`로 놓는다. 놓기 전(`EnemyNavigation.HasBase`가 false)에는 기지, 길, 플레이어가 없다.
- 적의 길찾기는 `EnemyNavigation`(`FlowField`)이 맡는다. 길은 `BuildGrid`의 상태가 바뀔 때(`Version`)만 다시 계산하므로, 길을 막는 것은 반드시 `BuildGrid`를 통해 놓고 치운다. 적끼리 앞뒤를 비교할 때는 `Enemy.RemainingDistance`를 쓴다.
- 설치물의 체력·벽 여부(`barrier`)·끌어서 설치(`dragPlace`)는 설치물 데이터에 둔다. 부서진 설치물은 `StructureBuilder`가 치운다.
  - 설치물을 참조로 들고 있는 쪽은 팔리거나 부서질 수 있음을 확인한다. 사라진 Unity 오브젝트는 null과 같아지지만, 인터페이스로 든 참조는 null이 아니다.
- 실행 중에는 데이터 에셋의 값을 바꾸지 않는다.
  - 판 안의 모든 수치 변화(연구, 제약, 증강)는 `RunModifiers`에 더하고, 값을 쓰는 쪽은 `RunModifiers.Get`으로 읽는다.
  - 새로 조정 가능한 수치는 `Stat`에 **새 번호**로 추가한다. (기존 번호는 데이터에 저장되어 있어 바꾸지 않는다)
- 연구와 증강의 타워 효과는 대상 타워 종류 전체에 적용하고, 대상을 비우면 모든 타워에 적용한다. 연구의 대상은 갈래의 타워다. 특수 기능은 `GameEffect`를 상속해서 만든다.
- 연구의 구성(항목, 순서, 택 1, 해금할 타워)은 데이터만으로 바꾼다. 코드에 특정 연구를 적지 않는다.
  - 선행 연구는 모두 필요하다. 같은 갈래에서 `choiceGroup`이 같은 연구는 하나만 완료할 수 있다.
  - `unlockStructures`에 적힌 타워·건물과 `unlockLevels`에 적힌 건물 레벨은 처음에 잠겨 있다.
  - `labLevel`은 그 연구에 필요한 연구소 레벨이다. 연구소는 맵 데이터의 `researchBuilding`으로 정한다.
  - 설명을 비우면 효과에서 자동으로 만든다. 새 효과 종류는 `Describe`를 구현한다.
  - 새 `Stat`은 `StatEffect`의 분류(타워 수치, 비율, 시간)에도 반영한다.
  - 효과 에셋은 연구마다 따로 둔다. 여러 곳이 함께 쓰면 한쪽을 고칠 때 다른 쪽도 바뀐다.
  - 채집 시설의 생산은 `FacilityAmount`, `FacilityInterval`만 영향을 준다. `GatherAmount`, `GatherSeconds`는 직접 채집용이다.
  - 다중 공격, 감속, 관통, 폭발, 기지 회복처럼 이미 있는 특수 기능은 `Stat`의 수치라서 `StatEffect` 데이터만으로 연구·제약·증강에 붙인다.
  - 판을 시작할 때만 읽는 수치(`StartResources`, `BaseHealth`)는 증강과 연구로 바꿔도 적용되지 않는다.
- 판과 판 사이에 남는 기록은 `RunRecord`를 통해서만 읽고 쓴다.
- 개인 설정(시점 감도 등)은 게임 데이터에 넣지 않는다.
- 비용과 보상은 `ResourceAmount` 목록으로 적고, 자원은 `ResourceWallet`을 통해서만 늘리고 줄인다.
- `Resources`는 Unity의 특수 폴더 이름이라 폴더 이름으로 쓰지 않는다. (자원 코드는 `Economy`, 데이터는 `ResourceTypes`)

## Git
- 커밋 메시지는 한국어로 작성한다.
- 작업 전 `git pull`, 작업 후 commit·push. 여러 PC에서 작업한다.
