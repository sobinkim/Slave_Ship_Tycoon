# 함장 열매 스킬 제작 가이드

신규 스킬 제작과 기존 스킬·장착 아우라·시전 연출 수정 시 먼저 읽는다. 사용자가 별도로 반복 설명하지 않아도 이 문서의 제작 기준을 적용한다. 새로운 요청이 기준을 바꾸면 요청을 우선하고 관련 내용도 갱신한다.

기존 대화의 구현 내역과 현재 소스를 대조해 작성했다. 아래 수치는 작성 시점의 코드·SampleScene 설정이며, 작업할 때 실제 대상 씬과 에셋을 다시 확인한다.

## 스킬의 기본 개념

- 함선마다 탑승한 함장에게 열매 하나를 장착한다. 그 함선이 침몰하면 연결된 스킬을 사용할 수 없다.
- 편성 화면에서 함선 배치와 함장 열매를 설정한다. 편성 변경은 다음 전투에 반영되는 기존 흐름을 따른다.
- 전투의 스킬 바는 장착한 함장 열매와 생존 상태에 맞게 갱신한다.
- 장착 아우라는 어느 함선에 어떤 능력자가 타고 있는지 상시 보여 준다.
- 다른 스킬의 공격·버프가 진행되는 동안에도 새 스킬이 발동할 수 있다. 낙뢰와 불화살의 동시 연출이 가능한 구조를 유지한다.

## 공통 시전 흐름

1. CommanderSkillManager.TryUseSkill에서 생존 함장, 쿨타임, 활성 상태와 대상 조건을 검사한다.
2. 사용이 승인된 프레임에 CommanderSkillManager가 공통 카메라 쉐이크를 한 번 요청한다. 검은 배경을 사용하는 스킬은 CommanderSkillFocusPresentation.BeginCast로 집중 연출도 시작한다.
3. 첫 검은 프레임이 실제 렌더링된 뒤 시전 함선을 강조한다. 시전 함선 전체의 흰 플래시와 순간 확대, 주변 함선의 어두워지는 연출은 공통 경로를 사용한다.
4. Manager의 시전 대기 및 함선 강조가 끝나면 Effect.Activate를 호출한다. 새 스킬에서 별도 대기를 중복으로 더하지 않는다.
5. 스킬 발동이 성공하면 스킬 효과를 시작한다. 이후 스킬별 연출은 실제 명중·충전 타이밍에 맞춰 진행한다.
6. 집중 연출에 등록된 시각 효과가 끝나면 배경을 잠시 유지하고 페이드로 복귀한다. 다른 스킬이 진행 중이면 그 스킬의 집중 연출을 유지한다.

배경은 인게임 영역에 적용한다. HUD와 스킬 버튼의 표시를 유지하고 플레이어가 발사한 탄도 검은 배경 위에서 보이게 한다. 카메라 마스크, 렌더링 중 임시 레이어와 전역 셰이더 값은 원복 경로를 확인한다.

스킬 데이터의 `Visible Environment`로 집중 연출 중에도 보일 배경 요소를 선택한다. `Sea`는 씬의 `CommanderSkillFocusPresentation.Sea Renderers`에 연결한 바다 타일을 시전과 복귀 페이드에서 보이게 한다. 빙결처럼 발동 후에도 그 배경이 필요한 스킬은 `BeginTimed`에 연출 오브젝트를 전달한다. 이 오브젝트를 비활성화하거나 제거하면 다른 스킬과 시전이 겹쳐도 배경 표시 요청이 해제된다.

### 현재 코드·씬에서 확인한 설정

| 항목 | 현재 값·위치 |
| --- | --- |
| 공통 시전 대기 | CommanderSkillManager.castDelaySeconds, SampleScene 0.2초 |
| 함선 강조 시간 | CommanderSkillManager.castFlashSeconds, SampleScene 0.32초 |
| 공통 시전 시작 쉐이크 | CommanderSkillManager.activationShakeDistance / activationShakeSeconds, 0.35 월드 유닛 / 0.12초 |
| 자동 사용 간격 | autoCastIntervalSeconds, SampleScene 0.5초 |
| 주변 함선 강조 대비 | otherShipGrayStrength, SampleScene 1 |
| 배경 종료 홀드 | CommanderSkillFocusPresentation.endHoldSeconds, SampleScene 0.2초 |
| 배경 복귀 페이드 | fadeOutSeconds, SampleScene 0.25초 |

