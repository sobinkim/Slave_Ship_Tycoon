# 함대·모집·합성 UI Toolkit

이 세 화면의 UI를 수정할 때만 읽습니다. 2026-10-10에 `SampleScene`의 실제 버튼 연결을 UI Toolkit으로 전환했습니다. HUD·강화·적재·지휘·정산 작업에는 [인게임·적재 연결](UI_InGame_Cargo.md)을 추가로 읽습니다.

## 사용자 확정 요구사항

- 함대 배치에서 아군과 적군은 중앙 화살표를 제외한 공간을 **50:50**으로 사용합니다. 두 영역의 높이도 같습니다. 아군 `PlayerFleetLoadout`의 3열×3행 전체 9칸에 함선을 배치할 수 있습니다.
- **시안 구현 기준 (2026-10-26 적용):** 상단의 `선택 / 보호 대상` 범례는 표시하지 않습니다. 다른 함선에 영향을 주는 능력을 가진 함선을 클릭하면, 실제 능력 데이터에 따라 영향을 받는 함선의 배치 그리드를 직접 강조합니다. 선택 함선이 바뀌면 해당 함선 기준으로 표시를 갱신하고 선택 해제 시 지웁니다. 보호·요격·회복의 지원 가능 칸 표시를 현재 게임에 구현했습니다.
- 개별 `편성 해제`와 `선택 취소` 버튼을 제거했습니다. `전체 편성 해제`는 전 슬롯을 `TryRemoveEscort`로 해제하고 선택 상태를 초기화합니다. 같은 카드나 슬롯을 다시 눌러 선택을 취소할 수 있습니다. 편성된 호위선이 없으면 전체 해제 버튼은 비활성화합니다.
- 모집 화면은 상단 전투/HUD를 남기고 하단에 모집 카드·아이콘·1회/15회 모집 버튼·가격을 배치합니다. 결과창의 다시 모집 횟수는 직전 모집 횟수와 같습니다. 왼쪽 입항 안내는 제거된 상태입니다.
- 뽑기 결과 연출은 기존 전체 화면 모달을 유지합니다. 하단 영역 제한은 모집 구매 화면에만 적용합니다. 사용자가 승인한 모집 구매 화면의 배치는 유지합니다.
- 모집 가격/재화/결과는 기존 `EscortGachaManager`에서 가져옵니다. 현재 1회 5다이아, 15회 75다이아입니다. 이미지에 있는 다른 게임의 숫자를 게임 규칙으로 사용하지 않습니다.
- 뽑기 카드는 빠르게 공개하고, 추가 확률로 실제 보상이 최대 두 단계 승급합니다. 승급 판정·연출을 수정할 때만 [RecruitmentPromotion.md](../RecruitmentPromotion.md)를 읽습니다. 초기값은 1차 8%, 1차 성공 후 2차 1%입니다.

참고: [기존 함대 화면](References/FleetLayout.png), [모집 화면 구도](References/RecruitmentLayout.png).

## 현행 연결

| 대상 | 씬/자산 | 담당 |
| --- | --- | --- |
| 함대 | `FleetToolkitUI/FleetScreen` | `FleetToolkitScreen` · 편성/선택/공격 우선순위/일시정지 |
| 모집 | `FleetToolkitUI/RecruitmentScreen` | `RecruitmentToolkitScreen` · 1회/15회 모집/결과 횟수별 다시 모집/건너뛰기 |
| 합성 | `FleetToolkitUI/FleetScreen/MergeScreen` | `FleetMergeToolkitScreen` · 직접 재료 선택/해제/일괄 합성/결과 |
| 공용 설정 | `Assets/SB/UI/Shared/Settings/HarborPanelSettings.asset` | 1080×1920 기준, 너비 기준 스케일, 패널 정렬 150 |
| 한글 | `HarborTextSettings.asset` → `HarborKorean.asset` | 기존 `MalgunGothic.ttf`에서 생성한 TextCore 동적 폰트 |
| 공용 스타일 | `Assets/SB/UI/Shared/Styles/HarborTheme.uss` | 역할별 색상, 등급색, 카드/버튼/텍스트 |
| 기본 컨트롤 | `HarborRuntimeTheme.tss` | 루트 전체 화면, ScrollView/Scroller 기본 스타일 |
| 반복 카드 | `Assets/SB/UI/Shared/ShipCard.uxml` | 보유/합성 재료/획득 결과의 아이콘·이름·등급·수량 |

각 화면의 구조·간격은 `Assets/SB/UI/Fleet/`와 `Recruitment/`의 UXML/USS에서 수정합니다. UXML은 UI Builder로 편집할 수 있습니다. `harbor-document` 클래스는 중첩 UIDocument도 부모 화면 전체를 덮도록 지정하므로 제거하지 않습니다.

하단 Toolkit 메뉴는 `PannelManager` 또는 `RecruitmentToolkitScreen.Open`을 호출합니다. 비활성 상태로 보관한 기존 `FleetPanelButton`의 `PanelView.Panel`은 새 `FleetScreen`을 가리킵니다. `PannelManager.PanelChanged`는 다른 메뉴로 이동할 때 모집을 닫는 연결이며, `CurrentPanel`은 현재 메뉴를 제공합니다.

기존 `Canvas/FleetPanel`, `SummonUI`는 비활성 상태로 보관했습니다. 해당 기존 화면 또는 관련 Setup 도구를 다시 활성화/실행하면 두 UI가 함께 뜨거나 연결이 이전 화면으로 돌아갈 수 있으므로 현행 화면은 위 경로에서 편집합니다. 기존 UI 프리팹은 이번에 변경하지 않았습니다.

