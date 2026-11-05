# 콘텐츠 양산 Workbench

2026-11-03에 추가한 양산 기반과 비교용 파일럿입니다. 기존 콘텐츠를 복제한 예시이며 신규 아트 완성본이나 확정 밸런스가 아닙니다.

## 시작하기

1. `SB > Content Production > Workbench`를 엽니다.
2. **파일럿 예시 불러오기**를 누르면 별도 카탈로그·모집 테이블·챕터·9개 편성·Common 시험 함대를 읽습니다.
3. **지정한 데이터 검사**로 등록, ID 중복, 아이콘, 프리팹 타입, 끊어진 참조, 합성 결과, 웨이브 번호/빈 칸/보스 포커스를 확인합니다. 검사 버튼은 에셋을 변경하지 않습니다.
4. SampleScene을 재생하고 화물·함대 화면을 닫아 시간 정지가 해제된 일반 획득 전투 화면으로 갑니다.
5. 창의 Spawner, Game Flow, Reward Manager에 씬의 기존 컴포넌트를 직접 드래그합니다. Background Controller에는 `BackgroundRoot`의 `ChapterEnvironmentController`를 연결합니다.
6. **편성 목록 시험 시작**을 누릅니다. 1개만 넣으면 단독 시험, 여러 개면 순서대로 진행합니다. Layout Editor의 **저장된 편성을 양산 Workbench에서 시험**으로도 한 편성을 가져올 수 있습니다.
7. 결과는 **결과 CSV 복사**로 가져갑니다. 창을 닫거나 **시험 종료 · 일반 항해 복귀**를 누르면 시험 참조와 보상 관리자 상태를 해제하고 일반 획득 루프를 다시 시작합니다.

운송·보스·현상금·정산 중에는 시험을 시작하지 않습니다. Test Background를 지정했으면 활성 Background Controller도 연결해야 합니다. 시험 창의 스포너와 게임 진행 관리자는 같은 씬의 연결된 조합을 사용하세요.

## 비교 조건과 기록

- `Test Fleet` 미지정: 현재 플레이어의 런타임 편성을 사용합니다. 지정: 해당 Loadout을 시험 중에만 읽고 보유 데이터나 실제 편성은 바꾸지 않습니다.
- 편성마다 함선을 풀에서 다시 생성해 체력을 초기화합니다. 이전 전투의 남은 체력은 시험에 이어지지 않습니다.
- 시험 중 챕터 진행과 지정한 Reward Manager의 재화·경험치 지급을 보류합니다. 종료하면 기존 활성 상태를 복원합니다.
- `Random Seed`를 각 편성 시작마다 같은 값으로 초기화하고, 시험 종료 시 시험 전 난수 상태를 복원합니다.
- 전투 시간은 BattleStart부터 계산합니다. 본함 피해는 회복을 제외하고 실제 줄어든 HP의 누적입니다. 첫 호위 손실은 전투 시작 후 첫 사망 시점입니다. 손실이 없으면 CSV 값은 -1입니다.
- 제한 시간은 게임 시간 기준입니다. 진입 중 시간 초과는 `EntryTimeout`, 전투 중 초과는 `Timeout`입니다. Clear/Defeat와 구분합니다.
- 강화·지휘 설정을 도중에 바꾸지 마세요. 난수 시드를 고정해도 Unity 프레임 타이밍과 수동 지휘 개입까지 결정적으로 재현하는 시뮬레이터는 아닙니다.
- 보상 속도와 특수 능력 노출 여부는 이 시험에서 측정하지 않습니다. 확정 수치는 실제 획득/운송 진행과 별도로 검증해야 합니다.

## 파일럿 구성

위치: `Assets/SB/Content/ProductionPilot`