CaptainCastSilhouette는 플래시·주변 함선 대비·확대 곡선을 관리하며 시간은 Manager에서 전달받는다. 이전 대화의 0.15초·0.35초 등의 수치를 신규 스킬마다 하드코딩하지 않는다. 현재 곡선과 실제 화면을 기준으로 통합한다.

자동 사용은 시전 준비 중인 스킬이 있으면 기다리며, 실제 효과 전체가 종료될 때까지 기다리지는 않는다. 시전 준비와 효과 활성 상태의 차이를 보존한다.

## 아트와 움직임

- 함선 및 기존 스킬과 어울리는 픽셀풍을 기본으로 한다. 단순히 매끈한 이미지를 저해상도로 줄여 모자이크처럼 보이게 만들지 않는다.
- 픽셀 덩어리의 실루엣, 밝은 중심, 주변 색 단계와 프레임별 형태 변화를 직접 구성한다. 스프라이트 시트는 Point 필터와 프레임 경계의 여백·피벗을 확인한다.
- 이펙트는 역동적으로 움직여야 한다. 출현, 진행, 타격, 잔류, 소멸의 리듬을 스킬 성격에 맞게 만든다.
- 파티클도 본체와 어울리는 모양·크기·색을 사용한다. 밀도를 늘릴 때는 단순한 점의 양뿐 아니라 큰 움직임과 작은 잔상의 조합을 확인한다.
- 타격 시 충돌점의 반응이 읽히게 하고, 효과 종료는 자연스럽게 풀리게 한다.
- 쉐이크는 충전·폭발·명중 등 스킬 내부 연출의 타이밍에 맞춰 CameraShakeRequestedEvent로 요청한다. 강도와 지속 시간은 해당 스킬 데이터에서 조절한다.
- 신규 시각 자료나 함선 이펙트 기준은 [Attack_VFX_Guide.md](Attack_VFX_Guide.md)도 참고한다. 해양 크리쳐의 표현을 바꾸면 [Sea_Creature_Creation.md](Sea_Creature_Creation.md)를 함께 확인한다.

## 장착 아우라

신규 열매에는 해당 능력을 알아볼 수 있는 상시 아우라를 연결한다. 본체 스킬 구현만으로 작업을 끝내지 않는다.

- 아우라는 선체와 HP바 위에 보이는 기존 정렬 기준을 따른다. 현재 CaptainFruitAura는 Projectile 레이어, sortingOrder -100을 사용한다. SortingGroup이 있는 함선에서도 확인한다.
- 해당 함선 주변에 붙어 있어야 하며 앞뒤 함선의 효과로 오해되지 않게 위치를 잡는다.
- 모든 함종에서 적절한 크기를 확보한다. 부모의 비균일 스케일이나 애니메이션 때문에 작아지거나 찌그러지지 않게 한다.
- 본선, 일반 포격선, 방어선, 낮고 긴 함선에서 확인한다. 효과 성격에 따라 독립 렌더러와 월드 스케일을 활용하는 기존 구현을 따른다.
- 현재 CaptainFruitAura.UsesDetachedRenderer는 불화살·철갑만 지정되어 있다. 신규 아우라에 같은 처리가 필요하면 생성뿐 아니라 집중 연출 등록과 해제까지 연결한다.
- 생존 여부와 SpawnGeneration을 확인해 풀에서 재사용된 다른 함선에 효과가 남지 않게 한다.
- 별도 시전 전용 아우라 모션은 추가했다가 사용자 요청으로 제거했다. 기본 시전 피드백은 공통 함선 플래시·확대 경로를 사용한다.

### 기존 아우라의 방향

| 열매 | 상시 표현 |
| --- | --- |
| 낙뢰 | 함선 주변에 서로 다른 위치·길이의 번개가 여러 갈래로 친다. |
| 속사 | 선체 아래에서 위로 푸른 줄기가 촘촘하게 올라간다. |
| 철갑 | 수면에서 조금 뜬 선체 아래에 큰 방패 세 개가 움직이고 파티클이 흐른다. |
| 불화살 | 가까운 삼각 배치의 불로 된 화살 세 개가 각자 다른 경로로 떠다닌다. 뒤에서 작은 불덩이가 떨어져 사그라든다. |