## Inspector/USS에서 조절할 값

- `FleetToolkitScreen`: Document, Fleet Manager, Panel Manager, Recruitment Screen, Merge Screen, Card Template, Main Ship Icon 참조. `Enemy Preview Rows`는 공격 대상 미리보기의 열당 마커 수이며 실제 적 배치를 바꾸지 않습니다.
- 함대 USS `.formation-side`: 동일한 `flex-grow: 1`, `flex-basis: 0`, `min-width: 0`을 유지합니다. `.formation-comparison`의 높이로 양쪽 영역을 함께 조절합니다.
- `RecruitmentToolkitScreen`: Recruitment Icon, Multi Summon Count(기본 15회), Reveal Seconds, Card Delay Seconds, Promotion Reveal 및 Failed Promotion Reveal의 시간·떨림·실패 표시 비율. 공개 0.12초/간격 0.025초입니다. 단가는 `EscortGachaManager.Summon Cost`, 실제 보너스 확률은 First/Second Promotion Chance에서 조절합니다. 카드 확대는 사용하지 않습니다.
- 모집 USS `.recruitment-panel`: 공용 `--hud-lower-panel-top`(51%)과 `--hud-command-height`(148px)를 `top`/`margin-top`으로 사용해 현재 스킬 바 바로 아래부터 하단 메뉴 위132px까지 덮습니다. 두 토큰은 `HarborTheme.uss`에 있으며 인게임 하단 패널/스킬 바도 같은 값을 사용합니다. 과거 고정값60.6%와 현재 스킬 바 높이 차이로 생기던 상단 약36px 틈을 제거했습니다. 결과창은 공용 `.modal`의 전체 화면 범위를 사용합니다.
- `FleetMergeToolkitScreen`: Fleet Screen 참조, Reveal Seconds, Entry Scale. 합성 재료 수와 지급 규칙은 기존 `PlayerFleetManager`에서 관리합니다.
- 색상은 `HarborTheme.uss`의 `--color-surface-*`, `--color-action-*`, `--color-text-*`, `--color-grade-*` 토큰을 수정합니다. 현재 씬의 배경/슬롯/버튼 팔레트를 기준으로 옮겼습니다.

## 모집 하단 영역·텍스트 정리 (2026-10-11)

- 모집 구매 화면은 인게임 하단 영역 안에 표시합니다. 상단 전투와 하단 메뉴를 유지하며, 내용이 높이를 넘으면 내부 목록에서 세로 스크롤합니다. 결과창에도 같은 범위를 적용했던 변경은 아래 사용자 피드백에 따라 복원했습니다.
- 모집 종류와 보유 재화를 한 줄로 배치했습니다. 안내문·상태 문구는 각 열의 너비에 맞춰 줄바꿈하고, 1회/11회 버튼은 104px 높이와 중앙 정렬로 모집명과 가격을 담습니다. 입항 안내/모집 카드의 아이콘은 120px입니다.
- 결과 카드는 처음 하단 영역에 맞춰 묶음 224px, 단일 320px로 줄였으나, 사용자 피드백에 따라 기존 묶음 280px, 단일 500px로 복원했습니다.
- 변경 파일은 `RecruitmentScreen.uxml`과 `RecruitmentScreen.uss`이며, Inspector 참조·가격·지급 로직은 변경하지 않았습니다. 치수와 줄바꿈은 USS에서 조절합니다.
- 1080×1920 Game 뷰에서 패널 범위 y=979~1788이 기존 하단 패널 경계와 일치하고, 모집 문구/가격이 부모 영역 안에 들어가는 것을 측정했습니다. 1척/11척 결과는 재화를 차감하거나 함선을 지급하지 않는 UI 미리보기로 확인했습니다. UXML/USS 임포트 경고와 스크립트 컴파일 오류는 없었습니다. 기존 `MerchantLedger needs an icon.` 오류는 남아 있습니다. 다른 화면 비율과 실기기 터치는 별도 확인 항목입니다.
- 화면: `Artifacts/UI/Recruitment-Compact.png`, `Recruitment-ResultCompact.png`, `Recruitment-SingleCompact.png`. 수정 전 백업: `AgentScripts/Backups/RecruitmentCompact-20261011/`.

## 뽑기 연출 기존 유지 확정 (2026-10-11)

- 결과창의 하단 영역 전용 클래스·스타일을 제거해 기존 전체 화면 `.modal` 배경, 제목·버튼 스타일과 결과 카드 크기를 복원했습니다. 카드가 순서대로 나타나는 확대·페이드, 타이밍, 건너뛰기, 확인·다시 모집·함대 편성 동작은 기존 코드를 유지합니다.
- 두 번째 참고 이미지의 모집 구매 화면은 승인된 배치입니다. 하단 패널 범위, 안내문·아이콘·모집 버튼·보유 재화 배치를 유지합니다.
- 변경 파일: `RecruitmentScreen.uxml`, `RecruitmentScreen.uss`. Inspector 값·가격·차감·지급 코드는 변경하지 않았습니다. 변경 직전 백업: `AgentScripts/Backups/RecruitmentResultRestore-20261011/`.
- Editor 재임포트 후 결과창 클래스가 `modal hidden`으로 복원된 것을 확인했습니다. 최초 임포트의 파일 수정 시각 불일치 경고 1건은 AssetDatabase 재스캔·재임포트 후 재발하지 않았습니다. 실제 모집·지급이나 자동 테스트는 실행하지 않았습니다.

