# 크라켄 보스 제작 기준

2026-11-05. 크라켄형 보스의 외형·애니메이션·전투 구성 기준이다. 초기 설계와 실제 첫 보스 구현을 함께 기록한다. 실제 에셋·코드 위치와 채택된 규칙은 마지막 구현 절을 기준으로 한다.

## 보스 제한 시간과 본체 사망 (2026-11-06)

- 사용자 요청으로 본체 체력과 함께 토벌 제한 시간을 표시한다. 후속 요청에 따라 BattleManager의 코드 기본값과 SampleScene 제한 시간을 60초로 확정했고 15초 경고는 유지한다. 등장 2.3초는 제한 시간에서 제외한다. HUD는 참고 이미지처럼 시계/청색 시간바·해골/적색 체력바의 얇은 두 줄이다.
- BattleManager는 HUD와 동일한 BossBattlePresentation.CurrentBoss를 전투 시작 시 참조하고 OnDeathEvent를 구독한다. 크라켄 본체가 죽는 순간 시간 차감을 중지하고, 기존 촉수 철수·침몰·전멸 집계·보상 순서를 기다린다. sinkSeconds 동안 시간이 끝났다는 이유로 이미 처치한 보스를 실패 처리하지 않는다.
- 시간 초과는 기존 StageBattleEndedEvent/StageFailedEvent의 BossTimeExpired 사유로 패배 처리하고 파밍으로 복귀한다. 본함 침몰 등 다른 패배와 구분한다. 재도전에서 제한 시간과 경고를 초기화한다.
- SampleScene 참조 저장 및 Play Mode 통합 검증 완료. 제한 직전 본체 처치→카운트다운 정지→승리 1회→운송 진입까지 확인했다. 상세 UI·검증 위치는 UI_InGame_Cargo.md의 최신 보스 HUD 항목을 참고한다.

## 확정된 방향

- 기존 함선 전투처럼 머리(핵심 본체), 전열 방어 촉수, 후열 공격 촉수를 독립된 전투 단위로 구성한다.
- 보스 전체는 하나의 생물로 보인다. 각각의 부위가 별도의 몬스터처럼 돌아다니지 않는다.
- 머리는 재사용하고 촉수 종류·도구·배치·공격을 교체해 여러 보스를 만든다.
- 전열 촉수는 굵고 큼직한 쇠사슬이 여러 겹 감겨 방어 역할이 읽혀야 한다.
- 후열 촉수는 바닷속 도구나 난파선 잔해를 건져 무기로 사용한다.
- 공격 빈도는 낮고, 한 번 공격할 때 전체 열에 큰 피해를 주는 방향이다. 구체적인 대상 범위와 피해량은 구현 시 정한다.
- 공격 사이에도 수중 탐색·도구 인양·긴장·회복 동작이 이어져야 한다.
- 완전 측면, 기존 크리쳐의 굵은 어두운 자주색 윤곽선·보라색 몸·금빛 눈·짙은 청록색 물체 색감을 유지한다.

## 기존 구조에서 재사용할 부분과 주의점

| 구분 | 재사용 방향 | 주의점 |
| --- | --- | --- |
| 체력·피해·상태 | `Enemy : Ship`, `EntityHealth`, 함선 스탯/효과 수신 구조 | 머리에 플레이어 `MainShip`을 직접 사용하지 않는다. `MainShipDeadEvent`는 플레이어 패배를 호출한다. |
| 전·중·후열 | 기존 `SpawnSlot`, `TargetSelector`, 적 로스터 | 외형 Transform과 논리 슬롯을 구분한다. 적 전열은 x=0이다. |
| 방어 | 기존 `FleetEffectDefinition` 계열을 활용 | `ImmediateRearProtection`은 같은 줄 바로 뒤 한 칸만 보호한다. 전열 촉수 하나가 후열·머리 전부를 자동으로 보호한다고 가정하지 않는다. |
| 공격 | 기존 공격 컴포넌트와 애니메이션 타격 이벤트 | 촉수마다 공격 컴포넌트를 교체한다. 그림이나 Animator만 바꿔 공격 판정까지 바꾸지 않는다. |
| 흔들림 | `AttackImpactFeedback`와 공격 타입 | 준비 동작에는 실제 명중 흔들림을 넣지 않는다. 전체 함대 타격 시 피해 대상 수만큼 흔들림을 중첩하지 않는다. |
| 전투 종료 | 기존 보스 도전/적 처치 이벤트 흐름 | 머리 처치가 보스 종료인지, 모든 부위 처치가 종료인지 명시적으로 연결해야 한다. |
| 등장·보상 | 기존 `BossBattlePresentation` 흐름 | 현 연출의 함선 접근·포격·난파선 전제를 확인하고 크라켄용 표현을 연결한다. |

머리 사망 → 촉수 공격 중지 → 남은 촉수 퇴장 → 보스 승리 처리 순서를 권장한다. 이는 구현 제안이다. 촉수마다 보스 보상을 중복 드롭하거나, 퇴장 때문에 적 처치 집계가 남지 않게 한다.

## 애니메이션 목록 — 머리