신규 아우라도 능력의 구체적인 상징을 담는다. 비슷한 불 계열이 늘어나도 구분되도록 불화살은 화살 형태를 유지했다.

## 열매·편성 UI 연결

- 스킬 아이콘과 열매 아이콘을 준비하고 CommanderSkillData의 Icon·FruitIcon에 연결한다.
- 함선 배치·함장 열매 탭의 기본 레이아웃을 유지한다. 열매 카드는 정사각형 형태를 기준으로 한다.
- 장착한 열매는 배경 상태로 바로 구분한다. 장착 위치를 어느 열인지까지 텍스트로 반복 표기할 필요는 없다.
- 함선 카드의 열매 소켓과 배경 애니메이션도 연결한다. 배경은 카드 영역을 풍성하게 채우되 함선과 열매를 알아볼 수 있게 한다.
- CaptainFruitBackdrop의 픽셀 배경은 새 열매마다 분기를 추가해야 한다.
- 기존의 열매 이름 표시 함수는 기본 DisplayName으로 폴백한다. 새 열매 이름과 장착·해제 상태가 실제 화면에서 올바르게 표시되는지 확인한다.

## 잡화점 열매 카드 연결

- 신규 열매는 CommanderSkillDatabase에 등록하고 FruitIcon, FruitName, 액티브 설명과 재사용 시간을 채운다. 패시브 이름과 설명은 CaptainFruitPassive.Get에 등록한다. 수치가 바뀌면 카드도 함께 갱신되도록 카드가 스킬 데이터를 직접 참조하게 한다.
- 편성용 정사각형 카드와 잡화점의 세로 선택 카드는 각각의 배치를 따른다. 잡화점 UI, 능력별 프레임, 등장·넘김·획득 연출 기준은 [열매 카드 제작 문서](Fruit_Card_Creation.md)를 따른다.
- 신규 열매마다 FruitOfferEdge에 전투에서 알아볼 수 있는 상징과 색을 추가한다. 카드 뒤쪽에서도 위·오른쪽 테두리만 보고 어떤 능력인지 짐작할 수 있어야 한다.
- 열쇠 보상과 후보 저장, 열매 지급은 CommanderSkillManager가 처리한다. 새 열매를 지급할 때는 공통 획득 경로를 사용해 열매 탭 갱신과 아이콘 강조가 함께 동작하게 한다.

## 구현 파일과 연결 지점

아래 경로는 프로젝트 루트 기준이다.

| 작업 | 파일·에셋 |
| --- | --- |
| 타입과 공통 데이터 | Assets/SB/Scripts/Commander/CommanderSkillData.cs |
| 스킬별 수치와 생성 | 같은 폴더의 XxxSkillData.cs, CreateEffect |
| 스킬 동작과 수명 | ICommanderSkillEffect, XxxSkillEffect.cs |
| 발동·취소·자동 사용·함장 연결 | CommanderSkillManager.cs, CommanderSkillRuntimeState.cs |
| 검은 배경·홀드·복귀 | CommanderSkillFocusPresentation.cs |
| 함선 플래시·순간 확대 | CaptainCastSilhouette.cs, Assets/SB/Art/Shaders/ShipClothWaterline.shader |
| 장착 아우라 배치·수명 | CaptainFruitAura.cs |
| 장착 아우라 프레임 | CaptainFruitAuraArt.cs |
| 편성 카드 배경 | Assets/SB/UI/Fleet/CaptainFruitBackdrop.cs |
| 열매 탭·소켓·이름 표시 | Assets/SB/UI/Fleet/FleetToolkitScreen.CaptainFruits.cs |
| 잡화점 후보·열쇠·획득 | Assets/SB/Scripts/Commander/CommanderSkillManager.FruitDrops.cs |
| 잡화점 카드·능력별 테두리 | Assets/SB/UI/Recruitment/RecruitmentToolkitScreen.FruitShop.cs, FruitOfferEdge.cs |
| 스킬 바 | Assets/SB/Scripts/UI/Commander/ 아래 컨트롤러·뷰 |
| 스킬 등록·초기 장착 | Assets/SB/Data/Commander/CommanderSkillDatabase.asset, CommanderSkillLoadout.asset |
| 스킬별 데이터 에셋 | Assets/SB/Data/Commander/ 아래 각 열매 asset |