## 빠른 공개·실제 보너스 승급 (2026-10-11)

이후 요청으로 공개 속도를 높이고 실제 보너스 승급과 두 단계 연출을 추가했습니다. 모집 구매 화면 배치와 결과창의 전체 화면 범위는 유지합니다. 실제 지급은 Manager가 최종 함선 한 척으로 처리하며, UI는 기본 → 1차 → 최종 판정 기록을 재생합니다. 변경 파일·확률·시간 조절은 [RecruitmentPromotion.md](../RecruitmentPromotion.md)에 정리했습니다.

추가 요청으로 전조를 1차 1.2초/2차 1.65초로 늘리고 확대를 떨림으로 교체했습니다. 실제 승급 실패 카드 중 일부도 전조를 보여주며, 예고 60% 지점에서 떨림이 끊기고 빛이 사라지면 실패입니다. 2차 실패 시 1차 승급 보상은 유지합니다. 실패 표시 비율은 실제 승급 확률과 별개입니다.

카드는 하나씩 공개하며, 방금 나온 카드가 전조 대상이면 다음 카드 공개를 멈추고 그 카드의 성공·실패 및 2차 연출까지 끝냅니다. 이후 다음 카드부터 빠르게 공개합니다. 아직 공개하지 않은 카드는 전조 중에도 숨기고, 성공·실패 안내 텍스트는 표시하지 않습니다.

## 생명주기

함대 GameObject 활성화 시 이전 `Time.timeScale`을 저장하고 0으로 설정하며 비활성화 시 복원합니다. 합성은 함대의 자식으로 열고 함대 시각 요소만 숨겨 전투 정지를 유지합니다. 합성 종료는 함대 화면을 다시 표시합니다. 모집은 전투를 정지하지 않으며 다른 메인 메뉴 선택 시 닫힙니다. 이벤트 구독과 결과 코루틴은 각 화면의 OnEnable/OnDisable에서 연결·해제합니다.

편성은 `TryPlaceEscort`/`TryRemoveEscort`, 모집은 `TrySummon`, 합성은 `TryMergeSelected`/`MergeAllUnequipped`를 그대로 사용합니다. UI 내부에서 재화나 소유량을 직접 수정하지 않습니다.

## 확인한 범위와 남은 확인

- Unity C# 컴파일 성공, UXML/USS 임포트 경고 없음.
- 1080×1920 Game 뷰에서 한글·아이콘·카드·전체 화면 및 모집 상단 전투 영역 표시 확인. 아군/적군 영역은 동일 Flex 규칙이며 최초 측정에서 각각 493×650이었습니다.
- 함대→합성→함대 닫기 전환에서 시간 배율 0→0→1 복원, 모집→강화 메뉴 전환 시 모집 닫기 확인. 실제 지급을 발생시키는 모집/합성 버튼은 이번 작업에서 실행하지 않았습니다.
- 기존 `MerchantLedger needs an icon.` 오류는 계속 발생하며 이번 UI 변경 오류와 구분합니다.
- 1회/11회 모집의 차감·지급 및 결과 연출, 직접/일괄 합성의 소모·지급, 터치·키보드 입력, 다른 화면 비율과 Safe Area는 후속 동작 확인 대상입니다. 자동 테스트는 추가하거나 실행하지 않았습니다.

완성 화면 캡처는 프로젝트 루트 `Artifacts/UI/`에 있습니다. 변경 전 씬 파일 백업은 `AgentScripts/Backups/SampleScene.before-fleet-toolkit.unity.backup`입니다. `AgentScripts/InstallFleetToolkit.cs`는 이번 전환에 사용한 일회성 Editor 작업 기록이며 이미 전환된 씬에 재실행하지 않습니다.

## 함대 카드와 모집 화면 정리 (2026-10-22)

- 공용 `ShipCard`의 전체 카드 바탕/테두리와 등급별 면색·막대는 제거한 상태를 유지합니다. 함대 보유 목록 아이콘에는 별도 정사각 프레임(128 UI px, 2px 등급색 테두리와 어두운 바탕)을 적용하며, 함선 이름 색·대기/보유 수량·선택 체크를 유지합니다. 편성 슬롯은 배치된 함선의 등급색을 테두리에 반영하고, 빈 슬롯과 본선 슬롯은 기본 테두리로 둡니다. 선택된 편성 슬롯도 배치 함선의 등급색이 유지됩니다.
- 편성 슬롯 안의 배치된 호위선 이름과 칸 번호는 숨깁니다. 빈 슬롯의 `비어 있음`, 본선의 `메인 함선`·`고정` 표시는 유지합니다.
- 구매 화면에는 1회와 15회 모집 버튼을 모두 둡니다. 결과 화면의 확인과 함대 편성 사이에는 직전 모집 수량에 맞춘 `1회 다시 모집` 또는 `15회 다시 모집` 버튼과 가격을 표시합니다. 재화 가격/차감/승급 로직은 기존 `EscortGachaManager`를 사용합니다. 결과 카드는 공용 4열 그리드의 첫 칸(좌상단)에 일반 카드 크기로 놓습니다.
- 구매 화면 아래 기본 안내문은 제거하고 `함대 편성으로 이동` 버튼을 다시 액션으로 표시합니다. 패널 높이에 맞게 콘텐츠 간격과 버튼 높이를 조절해 스킬 영역과 하단 메뉴를 가리지 않습니다. 오류·상태 메시지는 필요할 때만 해당 영역에 표시합니다.
- 모집 화면은 화면 제목과 중복되는 상단 종류 행을 없애고, 구매 콘텐츠의 함선 아이콘 왼쪽·`호위선 모집`과 안내 문구 오른쪽의 한 줄 영웅 영역으로 묶습니다. 구매 버튼과 상태, 함대 편성 이동 액션은 그 아래 같은 폭으로 정렬합니다.
- 강화 화면은 3개 행을 한 화면에 온전히 보여주도록 행 높이를 152 UI px로 맞췄습니다. 지휘력 제목과 게이지 수치 주변에 안쪽 여백을 주고 게이지와 수치가 붙어 보이지 않게 했습니다.
- 변경: `Assets/SB/UI/Shared/ShipCard.uxml`, `Assets/SB/UI/Shared/Styles/HarborTheme.uss`, `Assets/SB/UI/Recruitment/RecruitmentScreen.uxml`, `RecruitmentScreen.uss`, `RecruitmentToolkitScreen.cs`, `Assets/SB/UI/InGame/InGameScreen.uss`, `Assets/SB/UI/Fleet/FleetScreen.uss`, `FleetToolkitScreen.cs`.
- 검증: Unity 컴파일 실패 없음, 540×960 Game 뷰에서 편성 슬롯의 이름·번호 제거를 확인했습니다. USS에는 아이콘 프레임 및 배치 함선 등급별 테두리 규칙을 연결했습니다. Play Mode에서 에셋을 새로고친 뒤 런타임 보유 함선이 0종으로 보여, 보유 카드 프레임을 채워진 상태로 재검증하지 못했습니다. 임의로 함선을 지급하거나 모집·재화를 차감하지 않았습니다. 기존 `MerchantLedger needs an icon.` 오류는 별개입니다.