| 항목 | 내용 |
|---|---|
| 적 종류 | 신규 수치형 변형 2종: LightGunship / HeavyGunship. 기존 방어·습격·회복·연막 재사용. 보스는 기존 EnemyCrusherBoss |
| 일반 편성 | 기본 → 단발 공격 → 인접 보호 → 2행 보호 → 습격 → 회복 → 연막 → 복합 편성, 총 8개 |
| 보스 편성 | 방어·회복·연막 호위와 파쇄 보스, 1개 |
| 아군 | 포격선·방어함 각각 Common/Uncommon/Rare. 프리팹과 데이터 총 6쌍 |
| 시험 함대 | PilotFleet_Common / Uncommon / Rare. 각 4척, 위·아래 행의 전열 방어함과 바로 뒤 포격선 |
| 배경 | OpenSea / MistCoast, 2개 프로필. MistCoast는 기존 그림에 색·바다 재질만 바꾼 컨셉 비교용 |
| 등록 | PilotEscortCatalog / PilotGachaTable / PilotChapterDatabase. 기존 운영 데이터와 분리 |

새 변형 적 2종은 기존 포격선 그림·애니메이션을 공유합니다. 역할별 신규 외형과 지역별 실제 배경 그림은 제작 대상으로 남습니다. `PilotManifest.json`에서 각 웨이브 과제와 원본 프리팹 체크섬을 확인할 수 있습니다.

### 등급별 시험 수치

| 함선 | 등급 | HP | 공격력 | 공격 속도 |
|---|---|---:|---:|---:|
| 포격선 | Common | 100 | 10 | 1 |
| 포격선 | Uncommon | 130 | 12.5 | 1.1 |
| 포격선 | Rare | 170 | 16 | 1.2 |
| 방어함 | Common | 180 | 8 | 1 |
| 방어함 | Uncommon | 234 | 10 | 1.1 |
| 방어함 | Rare | 306 | 12.8 | 1.2 |

| 적 변형 | HP | 공격력 | 공격 속도 |
|---|---:|---:|---:|
| LightGunship | 70 | 7.5 | 1.5 |
| HeavyGunship | 160 | 18 | 0.65 |

수치는 각 프리팹 `ShipStatCompo > Stat Container > Stat Overrides`에 저장돼 있습니다. 공유 StatSO의 기본값을 바꾸지 않습니다. 새 등급 고유 능력은 추가하지 않았으며 우선 기본 성능 차이를 비교합니다.

Rare까지만 제작한 파일럿이므로 Rare 두 항목에는 다음 등급 합성 결과가 없습니다. 검사에서 이 두 항목은 제작 미완료 안내로 표시됩니다. Common→Uncommon→Rare는 각 함종의 `Merge Result`로 연결되어 있습니다. 동일 함종만 재료로 쓰도록 제한하지는 않습니다. 일괄 합성의 결과 기준은 [08번](08_함대편성_모집_합성.md)을 참고하세요.

## 챕터 배경 조절

`Create > SB > Stage > Environment Profile`로 프로필을 만들고 ChapterContainer의 `Environment Profile`에 지정합니다. `SampleScene/BackgroundRoot`에는 주간 하늘 3개, 원경 3개, 바다 3개의 Renderer가 명시적으로 연결돼 있습니다. 현재 운영 챕터는 기존 기본 외형을 사용합니다.

- Sky Sprite / Distant Sprite: 비우면 해당 씬 기본 그림. 새 그림은 기존 타일과 같은 월드 크기·피벗을 맞춥니다.
- Sky Tint / Distant Tint: 기본 RGB에 곱할 색. 기존 페이드 알파는 유지합니다.
- Sea Material: 같은 바다 셰이더의 재질을 복제해 연결합니다. `_TravelOffset` 속성과 기존 바다 좌표 설정을 유지하세요.
- 프로필을 비운 챕터에서는 기본 그림·색·재질로 복원합니다. 기존 PropertyBlock의 항해 거리와 페이드 알파는 보존합니다.