| 상태/클립 | 보여줄 동작 | 제작 기준 |
| --- | --- | --- |
| 등장 | 수중 그림자 뒤 머리와 눈이 떠오름 | 몸 대부분은 수중. 전열 촉수 등장과 시간차를 둔다. |
| 기본 대기 | 완만한 몸통 호흡, 작은 수면 상하 움직임 | 전체 그림을 같은 비율로 늘였다 줄이는 동작으로 대체하지 않는다. |
| 눈 깜박임 | 열림 → 반쯤 닫힘 → 닫힘 → 반쯤 열림 → 열림 | 눈꺼풀을 스프라이트 프레임에 직접 그린다. 눈 압축/덮개로 순간적으로 없애지 않는다. |
| 시선·경계 | 눈동자가 함대 쪽을 추적하고 눈썹이 긴장 | 원래 눈 모양·윤곽을 유지하며 작은 변화로 표현한다. |
| 공격 지휘 반응 | 후열 인양 중 집중, 타격 직전 힘을 줌 | 실제 공격 판정은 후열 공격 컴포넌트가 소유한다. |
| 일반 피격 | 눈살·짧은 몸통 반동·호흡 회복 | 연사 피격이 매번 전체 동작을 처음으로 되돌리지 않는다. |
| 큰 충격 반응 | 방어 촉수가 쓰러질 때 놀라거나 움찔 | 일반 피격보다 큰 반응. 별도 무방비/추가 피해 기믹은 아직 확정하지 않는다. |
| 큰 공격 후 반응 | 힘이 빠진 표정과 짧은 가라앉음 | 촉수의 공격 후 회복과 함께 연결한다. |
| 사망·퇴장 | 눈의 힘이 풀리고 머리가 가라앉음 | 죽은 뒤 깜박임·공격 지휘·피격 반응을 중지한다. |

## 애니메이션 목록 — 전열 방어 촉수

| 상태/클립 | 보여줄 동작 | 제작 기준 |
| --- | --- | --- |
| 등장 | 굵은 촉수가 솟아올라 사슬을 조이고 방어 자세로 말림 | 사슬도 촉수의 곡률을 따라간다. |
| 방어 대기 | 낮고 단단하게 버팀, 끝부분만 느리게 움직임 | 후열처럼 크게 휘두르지 않아 역할을 구분한다. |
| 일반 피격 | 몸이 짧게 눌렸다 돌아오고 사슬이 팽팽해짐 | 매번 크게 젖혀지거나 보호 기능을 끊지 않는다. |
| 강한 피격 | 한 번 크게 밀려났다가 사슬로 버팀 | 큰 반응과 실제 방어 해제는 별개다. |
| 방어 복귀 | 촉수가 다시 말리며 제 위치를 잡음 | 다음 피격/대기로 자연스럽게 이어진다. |
| 사망·퇴장 | 힘이 풀리며 사슬과 촉수가 물속으로 떨어짐 | 타깃·보호 효과 해제 시점을 퇴장 끝까지 미루지 않는다. |

전열 촉수는 기본적으로 공격 클립이 필수가 아니다. 공격 능력을 추가하는 변종만 별도 공격 모듈을 붙인다.

## 애니메이션 목록 — 후열 공격 촉수

| 상태/클립 | 보여줄 동작 | 이벤트/연결 |
| --- | --- | --- |
| 등장 | 물을 가르며 올라와 대기 위치를 잡음 | 공격 타이머와 등장 상태를 분리한다. |
| 수중 탐색 | 촉수 끝을 물속에 넣어 도구를 더듬음 | 공격 사이의 대기 행동. 매 공격마다 도구를 바꿀 필요는 없다. |
| 도구 잡기 | 끝부분이 손잡이·잔해를 확실히 감쌈 | `ToolAttach`: 손잡이 기준점과 촉수 Grip을 맞춘다. |
| 도구 인양 | 물건의 무게에 먼저 끌렸다가 천천히 건짐 | 물방울·물보라는 이펙트로 분리한다. |
| 공격 준비 | 도구를 뒤/위로 끌어올리고 몸 전체에 힘을 모음 | 실제 피해가 발생하지 않는 준비 구간. |
| 준비 유지 | 무거운 도구를 든 채 작게 떨며 버팀 | 반복 가능한 짧은 루프. 긴 준비 시간을 정지 프레임으로 채우지 않는다. |
| 공격 실행 | 촉수를 크게 펴며 도구를 휘두르거나 내려침 | `AttackHit`: 공격 범위·피해는 공격 모듈에서 한 번 처리한다. |
| 공격 후 잔동작 | 도구 무게를 따라 끝부분이 늦게 끌려감 | 머리까지 짧게 반응하고 수면이 출렁인다. |
| 회복 | 처진 촉수를 끌어와 다음 대기로 복귀 | 타격 이후 뚝 멈추거나 바로 처음 자세로 튀지 않는다. |
| 일반 피격 | 도구를 놓치지 않는 짧은 국소 반동 | 준비 시간을 초기화하지 않고 현재 준비 자세를 유지한다. |
| 사망·퇴장 | 쥔 힘이 풀리고 도구와 함께 가라앉음 | `ToolRelease`, 진행 중인 공격 판정 취소. |
| 공격 취소/도구 놓침 — 선택 | 준비 중 충격을 받아 도구를 놓침 | 경직 게이지·중단 조건을 채택할 때만 제작한다. 현재 확정 기믹이 아니다. |

닻·돛대의 무게중심과 공격 궤적은 서로 다르므로 각 도구에 맞는 인양·준비·공격·회복 클립 묶음을 사용한다. 도구 스프라이트만 바꾸고 똑같은 궤적으로 휘두르는 구조로 고정하지 않는다.