## 미배치 함선 정사각 타일 확정 (2026-10-22)

- 사용자가 시안의 두 번째 `정사각 타일형`을 승인했습니다. 상단 아군/적군 배치와 기존 3×3 아군 슬롯 디자인은 유지합니다.
- 함대 목록만 160 UI px 정사각 등급 프레임과 5열 카드로 조정했습니다. 카드 높이는 224px, 너비 19.2%, 바깥 여백 0.4%이며 수량은 아이콘 오른쪽 아래에 표시합니다. `대기`/`보유` 문구와 전체 종류·슬롯 개수는 표시하지 않습니다. 공용 카드와 다른 화면의 디자인은 변경하지 않았습니다.
- `UnequippedCount`가 0인 함선은 목록에서 숨깁니다. 배치된 호위선을 더블 클릭하면 `TryRemoveEscort`로 해제하고 목록에 복귀합니다. 본선은 기존 고정 규칙을 유지합니다.
- 변경 파일: `FleetScreen.uxml`, `FleetScreen.uss`, `FleetToolkitScreen.cs`. 새 Inspector 연결은 없습니다. `FleetScreen.uss`의 `.fleet-inventory-card`와 자식 `.ship-icon`에서 카드 간격·크기를 조절합니다.
- Unity 컴파일 성공 및 540×960 Game 뷰를 확인했습니다. 미배치 0인 카드 숨김 → 더블 클릭 해제 후 표시 → 원래 슬롯 복원 후 다시 숨김을 확인하고 보유량·편성을 작업 전 상태로 복원했습니다. 임포트 중 이전 코드와 새 UXML이 겹쳐 발생한 NullReferenceException은 재컴파일 후 재발하지 않았습니다. 새 USS 파싱 오류는 없었습니다.
- Play Mode 재컴파일로 비직렬화 런타임 재화가 초기화됐습니다. 작업 전 임시 백업이 있는 함선 보유량과 편성은 복원했으며, 재화는 추정값으로 지급하지 않았습니다. 화면은 `Assets/QA/FleetSquare/After.png`, 소스 변경 전 사본은 `QA/FleetSquare/Before/`에 있습니다.

## 함대 여백·선택·공격 대상 표시 보완 (2026-10-22)

- `FleetScreen.uxml`과 `FleetScreen.uss`만 수정했습니다. 화면 외곽은 40 UI px, 하단 두 버튼 간격은 16 UI px로 정렬했습니다. 전체 편성 해제는 아군 배치 제목 옆의 216×56 UI px 보조 버튼으로 옮겼으며, 적군 제목은 `적 함대`로 줄였습니다.
- 선택된 보유 타일과 편성 슬롯은 기존 회색 계열의 밝은 배경으로 구분하며, 보유 타일의 체크는 숨깁니다. 설명은 별도 바탕·테두리·안쪽 여백을 가진 영역으로 묶었습니다.
- 기존 `RefreshAttackPreview`의 `is-target` 클래스가 보이도록 대상 열의 배경·테두리·마커 강조를 복원했습니다. 공격 대상 계산과 실제 전투 로직은 변경하지 않았습니다.
- 540×960 Game 뷰에서 선택 타일과 후열 우선 공격 강조·설명 영역·버튼 배치를 확인했습니다. 새 UXML/USS 경고 및 컴파일 오류는 없고, 기존 `MerchantLedger needs an icon.` 오류는 별개입니다. 스크립트 재컴파일 및 Inspector 변경은 없습니다. 결과는 `Assets/QA/FleetSquare/Polished.png`입니다.

## 승인된 픽셀 시안 적용 (2026-10-26)