타일 간격·스크롤 속도·카메라·물살은 기존 Inspector에서 조절합니다. 프로필에 그림을 연결하는 것만으로 타일 크기가 보정되지 않습니다. 현상금의 밤 배경은 별도 BountyNightEnvironment 경로를 사용합니다.

## 운영 콘텐츠로 옮길 때

검증한 Enemy 프리팹과 Layout을 기존 챕터에 명시적으로 등록합니다. 아군을 실제 획득 목록으로 옮길 때는 데이터와 상위 등급을 모두 운영 카탈로그에 등록하고, 모집이 필요한 등급만 기존 모집 테이블에 추가합니다. Workbench에서 파일럿을 불러오는 행동은 운영 모집 확률을 변경하지 않습니다.

Obtain의 일반 전투는 여전히 무작위이며, 해적 Obtain은 기존 크리쳐 경로가 우선할 수 있습니다. 파일럿의 소개형 편성 이름이 실제 최초 조우 순서를 보장하지 않습니다. Sell 배열 길이는 실제 운송 구간 길이이므로 검증 없이 예시 8개를 일괄 등록하지 마세요.

## 이번 검증 범위

런타임·Editor·테스트 소스의 C# 컴파일과 신규 에셋의 GUID/슬롯/등급/합성 참조, 원본 보존을 정적으로 확인합니다. Unity Editor는 Licensing Client 연결 오류 뒤 초기화 중 종료되어 EditMode 테스트 실행과 Play Mode 전투·배경 전환 검증은 수행하지 못했습니다. 기존 게임의 `MerchantLedger needs an icon.` 로그를 이번 변경의 새 오류로 판정하지 않습니다.

런타임 217개 소스, Editor와 테스트 32개 소스, UNITY_EDITOR 정의를 뺀 런타임 소스 컴파일을 통과했습니다. 새 컴파일 오류는 없으며 기존 미사용 필드 경고 `RaidTargetMarker.sortingOrderOffset (CS0414)`가 있습니다. 신규 파일럿의 외부 참조 827개와 원본 프리팹·재질 체크섬을 확인했고, SampleScene은 컴포넌트 1개와 그 참조 이외의 기존 문서를 유지합니다. 기록: `QA/ContentProduction-20261103.json`.

## 주요 변경 파일

| 파일 | 역할 |
|---|---|
| `Assets/SB/Editor/ContentProductionWindow.cs` | 시험 실행·복귀·결과 기록 |
| `Assets/SB/Editor/ContentProductionValidator.cs` | 지정한 데이터의 등록·참조 검사 |
| `Assets/SB/Editor/StageEnemyLayoutEditorWindow.cs` | 저장된 편성을 Workbench로 보내기 |
| `Assets/SB/Scripts/Fleet/EscortShipData.cs`, `EscortShipCatalog.cs` | 명시적 합성 결과와 검증 |
| `Assets/SB/Scripts/GameFlowManager.cs`, `Stage/StageSpawnManager.cs` | Editor 시험 중 진행 보류와 직접 편성 생성 |
| `Assets/SB/Scripts/Stage/ChapterContainer.cs`, `ChapterEnvironmentProfile.cs` | 챕터 배경 데이터 |
| `Assets/SB/Scripts/Visual/ChapterEnvironmentController.cs` | 명시된 배경 Renderer 교체·복원 |
| `Assets/SB/Animations/Scenes/SampleScene.unity` | 주간 배경 컴포넌트와 Renderer 9개 연결 |
| `Assets/SB/Content/ProductionPilot` | 파일럿 에셋과 수치·편성 명세 |
| `Assets/SB/Editor/Tests/ContentProductionTests.cs` | 합성 결과·배경 복원 회귀 테스트 3개. 이번 세션은 컴파일만 확인 |
| `AgentScripts/BuildProductionPilot.py`, `VerifyProductionPilot.py` | 이번 파일럿 생성·정적 검사. 생성 도구는 기존 결과를 덮어쓰지 않음 |