## 조립 구조 제안

`KrakenEncounterRoot`는 머리·촉수 참조와 전투 종료를 묶는다. 자체 체력·공격을 중복 보유하지 않는다. 전투 단위는 각각 독립된 `Enemy`이며 기존 적 로스터에 등록한다.

| 구성 | 책임 | 재사용/교체 범위 |
| --- | --- | --- |
| `KrakenHead` | 보스 본체 체력, 눈·표정·본체 애니메이션 | 공통 머리 프리팹 재사용 |
| 방어 촉수 프리팹 | 개별 체력, 보호 효과, 사슬 표현, 방어 피격 반응 | 사슬·갑각·방패 등으로 교체 |
| 공격 촉수 프리팹 | 개별 체력, 타기팅, 공격 컴포넌트, 촉수 리그 | 도구/공격 종류에 따라 교체 |
| 촉수 표현 컴포넌트 | 부위 흔들림·피격·애니메이션 이벤트 | 머리 리그와 독립 |
| 도구 프리팹 | 외형, 손잡이 기준점, 충돌 연출 위치 | 촉수 Grip에 부착. 자체 피해 타이머 없음 |
| 보스 조합 데이터 | 머리, 촉수 프리팹과 슬롯, 명시적 보호 대상, 스탯/공격 설정 참조 | 새 크라켄은 조합 데이터와 필요한 촉수 변종만 추가 |

새로운 보스 조합에 `KrakenKind` 분기문을 계속 추가하지 않는다. 당장은 크라켄에 필요한 조립 범위만 만들고 범용 보스 프레임워크로 확장하지 않는다.

머리 Animator에서 모든 촉수 Transform을 직접 제어하지 않는다. 촉수 교체 시 머리 애니메이션을 다시 만들 필요가 없어야 한다. 같은 원칙으로 도구별 피해 판정 코드를 머리/표정 컴포넌트에 넣지 않는다.

## 리그·참조·이벤트 기준

- 각 전투 단위의 Root는 논리 슬롯·피격 기준을 유지하고, 하위 VisualRig에서 몸체를 움직인다.
- 촉수는 Base / Mid / Tip으로 나눠 뿌리→중간→끝의 시간차가 읽히게 한다. 바닥 전체가 수면 위로 들리지 않도록 Base를 고정한다.
- 공격 촉수 Tip에 `ToolGrip`, 도구에 `GripAnchor`를 명시한다. 두 기준점을 맞춰 무기를 쥔다.
- 각 부위에 `HitAnchor`, `WaterContact`를 지정한다. 도구에는 필요한 경우 별도 `ImpactAnchor`를 둔다.
- SpriteRenderer·관절·Grip·피격점·보호 대상은 프리팹/조합 데이터에서 명시적으로 연결한다. 이름 검색이나 매 프레임 전체 탐색으로 찾지 않는다.
- `ToolAttach`, `AttackHit`, `AttackEnd`, `ToolRelease`는 Animator/리그와 게임플레이 사이의 의미가 고정된 이벤트다. 중복 이벤트에도 한 공격이 두 번 피해를 주면 안 된다.
- 전체 함대 타격은 명중 시 살아 있는 유효 대상 목록을 한 번 확정하고 대상당 한 번 적용한다. 기존 피해 감소·보호 수신 경로를 통과시킨다.
- 머리 반응은 촉수의 준비 시작/타격/상실 이벤트를 받는다. 촉수별 공격 타이머를 머리와 이중으로 돌리지 않는다.

## 재생·상태 우선순위

1. 사망/전투 종료가 최우선이다. 공격 이벤트·도구 부착·피격 반응을 중단한다.
2. 공격 준비→실행→회복은 하나의 연속 동작이다. 일반 피격은 눈·국소 관절·짧은 오프셋으로 얹고 공격 재생을 초기화하지 않는다.
3. 강제 중단은 별도 기믹을 채택한 경우에만 발생한다. 피해를 받았다는 사실만으로 매번 공격을 취소하지 않는다.
4. 대기/탐색/깜박임은 위 동작을 방해하지 않는다. 타격 직전에는 눈을 집중시키고 긴 깜박임을 피한다.
5. 대기 루프와 깜박임은 개체마다 시작 위상 및 약 0.9~1.1배 속도 차이를 준다. 공격 준비·판정 시간은 해당 무작위 속도에 종속시키지 않는다.
6. 피격 점멸·준비 강조·도구 반짝임은 구분한다. 피격 피드백을 지우는 머티리얼 덮어쓰기를 피한다.

## 수면·풀링·화면 검증

- 수중색은 현재 해역의 바다색과 연동한다. 몸 대부분은 잠기되 눈·사슬·준비 중인 도구가 읽혀야 한다.
- 등장·회복의 몸체 오프셋이 수면 높이까지 끌어올리지 않게 한다. 물 접촉 위치와 스프라이트를 함께 확인한다.
- 재사용 시 체력, 공격 진행, 도구 부착, 사슬 반동, 눈 프레임, 깜박임 위상, 타깃, 타격 이벤트 처리 여부, 준비 강조, 보호 연결을 초기화한다.
- 머리/촉수 모두 같은 수면 호흡을 그대로 복사하지 않는다. 머리는 무겁고 느리게, 방어 촉수는 작고 단단하게, 공격 촉수는 끝부분과 도구에 큰 시간차를 준다.
- 실제 1080×1920 구도에서 전열 사슬과 후열 도구가 구분되는지 확인한다. 큰 촉수가 함선·머리·체력 정보를 지나치게 가리지 않아야 한다.
- 같은 머리로 방어 촉수와 공격 촉수를 각각 다른 변종으로 교체해 참조·애니메이션·공격 이벤트가 유지되는지 확인한다.
- 일반 피격 연사 중 준비 완료, 촉수 준비 중 사망, 머리 사망 직전의 타격 이벤트, 풀 재등장, 보호 촉수 제거 시 타깃 갱신을 검증한다.