- 함대 화면에만 짙은 질감 배경·픽셀 금속 프레임·황동 선택 표시·Galmuri11 픽셀 폰트·프레임 버튼을 적용했습니다. 상단 재화 HUD는 기존 화면을 드러내며 공용 스타일·다른 메뉴·카메라는 수정하지 않았습니다. 선택 정보는 테두리 장식 없이 살짝 어두운 배경으로만 구분합니다.
- 아군과 적 영역은 중앙 화살표를 제외하고 같은 너비·높이입니다. 아군은 본함 포함 3×3 정사각형 칸, 적은 테두리 없는 3열×4행 픽셀 마름모입니다. 미편성 목록은 6열 정사각 프레임이며 수량은 프레임 오른쪽 아래에 표시합니다. `GeometryChangedEvent`에서 칸 너비에 맞춰 높이를 지정해 실제 출력에서도 정사각형을 유지합니다.
- `FleetToolkitScreen`은 선택된 함선이 영향을 주는 아군 슬롯에 `is-affected`와 보호/회복/요격 문구를 표시합니다. 보호함은 `FleetEffectDefinition.AffectsFormationSlot`을 사용하고, `ImmediateRearProtection`의 실제 전투 대상 계산도 같은 좌표 규칙을 사용합니다. 전열 조건·같은 행·바로 뒤 한 칸·빈 칸을 건너뛰지 않는 규칙을 유지합니다.
- 요격 범위는 `InterceptorAttackCompo.CoversFormationSlot`의 같은 행/본선 설정을 공유합니다. 회복은 `TargetSelector.CanSupportFormationSlot`에서 실제 지원 팀·회복선 제외·열/역할 규칙을 확인해 지원 가능한 칸을 보여 줍니다. 회복 표시는 전투 중 실제 피격·체력 상태로 결정될 최종 수신자를 미리 확정하는 의미가 아닙니다. 위치가 정해지지 않은 보호·요격함의 보유 카드를 선택하면 배치 후 범위를 확인하라는 안내를 표시합니다.
- 선택 해제·다른 함선 선택 시 이전 강조를 지웁니다. 기존 배치·두 번 클릭 해제·전체 해제·모집/합성 연결과 닫기 일시정지 복귀를 유지합니다. 새 Inspector 연결은 없습니다. 기존 `Enemy Preview Rows`는 4행 설정을 유지하며 능력 수치는 기존 프리팹·효과 에셋에서 조절합니다.
- 변경: `FleetScreen.uxml`, `FleetScreen.uss`, `FleetToolkitScreen.cs`, `Fleet/Art/`의 PNG와 메타, `FleetEffectDefinition.cs`, `FleetEffectProvider.cs`, `ImmediateRearProtection.cs`, `InterceptorAttackCompo.cs`, `TargetSelector.cs`. 장식 생성 원본은 독립 시안에 있고 게임 이미지 내보내기는 `AgentScripts/export_fleet_ui_assets.cjs`입니다. 게임용 PNG는 Point·무압축·밉맵 없음으로 임포트했습니다.
- 검증: Unity C# 컴파일 성공, 최종 USS 경고 없음. 1080×1920 Game 뷰에서 양쪽 영역 482×559, 아군 슬롯 156~157 정사각형, 미편성 프레임 160×160, 적 표식 12개와 텍스트 가로 넘침 없음을 확인했습니다. 보호함 선택은 같은 행 바로 뒤 1척만 강조, 다른 행/전열이 아닌 공급 칸은 제외했습니다. 회복 가능 7척 표시, 요격 같은 행/본선 범위, 선택 해제·일반 공격함 전환 시 지원 강조 0개, 닫기→열기 시간 배율 1→0을 확인했습니다. 구매·합성·보상 지급은 호출하지 않았습니다.
- 기존 `MerchantLedger needs an icon.` 오류는 별개로 남아 있습니다. 최초 USS 임포트의 slice-scale 단위 경고는 `2px`로 수정했고, 공백이 들어간 픽셀 폰트 경로는 GUID 포함 URL로 연결했습니다. 실기기 터치와 다른 종횡비는 별도 확인 대상입니다. 실제 적용 화면은 `Artifacts/UI/FleetPixel/Applied-Fleet.png`, 보호/회복 확인 화면은 같은 폴더에 있습니다. 수정 전 파일과 당시 런타임 상태는 `AgentScripts/Backups/FleetPixel-20261026/`에 보관했습니다.

## 모집 구매 화면 픽셀 스타일 적용 (2026-10-26)

- `RecruitmentScreen.uxml`에 `RecruitmentPixel.uss`를 연결했습니다. 함대·강화 화면과 같은 Galmuri11, 짙은 질감, 황동/올리브 프레임을 사용합니다. 함선 소개 영역은 단순한 어두운 배경으로 구분하고 1회·15회 버튼을 나란히 배치했습니다.
- 기존 패널 위치와 하단 메뉴 공간, 버튼 이름·이벤트·모집 가격 및 결과 공개 화면을 유지했습니다. 새 Inspector 연결은 없습니다. 구매/모집 로직 C#은 수정하지 않았습니다.
- Play Mode 1080×1920에서 실제 적용과 5/75 다이아 표시, 버튼 및 하단 메뉴 겹침 없음을 확인했습니다. 재화를 소비하는 모집은 실행하지 않았습니다. 실제 캡처: `Artifacts/UI/RecruitmentPixel/Final-Panel.png`. 기존 MerchantLedger 아이콘 오류는 이번 UI 수정과 별개입니다.

- 모집 결과 화면에도 같은 픽셀 배경·폰트·카드 프레임·2px 배율 버튼을 적용했습니다. 15개 임시 UI 카드로 배치를 확인한 뒤 제거했으며 실제 모집·보유량 변경은 하지 않았습니다. 결과 공개 C# 로직은 유지합니다.