CommanderSkillType은 직렬화된 숫자를 유지하고 신규 값을 추가한다. 폐기된 스킬의 숫자를 임의로 재사용하지 않는다. 초기 장착 배열은 기존 유저 편성·열매 연결에 영향을 주므로 신규 스킬을 등록한다는 이유만으로 덮어쓰지 않는다.

CaptainFruitAuraArt.GetFrames에는 지원 타입을 검사하는 조건과 프레임 생성 switch가 모두 있다. 둘 다 갱신해야 한다. 아우라 생성 분기만 추가하고 지원 타입 검사에서 누락하면 화면에 나오지 않는다.

## 효과 수명과 상태 복구

- CanActivate는 실제 전투의 유효 대상·필수 시각 에셋을 확인한다. 스폰·입장 중인 적을 제외할지는 그 스킬의 대상 정책에 맞춰 결정한다. 낙뢰처럼 등장 도중에도 맞아야 하는 경우를 누락하지 않는다.
- Activate는 실제 시각 효과와 동작에 필요한 시간을 반환한다. 버프의 수명과 시각 효과의 종료가 다르면 기존 Expire·잔상 처리 패턴을 참고한다.
- Tick은 자기 스킬의 상태를 진행한다. Deactivate는 취소·전투 종료·비활성화에서 반복 호출되어도 안전하게 복구해야 한다.
- 해양 크리쳐를 정리하고 항해를 이어갈 때는 기존 스킬의 남은 시간과 연출을 유지한다. 아직 준비 중인 스킬은 같은 함장이 유지되고 대상 조건을 충족하면 실행한다.
- 적용한 능력치 변경, 셰이더 값, 애니메이터 속도, 이동·공격 제한과 이벤트 구독은 해당 스킬이 소유한 변경만 원복한다. 다른 스킬의 효과를 지우지 않는다.
- 타깃이 사망·회수·재스폰되어도 이전 버프·디버프가 새 개체로 넘어가지 않게 한다.
- 하나의 스킬이 끝났다고 공통 배경이나 다른 스킬의 렌더러를 일괄 끄지 않는다. focusPresentation.Begin 또는 BeginTimed와 IncludeCombatantEffect를 사용한다.
- MaterialPropertyBlock, Material, Texture2D 같은 Unity 객체는 MonoBehaviour 필드 초기화에서 간접 생성하지 않는다. 실제 초기화·재생 시점에 만들고 필요 시 해제한다. 과거 CaptainCastSilhouette 생성자에서 MaterialPropertyBlock을 만들었다가 플레이 진입 오류가 발생했다.
- 스킬 연출을 위해 전역 Time.timeScale을 변경하지 않는다. 화면 일시정지가 필요하면 기존 BattleTimePause 경로를 확인한다.

## 완료 확인

사용자가 별도 테스트를 언급하지 않아도 요청한 신규 스킬을 정상 사용 경로로 검증한다.

- 열매 목록 표시 → 함장 장착 → 다음 전투 반영 → 버튼 사용·쿨타임 표시를 확인한다.
- 자동 사용과 수동 사용, 다른 스킬 진행 중 발동을 확인한다.
- 검은 프레임 진입 → 시전자 강조 → 발동 순서와 배경 홀드·페이드를 확인한다.
- 장착 아우라가 작은 함선에서 줄어들거나 겹친 선체·HP바 뒤에 가려지지 않는지 확인한다.
- 대상이 함선·해양 크리쳐를 모두 포함하는 스킬이면 두 전투에서 확인한다. 별도 표현을 사용하는 보스는 적용 가능 범위를 확인한다.
- 타깃 및 시전자 사망, 전투 종료, 풀 재사용 시 잔류·수치 중첩·셰이더 오염이 없는지 확인한다.
- 스크립트 재컴파일만으로 완료 판단하지 않고 Play Mode 재진입 오류와 실제 연출을 확인한다.
- 결과 보고에는 변경 파일·주요 조절 항목과 실제 검증 범위를 적는다. 개별 이펙트 미리보기만 확인했다면 실제 교전까지 확인했다고 쓰지 않는다.