## 초기 설계의 결정 항목

- 머리 사망 즉시 보스 승리 처리와 남은 촉수 일괄 퇴장을 채택할지.
- 전열 촉수가 보호하는 대상 범위: 바로 뒤 한 칸 또는 명시적으로 연결한 부위들.
- 전체 열 공격이 본선 포함 함대 전체인지, 특정 열/줄 단위인지와 피해 분배 방식.
- 후열 공격 중단 기믹 채택 여부. 준비 중 피해 누적에 따른 도구 놓침은 아직 제안 상태다.
- 첫 공격 도구와 준비/공격/회복 시간. 애니메이션 제작 전 도구와 타격 궤적을 먼저 고른다.

## 첫 보스 구현 — 2026-11-05

- 1챕터 `Chapter_01.bossLayout`에 `Assets/SB/Data/Bosses/Kraken/Chapter01_KrakenBoss.asset`을 연결했다. 일반 크리쳐 웨이브와 다른 챕터 배치는 변경하지 않았다.
- 배치는 적 전열 x=0의 0·3·6번 슬롯에 방어 촉수, 적 후열 x=2의 2·8번 슬롯에 닻 공격 촉수, 5번 슬롯에 머리다. 논리 슬롯은 유지하고 실제 위치는 `KrakenSpawnPoints`의 명시적 참조를 사용한다. 머리의 자체 spawnOffset은 0이다.
- 재사용 프리팹: `Assets/SB/Prefabs/Bosses/Kraken/`의 `KrakenHead`, `KrakenChainGuard`, `KrakenAnchorArm`, `KrakenAnchorArmDelayed`, `KrakenAnchorTool`.
- 보스의 조합 데이터는 기존 `StageEnemyLayout`을 사용한다. 별도의 중복 보스 조합 SO나 보스 종류별 분기문은 추가하지 않았다.
- 공격 설정은 `AnchorSweep.asset`의 `KrakenAttackProfile`에 둔다. 다른 도구는 도구 프리팹과 공격 프로필/공격 컴포넌트를 교체한다.
- 머리 900 HP, 방어 촉수 350 HP, 공격 촉수 260 HP, 공격 피해 기본값 32로 시작한다. 방어 촉수 자체는 `KrakenChainArmor`의 0.65배 피해를 받는다. 이 수치는 초기값이며 플레이어 성장 구간에 맞춘 정식 밸런싱 완료를 뜻하지 않는다.
- `ChainRowProtection.asset`은 같은 줄 뒤쪽 크라켄 부위를 직접 타깃에서 보호하고 피해를 0.8배로 줄인다. 보호를 무시할 수 있는 작살 함선은 기존 타깃 규칙을 유지한다. 방어 촉수 사망 즉시 보호가 해제된다.
- 머리가 죽으면 남은 촉수가 공격을 중단하고 함께 잠긴다. 퇴장 뒤 기존 적 처치 집계로 승리한다. 보상 컴포넌트는 머리에만 있다.
- `Enemy`의 기존 사망 처리를 기본 동작이 동일한 `protected virtual OnDefeated`로 분리했다. `KrakenPartEnemy`만 1.15초 침수 뒤 기존 보상·디스폰 처리를 호출한다.
- 전체 함대 타격은 현재 전투의 살아 있는 본선·호위함을 대상으로 각각 한 번 적용한다. 피해는 기존 `EntityHealth.ApplyDamage`를 거치므로 피해 감소·본선 보호 규칙을 유지한다. 카메라 흔들림은 공격 한 번에 한 번 요청한다.
- 준비 중 피해를 받아도 공격 타이머는 유지한다. 별도 경직 게이지나 도구 놓침 기믹은 구현하지 않았다.
- 현재 공격은 탐색 0.9초 → 인양 1.15초 → 준비 유지 0.9초 → 휘두르기 0.68초 → 회복 1.6초 → 쿨타임 3.4초다. 두 공격 촉수의 최초 지연은 각각 1초와 4.6초이며, 실제 명중은 휘두르기 진행도 48%에서 한 번 발생한다. 초기 버전의 길고 정적인 대기는 무게 있는 인양·내려찍기로 교체했다.
- `KrakenPartPresentation`은 부위별 절차적 리그 동작, 피격 반동, 인양/도구 Grip, 침수, 수면 접촉을 담당한다. Animator가 머리에서 모든 촉수 Transform을 움직이는 구조가 아니다. 눈 깜박임은 `KrakenHeadFrames.png`의 열린 눈·반감김·닫힌 눈 스프라이트로 재생한다.
- `KrakenSurface.shader`는 촉수의 끝부분 휨과 해역색 수중 표현을 담당한다. 해역색은 StageSpawnManager가 현재 챕터의 SeaMaterial에서 전달한다.
- 기존 보스 HUD·보상 흐름을 사용하고, 크라켄 등장은 함선 항해 연출 대신 2.3초 동안 수중에서 떠오르는 방식으로 연결했다. 이미 침수한 크라켄을 난파선으로 다시 복제하지 않는다.
- `MainShipDefeatDirector`의 적 함선 최종 포격 연출은 크라켄에도 적용하지 않는다. 호위함이 전멸한 뒤에도 크라켄 공격이 본선을 직접 타격해 기존 패배 흐름으로 연결한다.
- `MainShipDestruction`은 일반 함선전에서 HP 피해를 차단한다. 크라켄 전투 시작 시에만 `SetCombatDamageEnabled(true)`로 HP 피해를 허용하고, 전투 종료·풀 반환·다음 전투 초기화 때 원래 모드로 복구한다. 최종 포격만 건너뛰고 이 피해 차단을 그대로 두면 본선이 무적 상태로 남으므로 두 규칙을 함께 연결해야 한다.
- 최초 에셋 제작 도구는 `AgentScripts/BuildKrakenBoss.cs`다. 재실행 시 해당 크라켄 에셋 설정을 다시 작성하므로, 이후 Inspector 조정 값을 유지하려면 필요 항목만 수정한다. 자동 실행되는 Editor 스크립트가 아니다.