- 강화창의 Upgrade-Chart-Backdrop를 모집 창 바탕에 확대 적용했습니다. 함대 화면의 선택 정보 패널과 화물 적재의 중량/예상 수익 요약에도 같은 해도 패턴을 연결해 관련 UI 사이 배경 표현을 맞췄습니다. 화면 동작·수치 변경은 없습니다.

- 후속 적용 확인(2026-10-26): 모집 패널 바탕에 Upgrade-Chart-Backdrop를 연결했고, 함대 편성 전체 배경에는 같은 격자/픽셀 결을 화면 높이에 맞춘 세로형 Upgrade-Chart-Fleet-Backdrop로 적용했습니다. 개별 카드 대비를 유지하도록 배경색과 낮은 대비의 선화로 제작했습니다. Inspector 연결 없음. RecruitmentPixel.uss / FleetScreen.uss 및 원본 Artifacts/UI/UpgradePixel/Upgrade-Chart-Fleet-Backdrop.svg.

- 모집 연출 현행은 Docs/RecruitmentPromotion.md의 2026-10-26 보완을 따릅니다. 빠른 신호 섬광 공개·등급 표식/프레임·승급 픽셀 폭발/효과음을 추가했습니다. 15개 결과 미리보기와 건너뛰기(명시 전설 결과 즉시 표시/음원 정지), 2차 실패 시 1차 승급 유지, 닫기→다시 열기 초기화를 확인했습니다. 실제 지급 경로와 확률은 유지합니다.

## 함대 편성 하단 메뉴 유지·올라오기 (2026-10-26)

- 2026-10-27 배경/시작 화면 후속: `Upgrade-Chart-Fleet-Backdrop.svg` 원본에서 파도 곡선만 제거하고 같은540×928 PNG로 다시 내보냈습니다. 기존 Point 임포트/참조를 유지해 함대와 모집 결과 배경에 함께 적용됩니다. 픽셀 결·격자·가는 장식과 팔레트는 유지합니다. `SampleScene`의 FleetScreen은 초기 비활성으로 저장하고 초기 패널은 기존 Upgrade를 사용합니다. 재생 전 미리보기와 재생 시작에 함대 편성이 먼저 나타나는 상태를 방지합니다.
- Unity MCP 재시작 확인: Upgrade/함대 비활성/강화 본문Flex/timeScale1을 확인했습니다. 시작 화면 `Assets/Artifacts/QA/WaveFree/Startup.png`, 파도 제거 적용 화면 `Assets/Artifacts/QA/WaveFree/Fleet.png`. 확인 후 강화 탭으로 복귀했습니다. 수정 전 배경 원본/PNG는 `Artifacts/UI/UpgradePixel/BeforeWaveRemoval/`에 있습니다.

- 2026-10-27 하단 아이콘 가림 수정: 공용 하단 메뉴를 `InGameNavigation.uxml/.uss`와 씬 `InGameToolkitUI/BottomNavigationScreen` UIDocument로 분리했습니다. HarborPanelSettings 안에서 sortingOrder15를 사용해 함대10·모집0보다 위, 합성20보다 아래에 표시합니다. 기존 아이콘 크기/튀어나온 위치/메뉴 높이132px는 유지합니다. `InGameToolkitScreen.Navigation Document`에 명시적으로 연결했고 기존 메뉴 버튼 중복 생성 없이 같은 이벤트를 사용합니다. 모집 결과에는 `ResultOpenStateChanged`로 메뉴를 숨기고 확인/종료 시 복구합니다. `ScreenEntryTransition.Hidden Documents`에도 추가해 조우 연출의 숨김을 유지합니다.
- Unity MCP 확인: 함대/모집 각각 실제 화면에서 아이콘 상단이 가려지지 않음을 확인했습니다. 새 메뉴의 스킬 버튼 Clickable 호출로 화면 전환과 모집 닫힘, 모집 결과 표시 이벤트의 메뉴 숨김/복원, 기존 HUD 내 중복 메뉴 없음 모두 확인했습니다. 재화를 사용하는 모집은 실행하지 않았습니다. 실제 캡처 `Assets/Artifacts/QA/NavigationOverlay/Fleet.png`, `Recruitment.png`, 확인 결과 `Artifacts/QA/NavigationOverlay/Checks.json`.