### 플레이 검증 결과

- 실제 1챕터 보스 도전 호출에서 머리 1·방어 촉수 3·닻 촉수 2를 확인했다. HUD 이름은 `쇄사슬 크라켄`이다.
- 원피해 10에 사슬 방어 촉수의 실제 피해 6.5를 확인했다. 중앙 방어 촉수 사망 직후 머리의 직접 타깃 보호가 해제됐다.
- 준비 중 피격으로 공격 단계/진행도가 초기화되지 않았고, 첫 휘두르기에서 현재 함대 6척을 대상으로 한 번씩 타격했다.
- 검증용 직접 피해로 머리를 처치했을 때 모든 잔여 부위가 사망/퇴장 상태로 전환되고 활성 크라켄이 0이 된 뒤 기존 보상 흐름을 거쳐 2챕터 운송으로 진행했다. 이는 자연 전투 난이도를 검증한 결과와는 구분한다.
- 패배 검증에서는 호위함 5척을 검증용 피해로 제거하고 본선 HP를 20으로 맞춘 뒤 실제 크라켄 타격으로 패배 이벤트가 발생하는 것을 확인했다. 일반 전투 복귀 후 보스 재도전 가능 상태, 활성 크라켄 0을 확인했다.
- 검증 기록: `Temp/KrakenBuild/Verification/`, 공격 단계별 실제 화면: `Temp/KrakenBuild/PlayReview/`. 테스트 조작은 Play Mode 안에서만 수행했으며 영구 함대 편성/강화 수치는 바꾸지 않는다.

### 시안 비율·전용 배치 보정 (2026-11-05)

- 머리와 촉수는 늘린 기존 이미지 대신 두께감 있는 새 스프라이트로 교체했다. 머리는 볼륨 있는 외투막과 짧은 얼굴, 촉수는 굵은 갈고리 형태다. 눈 뜸·반감김·감김 세 프레임도 함께 교체했다.
- `SampleScene/StageSpawnManager/EnemySpawnPoints/KrakenBossSpawnPoints`에 DefenseUpper/Middle/Lower, AttackUpper/Lower, Head를 배치했다. `StageSpawnManager.krakenSpawnPoints`에 명시적으로 연결한다. 일반 적은 기존 spawnPoints를 그대로 사용한다. 크라켄 포인트 누락은 기존 배치 검증에서 오류로 드러난다.
- 머리는 균일 배율 1.35다. 촉수는 새 그림 기준 폭만 6% 줄인 (0.94,1,1)이다. 머리 VisualRig Y는 0.13, 촉수는 0.02다. 촉수 PPU는 470이며 피벗은 (0.74,0.10)이다. 최초 보정에서 썼던 1.5/0.7 늘이기는 사용하지 않는다.
- 첫 참고 사진에 맞춰 전열 촉수 3개와 머리 위아래 후열 촉수를 배치했다. 후열 촉수는 머리 뒤에 그린다. 머리 포인트는 로컬 (2.25,0.73)이다.
- AnchorSweep의 GripLocalPosition은 (-0.55, 0.70)이며 닻 프리팹의 균일 배율은 0.70이다.
- 수동 재적용 도구는 `AgentScripts/RefineKrakenLayout.cs`이다. 기본 생성 도구 실행 후 전용 포인트 생성이 필요하면 이 도구를 실행한다. 실행 중 자동 탐색·자동 생성하는 런타임 구조는 아니다.
- 실제 첫 보스 도전에서 6부위 등장과 원래 논리 슬롯, 전체 함대 6개 대상 타격을 확인했다. Play Mode 종료 후 장면에 테스트 크라켄은 남기지 않았다.

### 유연한 촉수 모션·수면 보정

- 전용 포인트 부모의 Y는 -0.85다. 이전 -0.30보다 0.55 더 내렸다. 하단 부위 포인트는 화면 하단에 걸리지 않게 조절했다. 머리 waterlineOffset은 -0.20으로 얼굴을 드러내고, 촉수는 +0.08과 짧은 침수 페이드로 잘린 밑동을 가린다. 수면 접촉 표현과 체력바 위치도 함께 맞춘다.
- 촉수는 인스턴스별 20×20 격자 메시(441정점)를 한 번 만든다. 불규칙한 Tight 메시 대신 규칙적인 격자에서 몸통 휨·끝 지연·근육 파동을 변형하고, 공격 시 밑동은 수면에 고정한다. 원본 SpriteRenderer는 참조용으로만 남기고 중복 렌더링하지 않는다. Mesh는 부위 파괴 시 해제한다.
- 대기 중 수축·팽창과 촉수별 위상 차이를 적용한다. flexAmount는 방어 0.12, 공격 0.15다. 공격 준비·타격·복귀에도 휨이 이어지며 공격 타이머는 그대로다.
- 수중 탐색 침하는 -0.5에서 -0.23으로 완화했다. 도구 Grip은 휨에 맞춰 뒤따른다.
- 연속 8프레임(0.25초 간격)에서 몸통·끝 변형 값과 실제 화면 변화를 확인했다. 기록은 `Temp/KrakenMotionReview/`에 있다. 새 모션의 런타임 오류는 없으며, 기존 MerchantLedger 아이콘 누락 오류는 별개다.

### 겹침·공격 무게감 재검토