- 2026-10-27 후속 결정: 함대 편성 오른쪽 위 `닫기` 버튼을 복구했습니다. 이 버튼은 `CloseToUpgrade`를 통해 `PannelManager.ClickPanelButton(PanelType.Upgrade)`를 호출하므로 진입 전 탭과 관계없이 강화 패널로 이동합니다. 모집 화면에는 닫기 버튼을 추가하지 않습니다. 기존 화면 전환용 `Close()`는 그대로 유지합니다.
- 닫기 연출: `Exit Duration Seconds`(기본0.24초) 동안 함대 패널을 아래100%까지 내린 뒤 강화 탭으로 전환합니다. `Time.unscaledDeltaTime`을 사용하며 내려가는 동안 전투 정지를 유지하고 최종 화면 전환 시 기존 OnDisable에서 복원합니다. 올라오는 중 닫으면 현재 높이부터 내려갑니다. 중복 닫기/닫는 중 합성·모집 진입을 차단하고 다른 하단 메뉴로 전환되면 연출을 취소·초기화합니다.
- 연출 보정: 닫기 시작 시 `PannelManager.FleetClosingToUpgradeChanged`로 강화 본문을 뒤에 미리 표시하고 하단 메뉴 선택도 강화로 옮깁니다. 패널이 내려가면서 강화 본문이 드러나며, 완료 후 실제 탭을 전환합니다. 기본 시간은0.32초, 보간은 SmoothStep으로 바꿔 출발/끝의 급격한 움직임을 줄였습니다. 중간에 다른 탭을 선택하면 임시 표시 상태를 해제하고 해당 탭으로 복원합니다. 새 Inspector 참조 연결은 없습니다.
- Unity MCP 실제 확인: Play Mode에서 함대 열기(timeScale0)→닫기 핸들러→패널65.18% 하강 중 프레임을 정지해 뒤의 강화 화면과 강화 메뉴 선택을 확인했습니다. 완료 후 Upgrade/함대 비활성/임시 닫기 상태false/timeScale1/Editor 일시정지false를 확인했습니다. 닫는 중 스킬 탭을 선택하면 뒤늦게 강화로 강제 전환되지 않고 취소됩니다. 실제 캡처는 `Assets/Artifacts/QA/FleetExit/Before.png`, `Mid.png`, `After.png`, 상태 기록은 `Artifacts/QA/FleetExit/Final-State.json`입니다. 패키지의 MCP 연결 정보가 Play 전환 때 누락되는 문제는 임시 복구 후 확인했으며, 복구용 Editor 스크립트는 검증 후 제거합니다. 기존 `MerchantLedger needs an icon.` 오류는 별개입니다.

- 2026-10-27 편성 제목 정리: `8/8` 배치 수와 미편성 목록의 `몇 종 · 몇 척` 합계를 제거했습니다. `아군 배치`와 `적 위치 기준`은 각 3열 영역 중앙(중열 중심)에 정렬합니다. 전체 해제 버튼은 아군 영역 오른쪽에 유지하며, 각 함선 카드 수량 표시는 유지합니다. 합계 출력 전용 코드와 스타일도 제거했습니다.

- 2026-10-27: 모집/함대 화면 헤더의 `닫기` 버튼과 해당 UI 클릭 바인딩을 제거했습니다. 두 화면의 종료·전환은 하단 메뉴와 기존 화면 이동 버튼을 사용합니다. `Close()` 메서드는 화면 전환 코드에서 사용하므로 유지합니다.

- 2026-10-27 상단 틈 보정: 재화바48px + 현재 경험치 행28px의 끝76px에 fleetViewport를 붙였습니다. 이전 top96px에서 남던20px 여백을 제거했습니다. FleetScreen.uss만 변경하며 하단 메뉴 영역132px/진입 연출은 유지합니다. 수정 시 Unity MCP에 연결 가능한 Editor가 없어 실제 Game 뷰 재확인은 하지 못했고 USS의 상단 치수 일치를 확인했습니다.

- 함대 편성은 `fleetViewport`(상단64/하단132 UI px, overflow hidden) 안의 `fleetPanel`로 표시합니다. 화면 아래에서 올라오는 중에도 하단 메뉴의 입력 영역을 가로채지 않습니다. 기존 함대 본문은 같은 배치·디자인을 유지하고 보유 목록의 ScrollView가 남은 높이를 사용합니다.
- 함대 화면 상단 경계: `.fleet-screen` 상단에 2px 황동색 선을 추가해 재화/레벨 바와 편성 패널을 구분합니다. 강화·스킬·모집 패널의 선과 같은 색/두께입니다.
- 함대 하단 버튼 외곽선: 합성/모집 버튼은 프레임 이미지가 이미 테두리를 포함하므로 `mergeButton`/`recruitButton` ID에 각 방향의 테두리 너비0px/색transparent를 지정해 기본·선택·포커스의 바깥 사각선을 숨깁니다. 프레임 PNG는 변경하지 않습니다.
- `FleetToolkitScreen`의 Opening presentation → Entrance Duration Seconds(기본0.28초)로 조절합니다. Time.unscaledDeltaTime으로 재생해 함대의 전투 일시정지 중에도 움직이고, 빠르게 다른 메뉴로 이동하면 코루틴/임시 이동을 정리합니다.
- `UpgradePixel.uss`는 공통 bottom-nav를 하단에 고정하고 lower panel에 132px 공간을 확보합니다. 강화·스킬 내용이 모두 숨겨지는 함대 탭에서도 메뉴가 위로 당겨지지 않습니다. 기존 메뉴 버튼 이벤트와 PannelManager 연결을 재사용합니다.
- 변경: FleetScreen.uxml, FleetScreen.uss, FleetToolkitScreen.cs, InGame/UpgradePixel.uss. Inspector 새 참조 연결이나 데이터/가격 변경은 없습니다. 수정 전 백업 AgentScripts/Backups/FleetNavSlide-20261026/.
- 확인: 1080×1920에서 함대 viewport y64~1788, 메뉴 y1788~1920, 하단 본문 버튼 yMax1748으로 겹침 없음. 메뉴 중앙에서 함대 패널 Pick은 null, HUD는 fleetNav를 반환합니다. 30프레임 올라오기 중 메뉴 입력 차단 0프레임, 본문 y790→64로 이동 후 정착을 확인했습니다.
- 기존 Clickable 버튼 콜백으로 함대→강화/스킬/모집 전환 시 함대 닫힘과 TimeScale0→1, 다시 함대 진입 시 1→0, 빠른 재진입, 합성 열기/닫기 중 0 유지와 본문 복귀를 확인했습니다. 실제 배치 변경/모집/합성은 실행하지 않았습니다. 사용자 플레이 중 바뀐 보유량/재화/편성은 이전 백업으로 덮지 않습니다.
- 실제 화면 Artifacts/UI/FleetNavSlide/Fleet-With-Menu.png, 올라오기 Fleet-Entrance.gif. 최종 컴파일 실패/USS 경고 없음. 기존 MerchantLedger 아이콘 오류는 별개입니다.