- 각 부위의 SortingGroup을 명시적으로 연결한다. 후열 위/아래는 20/26, 머리는 30, 방어 위/중앙/아래는 40/43/46이다. 포즈·피격·바운딩 박스가 바뀌어도 이 순서는 바꾸지 않는다.
- 반복 피격으로 방어 촉수 전체가 밝아졌다 어두워지는 효과는 제거했다. 피해 숫자와 짧은 버팀 동작은 유지한다. 머리·공격 촉수 발광도 약하게 제한한다.
- 닻을 위·뒤로 당기는 WindupOffset=(0.07,0.12), 내려찍는 StrikeOffset=(-0.28,0.05)을 공격 프로필에서 조절한다. 이전 큰 변위는 팔이 띠처럼 늘어나 보여 폐기했다. 촉수는 작은 말림·굽힘 범위 안에서 유지하고, 도구의 별도 회전으로 큰 준비·내려찍기를 만든다. 타격 뒤 잠깐 버티고 천천히 복귀한다.
- 준비 중 머리가 눈을 좁히고 다른 부위도 작게 버티며 한 생물로 반응한다. 함대 전체 피해와 성공 시 한 번의 화면 흔들림은 유지한다. 피해량 자체는 올리지 않았다.
- `ReviewKrakenPolish`에서 Play Mode 안에서만 HP를 임시로 높여 양쪽 공격의 준비·타격·회복을 연속 촬영했다. 35프레임 동안 정렬값 유지, 방어 발광 0, 각 공격의 함대 6개 대상 타격을 확인했다. 임시 HP는 Play Mode 종료로 제거한다. 정식 난이도 검증과 구분한다.
- 참고한 공식 자료: [Riot, Modernizing the Monk](https://www.leagueoflegends.com/en-au/news/dev/dev-modernizing-the-monk/)의 비대칭 동작 타이밍과 무게감, [Clarity in League](https://www.leagueoflegends.com/en-us/news/dev/clarity-in-league/)의 시각적 우선순위·노이즈 원칙, [Sea of Thieves 1.4.0](https://www.seaofthieves.com/release-notes/1.4.0)의 크라켄 타격 공격 사례. 직접적인 모션 설계는 이 게임의 측면 함대 화면에 맞춰 조정했다.

### 한 몸으로 보이는 수중 구조와 부위별 모션

- `KrakenSubmergedTorso.png`와 `KrakenSubmergedBody`는 머리 밑의 큰 수중 몸통과 각 촉수 밑동을 연결한다. 별도 적·타깃·체력은 없다. 머리 프리팹의 소유 컴포넌트가 현재 조합에 속한 촉수 참조만 전달받아 표시한다.
- 수중 본체는 모든 부위 뒤의 SortingGroup 10에 그리며, 현재 해역색으로 강하게 물들이고 0.34 불투명도로 보인다. 뿌리는 부드러운 가장자리와 약간 더 강한 농도로 연결을 읽히게 한다. 머리 퇴장·풀 반환 시 표시 오브젝트와 메시를 제거한다. 다음 전투에 잔상을 남기지 않는다.
- 바인딩은 `KrakenHead/KrakenEncounter.submergedBody` → `KrakenSubmergedBody`의 owner, torsoSprite, submergedMaterial이다. 기본 생성 도구로 머리 프리팹을 다시 만들었다면 `AgentScripts/InstallKrakenBody.cs`도 실행해 다시 연결한다.
- 전열 위 촉수는 넓은 좌우 유영과 끝 지연, 중앙은 느린 말아 쥐기와 수축, 아래는 간헐적인 눌러 버티기·풀기를 한다. 단순히 같은 동작의 시작 시간만 달리하지 않는다. rowMotionRates=(0.95,0.72,1.15)로 속도를 조정한다. 후열은 해당 위·아래 동작에 공격 단계별 닻 회전을 더한다.
- 몸통 휨/끝 굽힘을 각각 ±0.17/±0.16 안에 제한했다. 격자 메시 UV 범위는 생성에 쓴 sprite.rect와 동일하게 사용해 trim 경계에서 잘리지 않게 한다.
- 35개 연속 프레임에서 서로 다른 전열 동작 곡선, 고정된 부위 순서, 양쪽 닻 공격의 6개 함대 대상 타격을 확인했다. 이전 큰 변위의 납작한 띠 형태는 더 이상 사용하지 않는다.

### S자 유연 동작 보강

- 사용자가 제공한 S자 굽힘 참고에 맞춰 중간과 위쪽이 반대 방향으로 휘는 변형을 추가했다. 전체 회전·이동만으로 동작을 대체하지 않는다. 수중 밑동은 유지한다.
- `_MuscleCurve`는 중간 S자 굽힘, 수축, 끝 말림을 나눠 제어한다. 위는 큰 교대 굽힘과 끝 지연, 중앙은 더 느린 말아 올림·압축, 아래는 접어 버티기와 빠른 풀기로 설정한다.
- `rowSCurveAmounts=(0.30,0.35,0.27)`은 행별 S자 굽힘 크기다. `rowMotionRates`와 별도로 Inspector에서 조절한다. 공격 타이머·피해·정렬값은 바꾸지 않는다.
- 닻 Grip도 같은 S자 변형 위치를 따라가서 살에서 떨어지지 않게 했다. 격자 전체를 늘이는 큰 공격 변위는 복구하지 않는다.
- 35프레임에서 세 방어 촉수의 S자·말림 곡선이 서로 다르고, 정렬 순서 고정 및 양쪽 공격의 6개 대상 타격을 확인했다.


### 현재 적용 방식: 스프라이트 프레임 애니메이션 (이전 변형 방식 폐기)

- 사용자 지시: 셰이더로 촉수 모양을 변형하지 않는다. 앞 절들의 격자 메시·S자 셰이더 변형은 시행 이력이며 현재 구현에서는 제거했다. `KrakenPartPresentation`에 변형 메시 생성이나 굽힘 파라미터는 없다. `KrakenSurface`는 수면 색과 침수 페이드만 담당한다.
- 새 원화 `KrakenTentacleAnimation.png`는 4×4, 총 16포즈다. 전열 위 00~03, 중앙 04~07, 아래 08~11, 후열 12~15를 사용한다. 휘거나 말리는 실루엣 변화는 실제 그림 프레임으로 표현한다.
- `Assets/SB/Animations/KrakenFrames/`에 GuardUpper, GuardMiddle, GuardLower, AttackIdle, AttackWindup, AttackStrike, AttackRecover의 7개 Animation Clip과 KrakenTentacle.controller가 있다. Body의 Animator가 SpriteRenderer.m_Sprite를 재생한다. 촉수별 시작 위상과 대기 재생 속도를 달리한다.
- 공격 준비·타격·복귀는 실제 프레임 클립을 선택한다. 도구 Grip의 위치 곡선도 클립에 넣었다. 전투 타이머·명중 판정은 기존 공격 컴포넌트가 담당한다. 머리 눈 깜박임은 기존 세 프레임을 유지한다.
- 재설치는 `AgentScripts/InstallKrakenFrameAnimations.cs`를 사용한다. 기본 크라켄 프리팹 생성이나 RefineKrakenLayout 실행 뒤 이 도구를 마지막에 실행한다. 원본 SpriteRenderer를 켜고, 런타임 변형 MeshRenderer는 만들지 않는다.
- 연속 35프레임에서 각 전열이 지정된 네 스프라이트를 실제로 재생하고 후열도 12~15를 재생하는 것을 확인했다. 양쪽 닻 공격은 함대 6개 대상 타격을 유지했다.


### 프레임 사이 끊김 보정 (16-frame revision)

- 각 동작을 4포즈에서 16개 연속 프레임으로 다시 제작했다. KrakenSmoothUpper/Middle/Lower/Attack.png 네 장, 총 64프레임을 사용한다. 이전 4포즈 시트는 현재 클립에서 사용하지 않는다.
- 인접 그림의 형태 차이를 줄이고 16프레임 전체를 순서대로 재생한다. 대기 클립 원본 간격은 위 0.084초, 중앙 0.094초, 아래 0.078초이며 개체 속도 배율을 별도 적용한다. clip.frameRate 숫자만 바꾸거나 같은 그림을 복제한 방식이 아니다.
- 임포트 때 각 셀 아래쪽의 불투명한 밑동을 기준으로 피벗을 맞춘다. PPU는 동일하게 유지하며 프레임마다 몸 전체를 확대하거나 축소하지 않는다. 이는 에셋 제작 단계의 정렬이며 런타임 자동 보정이 아니다.
- 대기에서 공격 준비로 전환할 때 현재 표시 중인 공격 프레임에 맞는 정규화 시간에서 클립을 시작해 초기 포즈로 튀지 않게 했다. 셰이더 변형은 사용하지 않는다.

### Smoother 32-frame revision (current)

- `KrakenFluidUpper/Middle/Lower/Attack.png` each contain 32 sequential drawings (8 columns by 4 rows), 128 sprites total. `InstallKrakenFrameAnimations` slices these sheets and rebuilds the existing seven clips. Earlier 4-pose and 16-frame sheets are superseded.
- Keep original cycle durations and row speed differences. Add intermediate poses instead of duplicating frames or merely raising `clip.frameRate`. Basal-foot registration and constant pixels-per-unit remain import-time operations.
- All attack pose clips loop; preserve the Animator's normalized pose phase through idle, windup, strike, recovery and idle. This avoids the mid-windup freeze and reset to pose zero. Combat phase durations and damage timing remain in the attack profile.
- ToolGrip position curves close at the first key and use smooth tangents. Flesh animation uses sprite drawings, with no shader deformation or runtime mesh bending.

#### 32-frame installation verification (2026-11-05)

- The previous installed clips still referenced 16-frame `KrakenSmooth` sheets; the 32-frame installer had not been applied and Middle/Lower sheets were missing. Completed both sheets and installed all four `KrakenFluid` sheets: 128 sprites, 32 distinct poses in each of the seven clips.
- Previous Windup/Strike/Recover clips did not loop. They now loop and share the same pose order, allowing the existing phase-preserving presentation code to continue through a long windup without freezing at its final drawing.
- Import-time foot registration preserves immersion and a constant PPU preserves world size. Rounded grid boundaries handle sheet dimensions that are not exact multiples of 8 by 4. Existing prefab scales, rowMotionRates and controller states are preserved.
- ToolGrip loop endpoints match both position and tangent. Clip stop times are set after all curves are rebuilt to avoid an extra hold at the seam. Attack profile timings and damage are unchanged.
- Play Mode review captured 35 frames across attack phases. Both attack arms hit six fleet targets once during the review; sorting groups remained 20/26, 30, 40/43/46. Validation health overrides were confined to Play Mode. Existing MerchantLedger icon and play-exit SeaVoyageMotor reference errors are unrelated to these animation assets.

### Current attack: fleet-wide underwater ambush (2026-11-05)

- Confirmed user direction: dive underwater, surface immediately beneath ships and crush the entire fleet in one attack. This supersedes the single-ship ambush proposal and the older anchor swing. No anchor is displayed.
- `KrakenSweepAttackCompo` snapshots every living main ship and escort from the current battle roster at attack entry. Each locked target has its own visible `KrakenFleetAmbushTentacle` and water warning. All contact drawings reach their targets at the same HitFraction; each ship receives damage once through EntityHealth. Camera impact is requested once per attack.
- `KrakenAmbushView` owns the 32 sprite drawings, explicit contact anchor, waterline, warning and draw order for one ship. The part presentation reuses these views across attacks; its original arm dives and returns at the boss. Sprite drawing animates the flesh; no shader deformation is used. Every child renderer is explicitly assigned the target's Ship sorting layer as well as its SortingGroup.
- Reinstallation: `AgentScripts/InstallKrakenAmbush.cs` slices KrakenAmbush.png, creates/updates the view prefab and connects both existing attack-arm prefabs. Run it after rebuilding the base boss. Existing AnchorSweep.asset and arm prefab paths are retained for GUID/reference compatibility.
- Inspector controls: SearchSeconds=dive, LiftSeconds=underwater travel, PrepareSeconds=warning, SwingSeconds=emerge/crush, HitFraction=single contact, RecoverySeconds=release/return; AmbushScale and MainShipScaleMultiplier control drawing sizes. ContactRadius governs a miss when a ship leaves its warned location. DamageMultiplier is unchanged.
- Final Play Mode verification: main ship plus five escorts all lost health on one contact (6 targets, 6 visible tentacles). Duplicate Fire applied no additional damage. Moving one ship outside its warned point left 5 hits; killing one before contact left 5 hits with no redirect. Defeating the attacking arm during warning caused 0 hits and hid all views. Six views were reused. Test health/position changes were confined to Play Mode, which was stopped afterward.
- Review helpers: ReviewKrakenFleetAmbush.cs and VerifyKrakenAmbush.cs. Temporary evidence: Temp/KrakenFleetAmbushContact.png and Temp/KrakenFleetAmbushVerification.json. Existing MerchantLedger icon error remains separate from this change.

### Visual cohesion and motion polish (2026-11-05)

- Replaced the thick, ship-obscuring ambush drawings with `KrakenAmbushRefined.png`: 32 slender, tapered drawings with restrained matte shading, thinner contours and simple suction cups. The installer now uses this sheet and registers the new contact at (-0.95, 0.72). Attack views draw behind the hull so ships, sails and health information remain readable.
- Emergence now has a short open-pose anticipation followed by a faster curl into contact. Release uses the remaining drawings and sinks through the existing waterline instead of dissolving in open air. Water contact is positioned at the actual tentacle root. Partial foam arcs and traveling underwater shadows replace the complete target rings; shadows move from the boss toward each locked ship during underwater travel.
- `KrakenEncounter` caches the attack parts and prevents their fleet-wide sequences from overlapping. Its smoothed AttackTension drives the head's lean, small immersion and focused eye pose. Damage, roster selection and one-hit-per-ship rules are unchanged.
- `ShipHullFeedback.PlayHeavyPress` adds a brief local visual press and recovery after contact, sharing the ship's existing hull feedback component. It skips a hull that is the logical health root, restores its local pose afterward and clears the offset on disable. `HullPressDepth` and `HullPressRoll` are exposed in the attack profile.
- `PolishKrakenBoss.cs` applies muted skin tints, slower varied idle cycles, modestly smaller head/guard rigs, deeper immersion and a softer underwater torso. The existing head spawn point at x=2.25 is inset to 2.08; custom values are preserved. The helper touches only the four Kraken part prefabs and the explicit Kraken head spawn reference.
- Current setup order after a full rebuild: base boss/layout -> frame animations/body -> InstallKrakenAmbush -> PolishKrakenBoss. Review and damage checks remain Play Mode only. Temporary final evidence is stored under Temp/KrakenPolish*.json and Temp/KrakenPolishReview/.