- 모집 결과창 디자인 후속 정리: 함대 화면과 같은 차콜/황동 및 세로 해도 배경을 사용합니다. 등급색으로 카드 전체를 물들이던 처리를 제거해 모든 카드 프레임을 원래 색으로 통일했습니다. 이름은 크림색, 작은 등급 표식과 승급 효과만 저채도 등급색을 사용합니다. 카드 높이228 UI px, 함선 아이콘144×112 UI px, 이름22px로 축소하고 고정 여백을 둡니다. 실제 Game 뷰에서 15개 카드, 프레임 tint 모두 white, 아이콘 실제 크기를 확인했습니다. 결과 Artifacts/UI/RecruitmentFeel/Polished-Result-Preview.png. Inspector 연결/가격/승급 판정은 그대로입니다.
- 모집 결과창 배경 후속: 배경 전용 요소 `recruitment-result-background`의 opacity는0.7입니다. 부모 결과 패널은 투명하게 두어 카드/제목/버튼까지 흐려지지 않게 했으며, 제목 아래 결과 설명 `resultSummary`는 레이아웃에서도 숨깁니다. 결과 카드는 후속 확대 요청에 따라4열(너비23.8%/좌우 여백합1.2%), 높이228px입니다. 내부 함선은144×112px, 이름22px/등급18px이며 프레임의 slice 배율은2px로 유지합니다.
- 모집 재화 부족 표시: 1회/다중 모집/결과창 다시 모집 버튼마다 보유 재화와 해당 비용을 비교해 `is-unaffordable`를 갱신합니다. 부족한 버튼은 강화 버튼과 같은 붉은 배경/프레임 틴트 및 밝은 붉은 글자로 표시하고, 연출 중이라서만 비활성화된 버튼에는 부족 표시를 붙이지 않습니다. 구매 가능 여부와 실제 차감 로직은 기존 경로를 사용합니다.

## 함대 편성 정보 배치 정리 (2026-10-27)

- 제목/적용 시점은 상단 한 묶음으로 정리하고 공용 제목44px/안내22px를 사용합니다. 본문 바깥 여백은 좌우32px입니다.
- 아군/적 위치 기준 영역은 50:50, 동일 높이를 유지합니다. `전체 해제`는 아군 제목 옆 버튼으로 두고, `formationCount`에 본선을 제외한 호위선 편성 수/8칸을 표시합니다. 아군3×3 정사각 슬롯과 적3열×4행 위치 마커는 그대로입니다.
- 선택 정보는 함선 아이콘, 이름/지원 역할/지원 가능 수, 설명, 현재 조작 결과 순서로 묶었습니다. 기존 `statusLabel`을 이 영역으로 옮겨 배치 성공/실패 안내를 하단 버튼과 분리합니다. 지원 범위는 기존 실제 능력 데이터로 그리드에 표시합니다.
- `inventorySummary`에는 현재 미편성 함선 종류/총척수를 표시합니다. 카드6열/정사각 프레임을 유지하고 이름·수량은22px, 카드 높이224px/줄 간격12px로 정리했습니다. 목록은 내부 스크롤을 사용하며 합성/모집 버튼과 편성 해제 안내는 하단에 고정합니다.
- UXML 이름/버튼 연결을 유지합니다. C#은 기존 Refresh에서 위 두 요약 수치와 안내 문구만 갱신하며 편성·재화·지급 규칙이나 Inspector 참조는 바꾸지 않습니다.
- 확인: UXML XML 구조와 C# 화면 요소 이름 참조를 확인했습니다. 소스 UXML/USS와 기존 에셋을 사용한 별도 브라우저 미리보기는 `Artifacts/UI/FleetInformation-20261027/`에 있습니다. 이 미리보기는 실제 Unity Game 뷰 캡처가 아닙니다. Unity MCP/CLI 연결이 없어 실제 Game 뷰의 폰트·스크롤·지원 강조 동작 확인은 남아 있습니다.

- 후속 정리: 요청한 대로 적 위치의 `공격 우선순위`와 목록의 `함선 선택 → 아군 칸에 배치` 문구를 제거했습니다. `전체 해제`는 배경과 테두리가 있는 개별 버튼으로 보이게 하고 눌림 상태 색을 추가했습니다. `removeAllButton`의 기존 클릭 연결과 전체 해제 동작은 유지합니다. 목록의 미편성 종류/척수 요약은 헤더 오른쪽에 정렬합니다.

- 함대 슬라이드 진입 시 fleetViewport에도 #30312E 불투명 바탕을 적용. fleetPanel이 화면 아래에 있는 초기 프레임에도 뒤의 파란 전투 배경이 노출되지 않게 함.

- 위 임시 viewport 불투명 바탕은 철회. 실제 원인은 전환 시작에 이전 패널을 먼저 숨기는 순서. PannelManager.IsFleetOpening 동안 이전 패널 유지, FleetToolkitScreen의 입장 완료에서 CompleteFleetEntrance로 이전 패널 해제. 모집 OpenFormation도 선행 Close 제거. 중간 메뉴 변경은 즉시 기존 전환 취소. 검증: Artifacts/QA/FleetEntrancePanelRetention.txt.
