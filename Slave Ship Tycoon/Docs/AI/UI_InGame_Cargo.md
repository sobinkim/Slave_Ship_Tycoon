# 인게임·적재 UI Toolkit

## 보스 체력·제한 시간 HUD (2026-11-06)

- 최신 길이·두께 조정: HUD 좌우 여백 156px/높이94px, 각 행32px·게이지30px. 1080px 화면에서 게이지 폭932→692px(약26% 축소), 두께22→30px(약36% 증가)이며 중심 x540을 유지한다. 기존 60초 제한과 버튼 숨김은 유지. 실제 Game 뷰 재시작 후 반영 확인.

- 추가 요청: 보스전/추격전에서는 우측 bossEntry·bountyEntry를 부모의 is-content-encounter 상태 클래스로 숨긴다. InGameToolkitScreen이 기존 보스 스테이지·GameFlowManager.IsPursuitActive 상태를 확인하며, 복귀 시 다시 표시한다. 하단 메뉴·스킬 사용 버튼은 기존대로 유지한다.
- HUD는 좌우 36px, 게이지 오른쪽에 아이콘+간격과 같은 38px를 남겨 게이지 자체를 중앙 정렬했다. 실제 1080px 화면의 체력바·시간바 중심 모두 x540 확인. VerifyEncounterEntryButtons에서 보스 진입/실패 복귀·실제 추격 진입/철수 복귀의 숨김/복원 검증 통과. 증거: Temp/CenteredBossHud.png, Temp/EncounterEntryButtonsQA.json. 추가 Inspector 연결 없음.

- 후속 사용자 요청으로 두꺼운 패널을 제거하고 제공한 참고 이미지의 두 줄 게이지를 반영했다. `InGameScreen.uxml/.uss`의 `bossHealthHud`는 top100/left36/right180/height78이다. 작은 보스 이름 아래 시계+청색 시간바, 해골+적갈색 체력바를 쌓는다. Galmuri11·짙은 자주색 외곽선·황동 프레임·픽셀 하이라이트를 사용하며 기존 실측 높이 174에서 78로 줄였다. 시계·해골은 UXML/USS 도형이고 추가 텍스처는 없다.
- `BossHealthToolkit`은 기존 `BossBattlePresentation`의 본체 체력과 명시적 `BattleManager` 참조를 사용한다. 등장 연출 중에는 시간을 차감하지 않고, 마지막 경고 구간에는 시간 숫자와 시간바가 적색으로 바뀐다. 큰 제목·설명·남은 시간 캡션은 제거했다. 승리·실패·비활성화 시 HUD와 체력 구독을 해제한다.
- `BattleManager` Inspector의 Boss Time Limit Seconds=60은 사용자 지정값이며 코드 기본값과 SampleScene에 함께 반영했다. Boss Time Warning Seconds=15는 기존 조절값을 유지한다. 실제 `BattleStartEvent`부터 scaled time으로 진행하고, 일시정지·본체 사망 시 멈춘다. 시간 초과 사유는 기존 전투 종료→스테이지 실패 이벤트를 통해 전달하며 `InGameFeedbackToolkit`에 전용 안내를 표시한다.
- SampleScene의 HUD→BattleManager, BattleManager→BossBattleCinematics 연결을 저장했다. 추가 수동 연결은 없다. 씬 변경은 이 두 참조와 제한/경고 시간 필드뿐이다.
- 실제 1080×1920 보스전 화면에서 경험치·우측 버튼 비겹침, 실제 체력 반영, 경고/실패 안내를 확인했다. `AgentScripts/VerifyBossHudTimer.cs`의 21개 통합 검증 통과: 84px 이하 높이·배경 패널 없음, 등장 중 시간 유지, pause/resume, 실패 1회, 다음 일반 전투 초기화, 재도전 60초 복구, 제한 직전 처치·침몰 연출 중 타이머 정지·운송 진입 포함. 빠른 경계 검증을 위한 남은 시간·체력 조작은 Play Mode에서만 수행하고 종료해 제거했다. 증거는 `Temp/BossHudQA/`에 있다. 새 컴파일/USS/게임 오류는 없으며 기존 MerchantLedger 아이콘 및 Play 종료의 SeaVoyageMotor 참조 오류는 별개다.

## 재화·화물 아이콘 교체 (2026-10-29)

- 최종 화물 정정: 적용용 시트를 다시 생성하면서 승인 시안과 형태가 달라졌던 문제를 수정했습니다. 사용자가 다시 첨부한 `22b03110` 시안에서 화물 5종을 직접 분리해 기존 아틀라스 rect에 넣었으며, 추가 재생성·40px 재축소는 하지 않습니다. 원본·투명 슬라이스·적용 화면은 `Artifacts/UI/CargoIcons-20261029/ReferenceMatch/`, 재현 스크립트는 `slice_reference_cargo.py --apply`입니다. `CargoScreen.uss`의 아이콘 영역은 144×120, 이름과 간격은 8 UI px이며, 수량 0인 화물 아이콘도 본래 색으로 표시합니다. 재화는 앞서 승인된 3종을 계속 사용합니다. 실제 Game 뷰 적재 화면에서 형태·크기·잘림을 확인했습니다.

- 승인: 골드는 사각 구멍이 있는 동전, 다이아는 넓은 컷 보석, 에메랄드는 모서리를 자른 세로 보석. 화물은 내용물이 드러난 목재 상자 3종, 묶인 선박 자재, 서류 태그가 있는 닫힌 상자이며 최종 시안의 낮춘 픽셀 밀도를 적용합니다.
- `Art/Sprites/UI/{Gold,Diamond,Emerald}.png`와 `UI/InGame/Icons/Pixel/{Gold,Diamond,Emerald}.png`를 함께 교체해 기존 Sprite 연결과 USS 경로를 유지했습니다. 기존 화물 Sprite 5개가 참조하는 `Art/Sprites/Cargo/CargoInventoryAtlas.png`도 같은 rect 안에서 교체했습니다. 데이터·보상·적재 동작은 기존 연결을 사용합니다.
- 제작 원본·개별 슬라이스·교체 전 백업·교체 목록: `Artifacts/UI/CargoIcons-20261029/Applied/`. 원본 생성은 image_gen, 시트 분리 및 정수 픽셀 확대 준비는 `prepare_approved_sprites.py`입니다. 새 Inspector 연결은 없습니다. Game 뷰 적재 화면의 5종과 재화 3종을 확인했고 `Cargo-Applied.png`에 기록했습니다.

## 보스 토벌 후 운송 진입 순서 (2026-10-28)

- 2026-10-29 운송 진입 경로 통일: 운송 페이드 시작의 책임을 BossHealthToolkit에서 InGameFeedbackToolkit으로 옮겼습니다. 새 운송 출발은 SellChapterStartedEvent에서 페이드를 준비하고, 운송 PlayEntry는 직접 진입·운송 재개에서도 동일한 페이드/DEPARTURE 겹침을 보장합니다. 다른 해역에서 기존 운송으로 돌아오면 진입 연출을 다시 재생하며, 같은 운송의 다음 전투·재시도는 반복 재생하지 않습니다. 재개 시 SellChapterStartedEvent를 새로 발생시키지 않아 기존 화물·시세·출발 장비 스냅샷을 유지합니다. Inspector 추가 연결은 없습니다.

- 2026-10-29 최신: 페이드인이 완전히 끝난 뒤 DEPARTURE가 다시 닫히는 끊김을 줄이기 위해, 운송 진입 UI를 검은 화면 아래에서 미리 시작합니다. EntryFade의 CanBlendEntry(밝아지는 구간)에만 운송 UI 대기를 해제하고, ScreenEntryTransition.Play에 전경 페이드를 전달해 UI 숨김/복원 대상에서 제외하며 맨 위에 유지합니다. 이로써 같은 화면을 두 번 가렸다 여는 대신 페이드가 진입 UI를 드러냅니다. 적 함대 이동은 두 효과가 모두 끝난 뒤 시작합니다. 보스/추적의 기존 진입은 유지합니다.
- 검증: Artifacts/QA/TransportEntryBlend/Result.txt. 챕터 교체 알파1, 운송 진입 시작0.071초/페이드 종료1.197초로 자연스럽게 겹침, 진입 종료2.067초/함대 이동2.071초. 겹침 중 페이드 강제 숨김0회, 선행 함대 이동0회, 전투 시작1회, 종료 시 페이드 숨김/timeScale1. 새 컴파일/게임 오류 없음(기존 MerchantLedger 별도). 변경: EntryFadeToolkit.cs / InGameFeedbackToolkit.cs / ScreenEntryTransition.cs. 새 Inspector 연결 없음.

- 최신 후속은 즉시 암전이 아니라 0.45초 페이드아웃 → 가려진 상태에서 운송 해역 전환 → 기존 0.2초 유지/1초 페이드인 → DEPARTURE → 적 함대 진입입니다. EntryFadeToolkit의 Cover Seconds로 어두워지는 시간을 조절합니다. 기존 화면과 운송 화면의 중간 알파 및 완전 차폐 상태에서 챕터 교체를 실제 확인했습니다. 검증: Artifacts/QA/TransportFadeSequence/Result.txt. 앞서 만든 대기 연결과 나머지 진입 흐름은 유지합니다.

- 전체 화면 EntryFade가 끝난 뒤 기존 운송 DEPARTURE를 재생합니다. InGameFeedbackToolkit의 Entry Fade 참조로 대기하고 IsEntryPresentationPlaying에 대기 중/재생 중 상태를 함께 포함합니다. StageEncounterDirector는 운송 스폰 시 해당 상태가 끝나야 적 이동과 도착 시간을 진행합니다. ScreenEntryTransition이 암전을 먼저 숨기거나, 적 이동이 진입 UI 뒤에서 끝나는 문제를 제거했습니다.
- EntryFadeToolkit은 IsPlaying 읽기 상태만 추가했으며 기존 unscaled 암전 유지 0.2초/복귀 1초 및 취소 수명 관리를 유지합니다. 새 Inspector 참조 2개는 SampleScene에 연결 완료했습니다. 실제 순서·암전 해제·전투 시작 1회 검증은 Boss_Loot_Transport.md 및 Artifacts/QA/TransportEntrySequence/Result.txt 참고.

## 추적 HUD 표식 및 사거리 색상 확정 (2026-10-28)

- 후속 요청으로 HUD 철수 버튼을 display:none으로 숨겼습니다. `MainPirate.prefab`의 `MainPirateLabel`도 Editor 경로로 비활성화했습니다. 목적지는 사용자 지정대로 작은 픽셀 해골 3개가 겹친 형태로 교체했습니다. 진행바 끝에 44×36 UI px 영역을 사용하며 중앙 해골이 양쪽 해골 앞에 표시됩니다. UXML/USS 도형으로 구성하며 새 Inspector 연결은 없습니다.

- 가독성 후속: 기본 진행바 높이 8→16, 사거리 구간 12→20, 위치 눈금 6×16→8×24 UI px로 확대했습니다. 중심 높이를 유지하고 목적지 깃대를 바 아랫면에 맞췄습니다. HUD 패널 높이와 아이콘 크기는 유지합니다. 도입의 중립 구간도 노랑 대신 기존 파란 채움색을 사용합니다.

- 진행바 항로 색상 후속: 사용자 제공 경험치 바와 동일하게 채움 #397F99 / 빈 부분 #1D3C48로 변경했습니다. `BountyPursuit.uss`의 `--pursuit-route-filled` / `--pursuit-route-empty`에서 조절하며 두 함대 사이의 사거리 상태 색은 유지합니다.

- 승인 시안 적용: 아군은 작은 돛단배, 적은 기존 총공세 아이콘의 해적기 부분으로 표시합니다. 두 아이콘의 높이는 28 UI px입니다. 목적지는 진행바 오른쪽 끝의 깃발이며 철수는 왼쪽을 향한 돛단배와 화살표 버튼입니다. 아군/적/목적지 문구 및 거리 문구·숫자는 제거했습니다.
- `BountyPursuitToolkitScreen`은 기존 항로 위치 계산으로 두 표식 사이 구간을 채웁니다. Chasing 상태의 실제 `Motor.IsInAttackRange` 판정으로 공격 가능 시 청록색 #91C3AE, 불가 시 적색 #D88D7C을 표시합니다. 도입·결과에서는 중립색입니다. 공격 사거리·이동·급가속·시간 제한 값은 변경하지 않았습니다.
- 변경: `BountyPursuit.uxml`, `BountyPursuit.uss`, `BountyPursuitToolkitScreen.cs`. 기존 Inspector의 Minimum Marker Separation과 씬 참조를 유지하며 새 수동 연결은 없습니다.
- Unity 컴파일 및 USS 경고 없음. 실제 540×960 추적 화면에서 사거리 밖 붉은 구간과 표식 위치 갱신, 거리/이름 문구 제거, 목적지·철수 아이콘을 확인했습니다. 청록색 상태는 정의·연결을 확인했으며 이번 실행에서 사거리 안 상태의 캡처는 확보하지 않았습니다. 검증 후 기존 Retreat 경로로 복귀했습니다. 기존 MerchantLedger 아이콘 오류는 별개입니다. 캡처: `Assets/Artifacts/QA/PursuitIconHud/Applied.png`.

인게임 HUD, 강화, 지휘, 보스 진입용 적재, 정산, 스테이지 팝업/페이드를 작업할 때만 읽습니다. 2026-10-10 `SampleScene`의 활성 화면을 Toolkit으로 전환했습니다.

## 승인된 강화 픽셀 시안 적용 (2026-10-26)

- 2026-10-27 공용 하단 메뉴 표시 순서: 하단 메뉴는 `InGameScreen.uxml`에서 분리한 `InGameNavigation.uxml/.uss`와 `BottomNavigationScreen` UIDocument에 있습니다. `InGameToolkitScreen.Navigation Document`를 통해 버튼을 연결/해제합니다. HarborPanelSettings/sortingOrder15로 함대·모집 패널 위에 떠 있는 아이콘 끝까지 표시하고, 기존 높이/스타일/동작은 재사용합니다. 조우 연출의 Hidden Documents와 모집 결과 숨김/복원을 함께 연결했습니다. 실제 MCP 캡처/확인은 `UI_Fleet_Recruitment.md` 후속 항목을 참고합니다.

- 후속 아이콘 교체: 하단 스킬 메뉴는 사용자가 보낸 둥근 송이형 열매·양쪽으로 말린 줄기 형태를 보라색 픽셀 그림으로 반영하고 강화 아이콘에 맞춘 두꺼운 검은 외곽선을 추가한 `Icons/Pixel/UiSkillFruit-v9.png`를 사용합니다. 함대는 배치 칸 위 함선 3척, 모집은 함선 도면·밀랍 인장·연필이 담긴 발주 의뢰서입니다. 두 그림은 `Icons/Pixel/MenuIcons-v7.png`(2172×724)에서 각각 640×640 영역을 배경 위치로 표시합니다. `UpgradePixel.uss`의 기본 아이콘 영역 96 UI px에 스킬 1.15배, 함대·모집 1.2배 시각 배율과 -6px 세로 이동을 주어 강화 아이콘과 보이는 크기를 맞췄습니다. Point·무압축·밉맵 없음으로 임포트하며 실제 메뉴 캡처는 `Artifacts/UI/UpgradePixel/Nav-Icons-v9-Bar.png`입니다. 스킬 사용 버튼의 총공세/일제 사격 아이콘과 행동 연결은 바꾸지 않았습니다. 새 Inspector 연결은 없습니다.

- `InGameScreen.uxml`에 `UpgradePixel.uss`를 추가하고 하단 `pixel-growth` 영역에만 스타일을 적용했습니다. 짙은 질감 배경, Galmuri11 픽셀 폰트, 강화 항목 아이콘 프레임, 현재/다음 수치 색 구분, 재화 아이콘과 황동 강화 버튼을 사용합니다. 수치 미리보기에는 검은 배경을 넣지 않습니다. 공용 테마·전투 카메라·월드 이미지는 변경하지 않았습니다.
- 지휘 영역은 왼쪽 스킬/오른쪽 게이지로 정리하고 스킬 이름과 자동 사용 켬/끔을 표시합니다. 하단 메뉴는 프레임 없는 픽셀 아이콘이 위로 살짝 올라오는 모양입니다. 비어 있던 `TotalOffensive.asset`과 `FocusFire.asset`의 기존 Icon 참조에 승인된 총공세/일제 사격 이미지를 연결했으며 스킬 비용·효과·쿨타임은 수정하지 않았습니다.
- `UpgradeToolkitPanel`은 기존 강화 정의별 스타일 클래스를 붙여 아이콘을 표시하고, 현재/다음 값을 개별 Label로 출력합니다. 비용의 숫자와 재화 이미지는 실제 `UpgradeGrowthData.currencyType`을 사용합니다. 기존 공통 8개·콘텐츠 2개 분류, 최고 속도 도달 시간 계산, 구매·반복 입력·탭 전환 시 입력 취소는 유지합니다. 신규 Inspector 연결은 없습니다. 비용/성장량/반복 시간은 기존 매니저와 컴포넌트에서 조절합니다.
- 변경 파일: `InGameScreen.uxml`, `UpgradePixel.uss`, `UpgradeToolkitPanel.cs`, `CommanderToolkitController.cs`, `Icons/Pixel/`, 위 두 지휘 스킬 데이터의 Icon 필드. 함대 화면에서 이미 사용한 프레임/질감 이미지를 참조하며 새 아이콘은 Point·무압축·밉맵 없음으로 임포트했습니다. 내보내기 원본은 `AgentScripts/export_upgrade_ui_assets.py`입니다.
- Unity 컴파일 성공, 최종 USS 경고 없음. 실제 1080×1920 Game 뷰에서 첫 세 공통 강화가 목록 안에 온전히 보이는 168 UI px 행 높이, 콘텐츠 두 항목과 가속 도달 시간, 탭 변경 후 스크롤 0, 함대 메뉴 진입→강화 복귀와 메뉴 선택 표시를 확인했습니다. 재화 부족 상태에서 골드 강화 8개 버튼이 비활성화되는지 재화를 차감하지 않는 임시 표시 확인 후 복원했습니다. 긴 가격 `999.99T`의 글자 폭은 139 UI px로 232 UI px 버튼에 들어갑니다. 실제 구매나 유료 연속 강화는 실행하지 않았습니다.
- 기존 검증 도구 `VerifyPursuitUpgradeUi.cs`는 분리된 수치 Label과 아이콘 가격 표시를 읽도록 갱신했으며 이번에 해당 구매 검증 전체를 실행하지 않았습니다. 기존 `MerchantLedger needs an icon.` 오류는 별개로 남아 있습니다. 실기기 입력·다른 종횡비는 별도 확인 대상입니다. 실제 화면은 `Artifacts/UI/UpgradePixel/Common.png`, `Content.png`이고 수정 전 파일·재화/보유량/편성 기록은 `AgentScripts/Backups/UpgradePixel-20261026/`에 있습니다.

## 강화 분류 탭과 추격 성장 (2026-10-24)

사용자가 승인한 시안에 따라 기존 강화 제목 영역에 `공통 강화 / 콘텐츠 강화` 텍스트 버튼을 배치했습니다. 위치를 설명하던 빨간 사각형은 디자인에 사용하지 않습니다. 회색 공용 스타일과 선택 탭의 밝은 글씨·밑줄을 사용하며, 기존 강화 목록 영역만 전환합니다.

- `UpgradeToolkitPanel`은 기존 8개 강화를 공통 탭에, `PursuitMaxSpeed`와 `PursuitAcceleration`을 콘텐츠 탭의 `현상금 추적` 아래에 표시합니다. 하단 메뉴의 강화 진입 경로는 유지합니다.
- 추격 강화의 비용·현재/다음 값은 기존 `ShipUpgradeManager` 데이터를 사용합니다. 가속력 아래에는 정지 상태부터 최고 속도까지의 계산 시간(최고 속도 / 가속력)을 표시합니다. 새 수치를 UI 코드에서 결정하지 않습니다.
- 두 탭 전환 시 스크롤을 처음으로 되돌리고, 탭/하단 화면 변경 시 길게 누르기 입력을 취소합니다. 기존 비용 차감·연속 강화·재화 부족 피드백·unscaled 입력을 유지합니다.
- 실제 UI 입력 검증은 `AgentScripts/VerifyPursuitUpgradeUi.cs`에서 수행합니다. 승인 시안은 `QA/PursuitUpgrades/upgrade-tabs-wireframe.png`, 실행 캡처는 `Temp/PursuitDistanceQA/upgrade-content.png`입니다.

## 현행 화면과 책임

### 현상금 추적 함대 위치 표시 (2026-10-24)

- 승인 시안에 따라 `UI/Bounty/BountyPursuit.uxml/.uss`의 기존 바 위/아래에 적/아군 표식을 배치했습니다. 철수 버튼 하나를 유지하며 새 조작 화면은 추가하지 않았습니다. 이후 사용자 요청으로 아래 픽셀 디자인을 적용했습니다.
- `BountyPursuitToolkitScreen`은 60초 도주 진행과 실제 추격 간격을 같은 항로 척도로 환산해 표식과 바를 갱신합니다. 급가속 중에는 기존 상태 안내에 `급가속`을 표시합니다. 가까워져도 두 표식이 겹치지 않도록 위·아래 행을 구분하고, 양 끝의 이름과 화살표가 HUD 안에 들어오게 여백을 둡니다.
- 실제 전투의 간격 확대/회복, 일시정지, 목적지 100%, 양 끝 가독성, 철수/자동 복귀를 확인했습니다. 연결과 수식은 [현상금 추적](Bounty_Pursuit.md)의 현재 구현 항목을 참고합니다.

### 현상금 추적 HUD 픽셀 디자인 (2026-10-27)

- 사용자 후속 결정: 인게임 상단 정보는 꼭 필요한 기능만 남기고 배경 가림을 줄입니다. 낮은 배경 알파와 얇은 높이를 우선하며, 큰 제목·장식·중복 수치는 덜어냅니다.
- 추적 HUD는 남은 시간, 적/아군 항로 위치, 목적지, 철수 버튼을 한 줄에 배치합니다. 포스터/제목/깃발/상시 교전·간격·목표 체력 행은 제거했습니다. 기존 월드 체력바와 중복되는 수치를 별도로 표시하지 않습니다.
- Galmuri11/차콜·황동 팔레트는 유지하되 장식 프레임/패턴을 없앴습니다. 배경 전용 요소 opacity는0.3이며 글자·표식·버튼의 부모 알파를 낮추지 않습니다. 상단84px/좌우16px, 세로 여백6px와 본문56px로 기본 높이는68 UI px입니다. 새 Inspector 연결은 없습니다.
- 적/아군 표식은 바 위·아래에 작은 이름과3단 픽셀 삼각형으로 표시합니다. 남은10초에는 시간 색, 적 급가속 중에는 적 표식 색으로만 상태를 강조합니다. 교전/사거리 이탈은 마우스를 올렸을 때 툴팁에서 확인합니다. 기존 시간 진행/실제 간격 환산과 표식 위치 수식은 그대로입니다.
- 도입은 시간 위치에 `추적 시작`을 표시합니다. 성공/실패 시에는 결과 안내 줄을 잠깐 표시하고 기존1.8초 자동 복귀 흐름을 따릅니다. 편성/전투/보상/철수 로직은 수정하지 않았습니다.
- 변경: `BountyPursuit.uxml`, `BountyPursuit.uss`, `BountyPursuitToolkitScreen.cs`. 확인: UXML 구조/요소 참조와 별도 브라우저 미리보기의 도입·교전·급가속·성공·목적지 도착 상태에서 글자 잘림/표식 영역 이탈을 확인했습니다. 미리보기는 `Artifacts/UI/PursuitHud-20261027/`이며 실제 Unity Game 뷰 캡처가 아닙니다. Unity Editor 연결이 없어 실제 재임포트·폰트·클릭 동작은 남아 있습니다.

- 후속 조정: 진행 바가 제한 시간을 대신하도록 HUD의 남은 시간/도입 시간 문구를 제거했습니다. 시간 제한과 바의 시간 진행 계산은 유지하고, 결과 성공·실패는 결과 안내 줄에 표시합니다. 시계 영역을 없애 바 가로 폭을 늘렸고, 트랙 높이를6px에서12px로 키워 테두리·채움 대비를 높였습니다. 본문은68px, 항로 영역은64px입니다.
- 격차 가독성 후속: 항로 왼쪽 여백을56px에서16px로 줄이고 이름을 표식 중심에 정렬했습니다. `BountyPursuitToolkitScreen.Route Gap Scale`(기본8)은 UI에서만 상대 간격을 확대하며, 적 표식은 도주 제한 시간 끝에 목적지100%에 도달합니다. 아군~적 사이 구간은 연한 청록, 지나온 구간은 황동색으로 구분하고 각 표식 위치에 세로선을 표시합니다. 실제 함대 간격/속도/사거리/도주 시간은 바꾸지 않습니다. 별도 미리보기에서 도입·교전·급가속·결과·목적지의 표식/글자 경계를 확인했습니다. Unity Game 뷰 확인은 미수행입니다.
- 최종 승인 B안: 청록 구간과 위/아래 삼각형을 제거했습니다. 아군(크림)/적(살구) 사각 표식을 항로 위에 같은 높이로 놓고 이름도 위쪽 한 줄에 표시합니다. 바는8px 두께의 저채도 황동색이며, 표식 사이 아래에는 `거리 0.0`으로 실제 `Motor.Gap`을 표시합니다. 거리 글자는 항로 끝에서 잘리지 않도록 위치를 제한합니다. 새 Inspector 참조 연결은 없습니다.
- 표식 역주행 수정: 시간 진행에서 실시간 간격을 빼던 이전 표시식을 제거했습니다. `BountyPursuitMotor`는 적의 누적 전진 거리와 실제 간격으로 아군 누적 전진 거리를 제공합니다. HUD는 누적 거리와 남은 시간×적 최고 속도로 항로를 환산해 두 표식이 앞으로만 움직이면서 적이 제한 시간 끝에100%에 도달하도록 합니다. 적 가속은 적의 전진량 증가로 나타납니다. UI의 `Minimum Marker Separation`(기본0.08)은 두 표식의 식별 여백이며 실제 거리/게임 판정과 별개입니다. 이전 `Route Gap Scale`은 제거했습니다. 실제 거리 숫자는 그대로 유지합니다.

### 해역·보스 진입 경고 연출 (2026-10-22)

2026-10-27 변경: Obtain 보스 도전은 `BossBattlePresentation`의 Timeline 함대 진입·격침/상자 분산 연출으로 연결했습니다. 해당 참조가 정상 연결된 경우 아래의 기존 DANGER 화면을 중복 재생하지 않습니다. 일반 해적 WARNING과 최초 운송 DEPARTURE는 유지합니다. 사용자 정정으로 보스 연출은 기존 전투 화면 안에서만 진행합니다. UI 숨김·가림막·별도 회수는 제거했으며 상자 착수 후 0.6초 뒤 기존 운송 루프의 적재로 이어집니다. 2026-10-28 최신 입장은 6.9초입니다. 보스 옆을 계속 좌우/상하로 훑고 확대와 이동을 겹치며 0.14초 관성을 적용해 정지 구도를 없앴습니다. 기존 공격 외형·포구 섬광·짧은 카메라 반동으로 0.32초 간격의 위협 포격 3연발을 보여준 뒤 최신 적용은 첫 화면부터 빠르게 달리는 아군을 3초 보여준 뒤 3~4.3초에 보스로 카메라가 넘어갑니다. 아군 속도·바람·바다 흐름은 전환 중에도 4.6초까지 감속 없이 유지합니다. 재등장 구간은 속도 0.8로 일정하게 전진하며 바람 농도와 바다 속도를 분리해 재가속 느낌을 없앴습니다. 기존 질주 바람을 연결했고 바람·바다 속도는 최대 2.2배입니다. 전체 9.75초 입장이 실제 Scene/Timeline에 적용됐으며 Game 화면 검증도 완료했습니다. 입장 위협 동작은 실제 탄·피해가 없으며 UI 표시는 유지합니다. 보스 클로즈업 중에만 카메라 위치·배율이 변하고, 아군 전환과 함께 원래 시야로 돌아오며 종료/취소 때 배율·위치·관성 속도도 복원합니다. 제거한 WARNING은 다시 넣지 않습니다. 상세 내용은 [보스 전리품과 운송](Boss_Loot_Transport.md)을 확인합니다.

- 경고 띠 유지 시간을 보스 2초, 해적 1.5초로 늘렸습니다. 입장/퇴장 각 0.28초를 포함한 전체 길이는 약 2.6초/2.1초이며, 이동 속도와 브리딩 주기는 유지합니다. 프리셋 기본값과 SampleScene Inspector 값을 함께 반영했습니다.
- 운송 항로의 최초 `StageStartedEvent`에도 파란 띠의 `DEPARTURE / 운송 항로 진입` 공용 연출을 추가했습니다. `Transport Entry` 프리셋은 유지 1.5초(전체 약 2.1초)이며 색·문구·아이콘을 Inspector에서 조절합니다. 해적/운송 진입 이력을 별도로 기록해 항로 내부 구간 진행·동일 항로 복귀 시 반복하지 않습니다. 기존 운송 진입 팝업은 중복 표시하지 않습니다. 기존 시세 연출 후 전투를 시작하는 GameFlow 순서는 유지합니다. 런타임 핸들러에서 최초 재생/다음 구간 재생 억제와 timeScale=1을 확인했으며 별도 씬 참조 연결은 필요 없습니다.
- `InGameFeedbackToolkit`의 기존 `StageStartedEvent` 수신에서 보스는 도전마다, 일반 해적 해역은 한 플레이 세션의 Chapter별 최초 진입에만 연출합니다. 반복 웨이브·보스 패배 후 같은 해역 복귀에는 WARNING을 반복하지 않습니다. 진입 이력은 저장 데이터가 아닌 런타임 표시 이력입니다.
- `Shared/ScreenEntryTransition.cs/.uss`와 `InGameFeedback.uxml`의 공용 레이어를 사용합니다. 상단 검은 가림막과 경고 띠는 같은 요소에 붙어 함께 움직이며, 하단 검은 가림막이 성장 UI를 가립니다. DANGER는 빨강, WARNING은 노랑이며 흰 글자를 사용합니다. 경고 띠 전체가 unscaled 시간으로 알파 브리딩합니다.
- `InGameToolkitUI/InGameFeedback`에 `ScreenEntryTransition`을 연결했습니다. 5개 UIDocument와 기존 Canvas 4개를 Inspector에서 명시적으로 지정합니다. 화면 컴포넌트나 GameObject를 끄지 않고 루트 표시·입력 상태, Canvas와 GraphicRaycaster 상태를 저장/복원합니다. 같은 문서의 정산·팝업·페이드도 숨기고 투명 전투 창까지 입력을 차단합니다. 사용자 요청에 따라 연출은 Time.timeScale을 변경하지 않으며 전투가 계속 진행됩니다. 정산 및 다른 화면의 기존 일시정지가 끝날 때까지 진입 연출을 대기하는 규칙은 유지합니다.
- Inspector: `InGameFeedbackToolkit > Entry Transition Presets`의 경고 문구·진입 문구·띠 색·Icon(Texture2D)·Hold Seconds, `ScreenEntryTransition > Motion`의 Enter/Exit Seconds(각 0.28), Breathing Seconds(0.65), Minimum Band Alpha(0.42). 보스에는 기존 KrakenBossSoft 아이콘을 연결했고 해적 아이콘은 선택 연결용으로 비워 두었습니다. 아이콘이 없으면 아이콘과 여백을 함께 접습니다. 아이콘 크기는 USS 88 UI 단위로 문구 72 UI 단위의 실제 글자 높이에 맞췄습니다.
- GameFlow와 전투 이벤트의 발생 횟수는 변경하지 않았습니다. 기존 해적 해역 진입 팝업은 공용 연출이 연결된 경우 중복 표시하지 않습니다. 새 전환은 `EntryTransitionPreset`을 만들어 `ScreenEntryTransition.Play`로 재사용합니다.
- 정산 화면/카운트·기존 페이드·다른 일시정지가 진행 중이면 진입 연출을 즉시 시작하지 않고 해당 해역의 요청 하나를 대기시킵니다. 정산의 자동 닫힘 또는 닫기 버튼 처리 후 진입 연출을 재생하며, 최초 진입 이력은 실제 재생이 시작될 때 기록합니다. 기다리는 동안 해역이 바뀌면 이전 요청을 취소합니다. 정산 표시 중 대기, 자동 종료 후 재생, 닫기 버튼 후 재생을 실제 런타임 핸들러로 확인했습니다. 검증용 정산 표시 데이터는 보유 재화 지급 없이 사용하고 해제했습니다.
- 퇴장은 SmoothStep으로 시작/끝 속도를 완만하게 하고, 화면 밖 최종 위치를 한 프레임 렌더링한 뒤 입력 차단 레이어를 숨겨 마지막 이동이 잘리는 현상을 제거했습니다. 기존 UI는 퇴장 시작 시 먼저 복원해 가림막 뒤에서 드러나며, 전환 레이어와 기존 GraphicRaycaster의 입력 차단은 퇴장이 끝날 때 해제합니다. 실제 퇴장 도중 HUD/Canvas 표시 복원과 전투 창 입력 차단을 확인했습니다. 브리딩 종료 알파를 유지해 퇴장 직전 밝기 점프도 제거했습니다. 실제 프레임 샘플에서 마지막 이동이 101.6559→101.995→102%로 이어지고 숨기기 전 화면 밖 위치가 관측되는지 확인했으며 timeScale=1을 유지했습니다.
- 검증: Unity 컴파일 성공, 실제 540×960 Game 뷰에서 빨강/노랑 연출·아이콘 유무·모든 HUD 숨김 확인. 정상 종료/취소 시 표시·활성·Canvas·시간 배율의 정확한 복원, 비기본 상태(비활성 UI/Canvas 및 timeScale 0.35) 보존, 컴포넌트 비활성화 취소, 전투 창 입력 차단, 같은 해역 반복 억제와 보스 재도전 재생을 확인했습니다. 신규 자동 테스트는 추가하지 않았습니다. 캡처는 `Assets/QA/EntryTransition/01-boss.png`, `02-pirate.png`입니다.
- 전체 전투 연결 검증에는 기존 `MerchantLedger needs an icon` 및 `StageSpawnManager needs a PoolingManager to spawn ships` 설정 오류가 있습니다. 후자는 실제 GameFlow 보스 시작에서 확인했으며 이번 UI 변경에서 해당 스폰 참조는 수정하지 않았습니다. 연출은 실제 런타임 프리셋/핸들러로 별도 검증했습니다. 검증용 시간 배율·일시정지·임시 프리셋 변경은 남기지 않았으며 기본값과 명시적 참조를 씬에 저장했습니다.

| 씬 경로 | 담당 파일 | 연결 |
| --- | --- | --- |
| `InGameToolkitUI/InGameScreen` | `Assets/SB/UI/InGame/InGameScreen.uxml`, `.uss`, `InGameToolkitScreen.cs` | 재화/획득 로그, 항로/운송 진행·시세, 보스 진입, 하단 메뉴 |
| 같은 GameObject | `UpgradeToolkitPanel.cs` | `ShipUpgradeManager.TryUpgrade`, 함대 정비, 연속 강화 |
| 같은 GameObject | `CommanderToolkitController.cs` | `CommanderSkillManager`의 게이지·스킬 사용/자동 사용·장착/해제 |
| `InGameToolkitUI/CargoScreen` | `Assets/SB/UI/Cargo/CargoScreen.uxml`, `.uss`, `CargoCard.uxml`, `CargoToolkitScreen.cs` | `CargoManager` 적재/하역/종류 비우기, 용량·수익, 화물 선택, 보스 도전 |
| `InGameToolkitUI/InGameFeedback` | `InGameFeedback.uxml`, `.uss`, `InGameFeedbackToolkit.cs` | 판매 정산, 승패/해역 진입 문구, 전환 페이드 |

전투 함선·배경·탄환 및 함선 HP/피해 표시의 월드 렌더링은 기존 구조를 사용합니다. 이전의 사용하지 않는 `CagoPanel `, `TransportEquipmentPanel`과 기존 UI 프리팹은 보관되어 있습니다.

## 실제 연결

- 메인 화면은 기존 `CurrencyManager`, `CargoManager`, `GameFlowManager`, `ChapterDatabase`, `PannelManager`와 새 적재/강화/모집 컴포넌트를 Inspector에서 참조합니다. 런타임 자동 탐색을 하지 않습니다.
- 새 하단 메뉴가 `PannelManager.ClickPanelButton`을 직접 호출합니다. `PanelChanged`가 강화 영역의 표시와 모집 닫기를 연결합니다. 기존 `PannelManager`는 `Canvas/GameFrame/PannelButtons`에 남아 있으며 자식 uGUI 버튼은 비활성입니다.
- `UpgradePanelButton.PanelView._panel`은 비워 두었습니다. Toolkit 강화/스킬 영역은 GameObject 활성 전환 대신 `PanelChanged`로 표시합니다. `PanelType.CommanderSkills`를 enum 끝에 추가해 기존 직렬화 값을 유지했습니다. 이 화면은 같은 UIDocument의 내부 영역이므로 기존 PanelInfo에 별도 GameObject를 등록하지 않습니다. `FleetPanelButton.PanelView._panel`은 여전히 `FleetToolkitUI/FleetScreen`입니다.
- 보스 도전 버튼 → `CargoToolkitScreen.Open()` → 적재 확인 → `GameFlowManager.StartBossBattle()`입니다. 진입 가능 여부와 적재 유효성은 기존 매니저가 판정합니다.
- 적재 버튼은 누를 때 1개 적재하고 길게 누르면 반복합니다. 강화는 행 오른쪽의 강화 버튼에서만 실행하며 짧게 눌렀다 놓으면 1회, 길게 누르면 반복합니다. `Shared/ToolkitHoldRepeatInput.cs`가 두 입력을 처리하며 스크롤 이동/영역 이탈/비활성화 시 반복을 취소합니다.
- `ChangedCurrentCargoCapacityEvent` 후 적재 UI는 LateUpdate에서 갱신합니다. 카드 전체를 다시 만들지 않아 길게 누르는 중에도 같은 버튼이 유지됩니다.
- 적재는 이전 `Time.timeScale`을 저장하여 0으로 만들고 닫힐 때 복원합니다. UI 반복·획득 로그·정산은 unscaled 시간을 사용합니다. 스테이지 팝업/전환 페이드는 기존과 같이 scaled 시간을 사용합니다.
- 정산은 운송 완료 시 `SaleSettlementCompletedEvent` 결과를 자동으로 표시합니다. 하단의 지난 정산 버튼은 제거했습니다.
- 전환 페이드가 끝나면 `AffterStageClearEvent`를 **한 번** 발생시켜 기존 GameFlow를 진행시킵니다. 기존 `ScreenFadePanelControler`를 함께 활성화하면 중복 진행되므로 비활성 상태를 유지합니다.

## Inspector와 USS 조절

| 대상 | 조절할 값 |
| --- | --- |
| `InGameToolkitScreen` | 모든 Manager/화면 참조, Currency Slots의 종류·커스텀 Sprite·틴트·툴팁, 항로 문구, 로그 최대 표시 수·생존·페이드·생성 간격 |
| `UpgradeToolkitPanel` | Currency Manager(비용 충족 여부 표시), Upgrade Rows의 종류/이름/순서, 반복 시작 지연/간격, 드래그 취소 거리(패널 좌표), 피드백 시간 |
| `CommanderToolkitController` | Document, Manager. 목록은 Manager.AvailableSkills를 통해 기존 Skill Database에서 읽음. 실제 장착 슬롯 수는 기존 Manager의 Loadout에서 결정 |
| `CargoToolkitScreen` | Manager/카드 템플릿 및 HUD와 같은 Gold/Diamond/Emerald Sprite 참조, 반복 지연/간격·드래그 취소 거리 |
| 같은 컴포넌트 / Expected Revenue Feedback | Reward Count Duration Seconds(0.5), Reward Delta Duration Seconds(0.85), Reward Delta Rise Pixels(10) |
| `InGameFeedbackToolkit` | 정산 재화 목록, 정산 페이드/카운트/행 간격/유지/진입 크기, 팝업 속도·유지, 전환 페이드 시간 |
| `InGameScreen.uss` | 재화 바(64px), Lower Panel Background(top 51%), Command Area(240px), 스킬 버튼(128px), Bottom Nav(132px), 스킬 슬롯/4열 목록 |
| `CargoScreen.uss` / `CargoCard.uxml` | 세로 목록의 각 행에서 아이콘/이름/단위 중량, −/수량/+, 재화 아이콘 보상을 표시. 목록만 스크롤하고 요약과 출항 버튼은 고정 |
| `HarborTheme.uss` | 기존 역할별 색상과 `--color-surface-overlay/command/log` 토큰 |

가격·강화 증가량·화물 보상·적재 무게는 UI 코드에서 정하지 않습니다. 해당 Manager/TransportItemSO를 편집합니다. 기존 숫자와 설정을 재사용했으며 새 밸런스 규칙은 추가하지 않았습니다.

## 적재 예상 수익 피드백 (2026-10-12)

- 예상 기본 수익 영역은 화면 제목 아래, 적재함 위에 배치합니다.
- 적재함은 슬롯 내용에 맞춰 높이를 사용하고, 아래 남던 여유 공간은 화물 목록에 배분합니다. 빈 + 슬롯은 유지합니다.

- 적재 화면 상단의 준비 안내와 보유 재화 줄은 사용자 요청으로 제거했습니다. 상세창에서 해당 화물이 0개가 되면 상세창을 닫고 반복 입력도 취소합니다.
- 상세창은 비우기 −1 / 적재 +1 두 버튼을 사용합니다. 별도 전체 비우기 버튼은 제거했습니다. 둘 다 짧게 누르면 1개, 길게 누르면 반복 시작 지연(0.35초) 이후 반복 간격(0.1초)마다 1개씩 처리합니다. 예상 수익 카운트가 이어지며 0개에서 상세창이 자동으로 닫힙니다.

- `CargoScreen.uxml` / `.uss`의 기존 한 줄 예상 수익을 재화별 3개 영역으로 나누고, 숫자를 36px 굵은 글씨로 확대했습니다. 기본 수익 및 운송 장비 효과 포함이라는 의미는 유지합니다.
- `CargoToolkitScreen.cs`에서 수익 변경 시 현재 표시값부터 목표까지 0.5초 동안 감속하며 카운트합니다. 연속 적재 중에는 현재 표시 숫자부터 새 목표로 이어집니다. 화면을 처음 열 때는 기존 총액을 즉시 표시합니다.
- 변경된 재화에만 `+증가분` 또는 감소분을 표시하고 테두리를 강조합니다. 변화량은 0.85초 동안 조금 떠오르며 사라집니다. 모든 시간은 unscaled 기준이며, 수익 계산과 실제 적재 로직은 기존 것을 사용합니다.
- Unity C# 컴파일 및 새 UXML 요소 로드를 확인했습니다. 실제 적재 애니메이션, 다른 화면 비율의 시각 확인은 수행하지 않았습니다. 별도 씬 참조 연결은 필요 없습니다.

PanelSettings는 공용 TextCore 폰트/테마와 1080×1920 너비 기준 스케일을 공유합니다. 정렬은 `InGamePanelSettings` 100 → 기존 함대/모집 150 → `CargoPanelSettings` 300 → `FeedbackPanelSettings` 500입니다.

## 재화바·지휘 스킬·적재 디자인과 UX (2026-10-10 최신)

- 재화바는 64px 높이의 한 줄이며 그림 아이콘과 보유량만 표시합니다. 이름/용도와 정확한 보유량은 툴팁에서 확인합니다. 백만 미만은 쉼표로 구분한 수치, 그 이상은 기존 축약 표기를 사용합니다.
- `Assets/SB/Art/Sprites/UI/`의 Gold, Diamond, Emerald를 SampleScene의 Currency Slots.Icon에 연결했습니다. 기존 함선의 굵은 외곽선과 색감을 참고해 생성한 투명 이미지입니다. USS로 만든 동전/보석 도형은 제거했습니다. 아이콘 교체/틴트는 기존 Inspector 필드에서 조절합니다.
- 지휘 스킬은 하단 전투 경계에 128×128 아이콘을 가로로 배치합니다. 자동 사용 버튼은 아이콘 줄의 오른쪽 위에 있습니다. 장착 슬롯이 많아지면 가로 스크롤할 수 있습니다. 버튼에는 지휘 비용·재사용/사용 중 남은 시간·진행 막대를 표시하고, 아래에는 사용 가능/부족/대기/대상 없음/미장착 상태를 표시합니다. 이름은 툴팁과 스킬 탭에서 확인합니다.
- 하단 메뉴는 강화 / 스킬 / 함대 / 모집입니다. 스킬 탭에서 장착 슬롯 선택 → 목록의 스킬 선택 → 장착 버튼 순서로 편집합니다. 선택 슬롯 해제도 이 탭에서 처리합니다. 목록은 4열로 감싸며 세로 스크롤합니다. 중복 장착 방지와 재사용 대기 유지는 기존 Manager 규칙을 사용합니다.
- 2026-10-11 사용자 요청으로 총공세/일제 사격의 생성 그림 아이콘 연결을 제거했습니다. 아이콘이 없는 스킬은 이름으로 표시하며, 미장착 슬롯은 +로 표시합니다.
- 강화 카드는 이름/Lv, 현재→다음 수치, 비용/강화 버튼을 구분합니다. CurrencyChangedEvent와 UpgradeEvent로 상태를 갱신하며 재화 부족 시 강화 버튼을 비활성화하고 이유를 표시합니다. 카드 본문은 강화 입력을 받지 않습니다.
- 적재 슬롯은 상세 카드와 분리했습니다. 빈 칸과 적재된 칸 모두 4열·동일한 140px 높이를 유지합니다. 적재 칸에는 그림/이름/수량을 표시하고, 누르면 상세 팝업에서 무게·수익 확인, −1, 적재 +1(길게 누르기), 해당 화물 비우기를 실행합니다. 기존 두 열 카탈로그와 빈 칸의 선택 팝업도 유지합니다.
- 하단 배경은 화면 양 끝까지 불투명합니다. UI 변경으로 가격·효과·스킬 수·초기 슬롯 수를 바꾸지 않았습니다.
- C# 컴파일 및 UXML/USS 임포트 경고 없음. 1080×1920에서 재화바 높이 64, 아이콘 줄/AUTO 위치, 강화↔스킬 탭 전환, 스킬 목록 첫 행, 적재 상세를 확인했습니다. 실제 적재된 칸과 빈 칸은 모두 230×140이었습니다. 실기기 터치/다른 화면 비율과 실제 비용 차감은 별도 확인 항목입니다.
- 화면: `Artifacts/UI/HudCompact.png`, `SkillsTab.png`, `CargoCompact.png`, `CargoDetail.png`. 이번 변경 전 백업: `AgentScripts/Backups/HudSkillsCompact-20261010/`.

### 스킬 종류와 슬롯 추가

1. 기존 `CommanderSkillManager._skillDatabase`가 참조하는 `CommanderSkillDatabase.Skills`에 데이터를 추가합니다. 별도의 UI Available Skills 배열은 제거했으므로 UI 목록을 이중으로 등록하지 않습니다.
2. 새 효과 종류는 기존 CommanderSkillType, 데이터 클래스와 Manager.CreateSkillEffect의 효과 연결을 함께 구현해야 실제 사용할 수 있습니다. 데이터 등록만으로 새 전투 효과가 생기지는 않습니다.
3. 이름/설명/아이콘/비용/지속/재사용 시간은 해당 CommanderSkillData에서 편집합니다. 초기 슬롯 수와 초기 장착은 기존 CommanderSkillLoadout.EquippedSkills에서 편집합니다. 현재 슬롯은 2개이며 수량 제한을 UI에 하드코딩하지 않았습니다.
4. 장착 편집은 현재 플레이에 즉시 적용됩니다. 기존 Manager와 같이 재실행 시 초기 Loadout을 사용하며, 이번 UI 변경에 별도 저장 기능은 추가하지 않았습니다.

아이콘 생성 방식/프롬프트 기록: `Artifacts/UI/PirateHudIcons.md`.

## 하단 배경과 발사 오류 수정 기록 (2026-10-10)

- 좌우 24px 바깥 여백을 제거하고 하단 불투명 배경을 추가했습니다. 이후 위 디자인 변경에서 `lowerPanelBackground`를 공통 Flex 컨테이너로 확장했습니다.
- `ArcProjectileAttackCompo needs a projectile prefab.` 발생 당시 저장된 프리팹의 탄환 참조는 정상이었지만 Editor가 로드한 함선 에셋에서는 null이었습니다. 관련 함선 프리팹을 의존성 순서로 재임포트하여 복구했습니다. 전투 스크립트나 프리팹의 저장된 연결은 변경하지 않았습니다.
- 재임포트 후 아군/적 함선 프리팹 18개의 탄환 참조를 확인했습니다. Play Mode에서 포탄/작살 비행과 체력 감소, 지휘 게이지 증가를 확인했고 발사 참조 오류는 재발하지 않았습니다. Play Mode 종료 뒤에도 참조가 유지됩니다.
- 수정 화면: 프로젝트 루트 `Artifacts/UI/InGame-FullWidth.png`.

## 보관 및 확인 범위

기존 `BottomUIBackground`, `currencyBar`, `CurrencyLogRoot`, `UpgradePanel`, `Commander`, `CommandStrip`, `BossCargoLoadoutUI`, `SaleSettlementUI`, `StageInfoBar`, 결과 팝업과 `ScreenFadePanelController`는 비활성화했습니다. 결과 팝업의 기존 이벤트 Controller도 껐습니다. UI Setup 도구로 이전 화면을 재활성화하거나 연결을 덮지 않도록 주의합니다.

- C# 컴파일 성공, UXML/USS 임포트 경고 없음. 1080×1920 HUD/지휘 설정/적재 화면을 렌더링해 한글·카드·아이콘·배치를 살폈습니다.
- 자동 테스트는 추가하거나 실행하지 않았습니다. 강화 차감, 전체 편성 해제, 보스 출항·실제 운송/정산, 스킬 사용, 반복 입력의 실기기 터치와 Safe Area/다른 화면 비율은 별도 동작 확인이 필요합니다.
- UI 변경 전부터 관측된 `MerchantLedger needs an icon.`은 장비 데이터의 아이콘 누락으로 남아 있습니다. 탄환 참조 오류는 위 재임포트로 복구했습니다.
- 화면 캡처: 프로젝트 루트 `Artifacts/UI/`. 씬 백업: `AgentScripts/Backups/SampleScene.before-hud-cargo-toolkit.unity.backup`.
- `AgentScripts/InstallInGameCargoToolkit.cs`는 일회성 연결 작업 기록입니다. 이미 전환한 씬에 재실행하지 않습니다.

## 운송 시세 보너스 HUD (2026-10-12)

- `InGameToolkitScreen.Transport.cs`는 기존 `InGameToolkitScreen`의 partial 파일로 운송 화물 표시와 시세 피드백을 담당합니다. 별도 화면이나 매니저는 추가하지 않았습니다.
- 운송 중 항로 카드 안에 현재 적재 화물을 병렬로 표시합니다. 타일은 88×88px 정사각형이며, 각 화물의 기존 `TransportItemSO.Icon`, 이름, 적재 수량을 사용합니다. 진행 수치는 제목 줄 오른쪽으로 옮겼고, 기존 항로 상세 안내는 운송 중 숨깁니다.
- 배율은 `MarketPriceManager`의 실제 화물별 독립 정수 누적 배율을 표시합니다. 시안의 고정 예시 배율을 게임 수치로 사용하지 않습니다. 예상 획득 재화는 Gold·Diamond·Emerald를 나누어 표시하고 `TransportEquipmentManager.ApplySnapshotModifiers`의 운송 장비 효과를 포함합니다. 시세·화물 보상·장비 수익 계산은 기존 로직을 사용합니다.
- 화물 아이콘에서 보너스 숫자가 튀어나온 뒤 진동과 halo 강조로 결과를 표시합니다. 이후 기존 재화 아이콘이 해당 예상 수익 칸으로 날아가고 숫자가 증가합니다. 별도 완료·상태 문구는 표시하지 않습니다.
- 시세 이벤트의 스냅샷은 FIFO 큐에서 순서대로 연출합니다. Obtain 시작 및 컴포넌트 비활성화 시 코루틴·대기 스냅샷·비행 아이콘을 정리합니다.
- `InGameFeedbackToolkit`의 StageTransition은 명시적으로 연결한 `inGameScreen.IsTransportBonusPlaying`이 끝나기를 기다립니다. 마지막 시세 연출을 다음 전환이 덮지 않도록 기존 전환 흐름에 대기를 추가했습니다.
- `SampleScene`에서 HUD의 `marketPriceManager`, `transportEquipmentManager`와 피드백의 `inGameScreen` 참조를 연결했습니다.

| Inspector 항목 | 기본값 |
| --- | --- |
| Cargo Acquire Seconds | 0.16초 |
| Cargo Suspense Seconds | 0.48초 |
| Cargo Stagger Seconds | 0.08초 |
| Cargo Resolve Seconds | 0.38초 |
| Currency Flight Seconds | 0.28초 |
| Transport Count Seconds | 0.42초 |

모든 운송 피드백 시간은 unscaled 기준입니다. 정사각형 크기와 배치·색상은 `InGameScreen.uss`의 transport 클래스에서 조절합니다.

- C# 컴파일 및 UXML/USS 임포트에서 새 오류·경고가 없음을 확인했습니다. 기존 `MerchantLedger needs an icon.`은 남아 있습니다.
- 실제 운송 진입 화면에서 기존 화물 아이콘·정사각형 배치·재화별 예상 수익을 확인했습니다. 복사한 시세 데이터로 UI 연출을 수동 확인한 뒤 실제 시세 표시와 원래 시간 배율로 복구했습니다. 자동 테스트 및 보스 진입부터 운송·정산까지의 전체 흐름 검증은 수행하지 않았습니다. 전체 운송 결과별 연출과 다른 화면 비율은 별도 확인 항목입니다.

### 운송 HUD 슬림화와 타격 연출 (2026-10-12)

- 정사각형 화물 타일은 88×88px, 기존 아이콘은 68×68px로 줄이고 중앙에 모았습니다. 이름과 수량은 한 줄입니다. 항로 제목/진행/세 재화 수익은 유지합니다.
- 획득 시 squash/stretch → 진동 강화 → 0.09초 정지 → 배율 확대와 섬광/확산 링/파편 → 재화 연속 흡수 순서로 연출합니다. 증가 없는 결과는 중립, 감소는 실패 색상을 사용합니다.
- 일반 상승은 재화당 3개, 실제 추가 보너스 상승은 재화당 5개가 0.045초 간격으로 날아옵니다. 첫 실제 도착에서 화물 배율과 정확한 예상 수익 target을 한 번 갱신하며, 후속 도착은 아이콘/숫자 punch와 확산 링만 재생합니다.
- 시세 큐, 실제 배율, 장비 snapshot 보정과 정산 금액 계산을 유지합니다. 마지막 stream과 count/impact가 끝날 때까지 기존 정산 전환이 기다립니다. FX와 transform은 종료 및 비활성화 시 정리합니다.
- 추가 Inspector: Cargo Freeze Seconds 0.09, Cargo Impact Strength 1, Currency Stream Count 3, Bonus Currency Stream Count 5, Currency Stream Interval Seconds 0.045, Reward Impact Seconds 0.22. SampleScene의 기존 시간값도 함께 저장했습니다.
- 컴파일 성공과 USS 임포트 경고 없음. 실제 운송의 화물 4개/카드 높이 238px, 시세 상승·재화 stream·수익 표시를 관찰했습니다. 전체 운송의 모든 결과/다른 기기 비율과 터치 검증은 별도 항목입니다. Play Mode 종료 중 Unity 내부 transform assertion이 잠시 기록되었으나 재실행 후 운송 연출 중에는 재발하지 않았습니다. 기존 MerchantLedger 아이콘 누락 오류는 유지됩니다.

### 운송 배경 제거·현재 구간·운 보너스 반짝임 (2026-10-12)

- 운송 중 큰 route-card 배경을 투명하게 바꿨습니다. 현재 구간은 상단 우측 `현재 N / M 구간`의 30px 굵은 금색 배지로 표시합니다. 화물 타일과 재화 칸은 유지하며 제목/화물 이름/수량/예상 재화 제목은 외곽선으로 바다 배경 위 가독성을 보강했습니다.
- 기존 실제 보너스 조건(HasBonusMultiplier && target > acquired)에서 해당 화물만 금색으로 강조하고, Painter2D의 흰 중심/금색 네 갈래 별 7개가 순차적으로 반짝입니다. 추가 보너스가 없는 일반 상승 및 실패에는 별을 재생하지 않습니다.
- 별은 화물 anchor 아래 캐시하고 transform/opacity만 변경합니다. 기존 transportFx.Clear와 별개로 다음 시세에서 재사용합니다. 별과 금색 강조는 1.05초 동안 유지되며 마지막 별까지 정산 전환이 기다립니다. Obtain/비활성화 시 기존 parent 정리로 함께 해제됩니다.
- Inspector의 Lucky Upgrade Sparkle에서 Bonus Sparkle Seconds(1.05초), Bonus Sparkle Count(7개)를 조절합니다. 기존 시세/화물 보상/장비 snapshot 계산은 유지합니다.
- C# 컴파일 및 USS 임포트 오류/경고 없음. 실제 운송에서 큰 배경 alpha0, 카드 높이240px, 현재 구간 배지30px/261px폭을 확인했습니다. 기존 MerchantLedger 아이콘 누락 외 새 런타임 오류는 관측하지 않았습니다. 자동 테스트와 다른 기기 비율 검증은 수행하지 않았습니다.

- 실제 운송 4-1 클리어의 보너스 상승에서 다이아/에메랄드/선박 자재의 금색 배지와 흰색·금색 별빛을 화면 캡처로 확인했습니다. 연출 종료 후 다음 구간과 일반 정착 상태로 진행하며 새 런타임 오류는 없었습니다.


### 화물별 순차 공개·상승률·세로 빌드 (2026-10-13)

- 화물을 한 개씩 강조합니다. 선택되지 않은 화물은 opacity 0.35로 낮추고, 현재 화물의 실제 기본 배율 획득 → 진동 → 잠깐 정지 → 결과 공개 → 재화 stream → 예상 수익 반영을 마친 뒤 다음 화물을 표시합니다. 배율이 바뀌지 않은 화물은 연출을 생략합니다.
- 일시적인 `transportReveal`은 화물 이름과 `시세`, 해당 화물의 기존 대비 시세 상승률, 배율 before→after, 재화별 전체 예상 수익 before→after 및 증가분을 표시합니다. 평상시에는 숨깁니다. 변화가 있는 재화 행만 표시하고 내용에 따라 높이가 달라집니다.
- 상승률은 `(target / before - 1) × 100`입니다. 전체 예상 수익의 퍼센트로 표기하지 않습니다. 전/후 금액은 같은 운송 장비 snapshot 보정을 포함해 계산하며, 단일 화물 override 인자를 사용하므로 계산 중 실제 표시 배율을 임시 변경하지 않습니다.
- 기존 큰 항로 배경은 계속 투명합니다. 제목/화물 이름/수량/예상 재화 제목은 작은 어두운 칩 위에 솔리드 글자를 사용합니다. 현재 구간 배지는 유지합니다.
- `GameFlowManager.transportPresentation`을 기존 InGameScreen에 명시적으로 연결했습니다. 중간 구간의 다음 전투도 현재 화물 연출 완료를 기다리고, 기존 마지막 정산 대기는 유지합니다. 기존 운송 클리어 팝업 표시 구독만 제거해 새 공개 연출과 겹치지 않게 했습니다. 진행/정산 이벤트 및 실제 수익 계산은 유지합니다.
- Inspector 저장값: Acquire 0.14초, Suspense 0.48초, Bonus Suspense 0.78초, Freeze 0.16초(긴장 구간 안에 포함), Resolve 0.28초, Flight 0.24초, Count 0.36초, Sequence Gap 0.12초. 기존 3/5개 stream, 7개 별빛과 1.05초 보너스 반짝임을 유지합니다.
- Windows64 실행 빌드는 540×960 Windowed, Native Resolution false, Resizable Window false, Allow Fullscreen Switch false입니다. UI PanelSettings의 1080×1920과 같은 9:16 비율로 실행합니다. 기존 Android 회전 설정은 변경하지 않았습니다.

- C# 컴파일 성공 및 UXML/USS 임포트 확인. 1080×1920 화면에서 복사한 시세 데이터로 4개 화물의 순차 강조, 상승률/배율, 재화별 전체 예상액과 증가분, 보너스 별빛을 수동 확인했습니다. 원본 MarketPriceManager 데이터는 변경하지 않았고, 실제 표시와 Time.timeScale=1로 복구한 뒤 Play Mode를 종료했습니다. 기존 MerchantLedger 아이콘 누락 외 새 UI 런타임 오류는 관측하지 않았습니다. 자동 테스트와 전체 전투→운송→정산 검증은 수행하지 않았습니다.

- Windows Player 시작 시 기존 저장 해상도도 9:16 Windowed로 덮어씁니다. 최대 540×960이며 작은 모니터에서는 9×16 정수 단위로 축소해 같은 비율을 유지합니다. Editor 및 모바일 빌드에는 이 초기화가 적용되지 않습니다.

- Windows64 Player 빌드 성공(32.1초, 오류 0개). Pipeline Runtime 설정 없음 경고 1개는 Editor 연동용 Pipeline이 Player에서 비활성화된다는 안내입니다. 세로 창 초기화가 Player RuntimeInitialize 목록에 포함된 것을 확인했습니다. 전체 실행 폴더 177개 파일을 Downloads/SlaveShipTycoon-20261013-TransportUI로 이동했고 outputs/SlaveShipTycoon-20261013-TransportUI.zip도 보관했습니다. EXE 단독 실행 또는 실제 PC 창의 수동 검증은 수행하지 않았습니다.

### 운송 루프·동시 시세 공개·상시 축소 HUD (2026-10-13)

이 항목은 위의 화물별 순차 공개와 큰 운송 HUD 설명을 대체하는 최신 구현입니다. 목적은 출항 화물의 가치 상승, 마지막 봉쇄선 돌파, 지급된 수익을 통한 성장, 막혔을 때 정비 후 재개를 연결하는 것입니다.

- `InGameToolkitScreen.Transport.cs`는 한 구간의 화물 시세를 동시에 공개합니다. 최신 일반 결과 총시간은 1.6초, 특별 결과는 2.2초로 기존 0.9/1.6초를 대체합니다. 화물 수만큼 대기 시간이 늘어나지 않습니다. 특별 연출은 목표 재화 증가액이 기본 화물 가치의 30배 이상일 때 후보가 되며 운송당 최대 1회입니다. 이는 표시 기준이며 실제 시세 확률·보상 계산을 변경하지 않습니다.
- 일반·특별 상승 모두 0.6초 동안 링을 응축하고 아이콘을 흔든 뒤 0.1초 정지하고 공개합니다. 공개 대상 배율은 공개 전 `× ?`로 가리고 중립 문구를 사용하며 재화 결과 행을 숨깁니다. 결과가 먼저 보이지 않게 한 뒤 배율 pop·별빛과 coin stream을 재생합니다. 예상액 카운트와 목표 숫자·아이콘 punch는 첫 실제 coin stream 도착부터 시작합니다. 감소·변동 없음은 화물을 확대하지 않습니다.
- 화물 타일의 상태별 사각 배경과 사각 flash VisualElement를 제거했습니다. 시세 공개 영역도 투명하게 두고 외곽선이 있는 글자와 링·별빛으로 강조합니다. 기존 화물 그림 에셋은 그대로 사용합니다.
- 운송 HUD는 항상 작은 형태를 유지합니다. 1080×1920 기준 평상시 항로 영역 높이는 실측 126px입니다. 화물 타일은 평상시 56×56px이며 시세 공개 중에만 92×92px로 커집니다. 공개 종료 시 0.18초에 걸쳐 축소합니다. 화물 그림은 50×50px에서 82×82px로 함께 바뀝니다.
- 상단 운송 영역에는 화물과 목표 재화의 `도착 예상` 금액을 중심으로 표시합니다. 중복된 세 재화 예상액, 상세 문구, 기본·시세·장비의 상시 설명 줄은 숨깁니다. 기존 수익 계산과 정산 내역은 유지하며 재화 stream은 화면에 보이는 목표 재화 아이콘으로 향합니다. 미지급 예상액을 보유 재화로 표현하지 않습니다.
- 목표 재화는 출항 시 운송 장비 snapshot의 정산 효과가 한 통화이면 그 통화로 고정하고, 미장착·효과 없음·여러 통화 효과이면 Inspector의 `Transport Goal Currency`를 사용합니다. 실제 적재·시세·지급 통화는 바꾸지 않습니다. `TryGetTransportValueBreakdown`은 동일 snapshot으로 기본 화물 가치, 누적 시세 보너스, 운송 장비 기여를 구분합니다.
- 마지막 구간의 항로 제목은 `마지막 봉쇄선`입니다. 마지막 시세 공개가 끝난 뒤 기존 전환·정산 이벤트를 진행합니다. `AffterStageClearEvent`의 기존 한 번 발생 경로를 유지합니다.
- 정산은 `운송 완주`와 하역 완료를 표시하고 목표 재화의 최종 지급액을 크게 강조합니다. 기존 세 재화 카운트, 지급 완료 강조, `함대 강화`·`호위선 모집` 버튼을 제공합니다. 목표와 분해 내역은 `SaleSettlementCompletedEvent`에서 저장하며 이후 운송 UI 초기화·지난 정산 재생에 따라 바뀌지 않습니다. 분해 합계가 실제 지급액과 다르면 해당 내역을 숨깁니다. 카드 높이는 최신 조정에서 74%이며 내용은 스크롤하고 성장 버튼은 하단에 둡니다. 자동 진행·자동 닫기를 유지하며 UI에서 재화를 다시 지급하지 않습니다.
- `GameFlowManager.ReturnToFarming`으로 현재 운송 구간을 정박한 뒤 이전 파밍 해역에 복귀할 수 있습니다. `운송 재개`는 같은 구간으로 돌아가며 화물, 누적 시세, 출항 장비 snapshot을 유지합니다. 정박·재개 시 출항/정산 이벤트를 다시 발생시키지 않습니다. 정박 중 다른 보스 출항 및 챕터 전환 중 복귀·재개를 막습니다. 실패 문구는 기본 가치 유지와 보너스 차감의 구간당 1회 규칙을 안내합니다.
- `Chapter_02/Stage_02_01.asset`의 첫 적 편성은 6척에서 3척으로 줄였습니다. `Stage_02_05.asset`은 일반 포격함 한 척을 기존 회복 지원함으로 바꿔 마지막 봉쇄선의 역할을 구분했습니다. 해당 두 편성 외 장비·경제·시세 확률을 일괄 변경하지 않았습니다. 변경 전 데이터는 `QA/TransportLoop/Before/`에 보관합니다.

| 주요 조절 위치 | 항목과 기본값 |
| --- | --- |
| InGameToolkitScreen / Transport goal and result feedback | Transport Goal Currency: Gold, Transport Result Seconds: 1.6, Transport Special Result Seconds: 2.2, Transport Anticipation Seconds: 0.6, Transport Reveal Pause Seconds: 0.1, Transport Special Gain Base Multiple: 30, Transport Special Results Per Voyage: 1 |
| InGameFeedbackToolkit / Settlement | Settlement Growth Hold Seconds: 6, Settlement Peak Seconds: 0.28, Settlement Peak Scale: 1.06. 기존 Settlement Hold Seconds와 더 긴 유지 시간을 사용합니다. |
| InGameScreen.uss | 평상시/시세 공개 중 화물 크기 56/92px, 그림 50/82px, 크기 전환 0.18초, 중복 예상액·상세 표시 여부 |
| InGameFeedback.uss | 정산 카드 높이 74%, 내부 스크롤 및 하단 성장 버튼 |

이번 연출 후속 변경 파일은 `InGameToolkitScreen.Transport.cs`, `InGameScreen.uss`, `Assets/SB/Animations/Scenes/SampleScene.unity`입니다. 씬 UI 컴포넌트의 두 결과 총시간은 Editor의 SerializedObject로 1.6/2.2초를 저장했고 다른 Inspector 값은 유지했습니다. 원본 시장 데이터·경제·확률은 변경하지 않았습니다.

최신 연출 코드의 컴파일은 성공했습니다. 응축→정지→공개→실제 coin 도착 단계의 런타임 QA는 진행 중이며, 아래 앞선 화면·동작 기록을 최신 연출 검증 완료로 해석하지 않습니다.

앞선 검증 기록: `TransportSuspensionTests` 4개가 통과했습니다. 현재 구간 저장, 동일 구간 재개와 출항 snapshot 초기화 방지, 정박 중 중복 보스 출항 방지, 챕터 전환 중 복귀·재개 차단을 검사합니다. 실제 전체 운송→정산은 이번 작업 중 1회 확인했으며 기존 `MerchantLedger needs an icon.` 외 새 런타임 오류는 관측하지 않았습니다. 축소 HUD 캡처는 `Assets/QA/TransportLoop/04-transport-compact.png`입니다. 이전 확대·축소 연출(05-transport-bonus.png), 74% 정산 카드와 강화·모집 연결(07-settlement-growth.png), 실제 버튼으로 운송 4-2 복귀·재개와 전후 모든 배율 유지(06-transport-resumed-compact.png)를 확인했습니다. 같은 구간 실패를 두 번 발생시켰을 때 첫 실패만 보너스가 감소하고 기본 x1 이상을 보존했습니다. 다른 기기 비율·Safe Area·실기기 터치는 미검증입니다. 세부 구현·검증 상태는 `QA/TransportLoop/Implementation.md`에 기록합니다.

최신 연출 QA: 자연 운송의 공개 전 ×?·기존 예상액 유지·타일 배경 alpha 0을 확인했습니다. 복사한 UI 시세 snapshot으로 29프레임을 기록했으며 실제 시장 값은 변하지 않았습니다. 공개 표본 0.711초, 기존 예상액 유지 0.926초까지, 금액 증가 표본 0.999초, 카운트 완료 1.281초, 확대 해제 1.636초입니다. 미리보기는 Assets/QA/TransportLoop/10-anticipation-preview.gif, 상세 기록은 QA/TransportLoop/anticipation-timing.tsv입니다. 초기 QA ScreenCapture 오류는 GameView 렌더 타깃 캡처로 교체해 해결했고 게임 소스 오류와 구분합니다. QA 종료 후 Play Mode 정지·시간 배율 1 복구 완료. Canvas 미저장 상태는 보존했습니다.

### 운송 도착 예상액 접기·펼치기 (2026-10-21 최신)

- 골드 한 통화만 보여주던 상시 목표 칸을 숨기고, 화물 아래 `도착 예상` 버튼과 접이식 재화별 예상액을 사용합니다. 기존 공용 회색 패널 스타일을 유지합니다.
- 항로 카드에 마우스를 올리면 펼치고 벗어나면 접습니다. 버튼 클릭·터치로 펼침 고정/해제하며, 고정 해제 후에도 마우스가 위에 있으면 펼침을 유지합니다. 키보드 Button 동작도 유지합니다.
- 시세 결과를 확정 공개할 때 자동으로 펼치고, 연출 종료 후 `Transport Revenue Hold Seconds`(기본 1.5초)가 지나면 접습니다. 마우스나 고정 상태가 있으면 열린 상태를 유지합니다. 펼침·접힘 전환은 USS의 0.18초 max-height/opacity 전환입니다.
- 기존 Currency Slots에 연결된 골드·다이아·에메랄드의 예상액을 같은 비중으로 표시하며, 재화 stream은 해당 재화 아이콘으로 향합니다. 보상 계산·지급·확률은 변경하지 않았습니다.
- 변경 파일: InGameScreen.uxml, InGameScreen.uss, InGameToolkitScreen.cs, InGameToolkitScreen.Transport.cs. 기존 Inspector 연결은 유지하며 새 수동 연결은 필요 없습니다.
- 검증: 컴파일 성공, UXML/USS 경고 없음. UI에만 복사한 화물·시세 표시값으로 540×960 Game 뷰의 접힘/펼침 및 세 재화 표시를 확인했습니다. 이벤트 처리의 마우스 진입, 클릭 고정 후 이탈, 고정 해제, 결과 공개 자동 열림/닫힘, 컴포넌트 비활성화·재활성화 후 초기화를 확인했습니다. 실제 포인터 이동·실기기 터치 및 전체 전투→운송→정산은 이번 검증에 포함하지 않았습니다.
- 캡처: Assets/QA/TransportRevenue/Collapsed.png, Expanded.png. Play Mode를 종료했습니다. 기존 `MerchantLedger needs an icon.` 오류는 유지되며 새 런타임 오류는 관측하지 않았습니다. 작업 중 발생한 PointerType 이름 충돌 컴파일 오류는 타입을 명시해 해결했습니다. QA 도구의 이벤트 생성 실패는 핸들러 호출 방식으로 교체했습니다.

### 운송 HUD 두께·배경 투명도 조정 (2026-10-21)

- InGameScreen.uss에서 운송 패널 배경만 rgba(48,48,48,0.5)로 조정했습니다. 텍스트·아이콘의 opacity는 낮추지 않았습니다.
- 접힘 기준 헤더 32→28px, 화물 타일 56→44px(아이콘 50→42px), 화물 여백 8→4px, 수량 행 22→18px, 펼침 버튼 30→24px로 줄였습니다. 버튼은 옅은 반투명 배경과 상단 구분선만 사용합니다. 시세 공개 중 확대 크기와 상호작용은 유지합니다.
- Editor 스타일 재임포트 후 운송 카드 높이 약 118px, 배경 alpha 약 0.502, 제목 alpha 1을 확인했고 새 USS 경고는 없었습니다. 사용자가 다른 화면으로 전환 중이어서 최종 Game 뷰 시각 검증은 미완료입니다. 기존 SeaVoyageMotor/SeaCreatureSurvivalDirector 종료 시 MissingReferenceException과 MerchantLedger 아이콘 오류는 UI 스타일 수정과 별개입니다.

### 게임 HUD 기반 숫자 릴·반전 보너스 (2026-10-21 최신)

- 승인된 연출을 실제 UI Toolkit에 연결했습니다. 웹 시안의 둥근 카드·입체 버튼·별도 미리보기 조작부를 게임에 추가하지 않고, 기존 화물 아이콘·Galmuri11 UI Outlined 폰트·각진 패널을 재사용합니다. 운송 배경 alpha는 0.7, 도착 예상 토글은 우측의 작은 문구이며 수량은 `N개`로 구분합니다.
- 화물 자리에 이번 기본 배율을 표시합니다. 기본 결과와 재화별 예상액 카운트가 끝나면 궤짝으로 복귀하고, 실제 HasBonusMultiplier가 있는 화물만 정적 후 `기본 배율 × 추가 배율`로 다시 나타납니다. 숫자 트랙은 3개 Label을 재사용합니다.
- 추가 배율은 칸마다 걸림·감속·경계 버티기·되밀림/넘김·안착을 재생합니다. 결과는 실제 PriceMultiplier/BonusPriceMultiplier에 맞춥니다. 경계 움직임의 변주는 별도 System.Random을 사용해 경제 추첨용 Unity Random을 소모하지 않습니다. 여러 보너스 화물은 동시에 재생하며 다음 진행은 기존 IsTransportBonusPlaying 경로가 기다립니다.
- 예상액은 기본 결과와 추가 결과에서 각각 기존 값부터 새 값까지 카운트하며 재화별 증가분을 잠깐 유지합니다. 접힘·마우스 호버·클릭/터치 고정 기능은 유지합니다. 운송 실패로 누적 배율이 줄어들면 기존 감소 표시 경로를 사용합니다.
- 사용자 확정 규칙 반영: 추가 배율 추첨 범위를 0~9로 변경했습니다. `누적 += Max(0, 이번 배율 - 1)`로 0이 나와도 원금·이전 누적을 지킵니다. 추가 배율 1은 기존 기본 배율, 2 이상은 곱셈입니다. 기존 기본값 1을 제외하는 누적 공식과 보너스 발생 확률(운 수치)은 유지합니다. 미지급 예상액만 연출하며 UI에서 재화를 지급하지 않습니다.
- Inspector / Transport reels: Base Spin Seconds 2.6, Reel Stagger Seconds 0.18, Bonus Quiet Seconds 0.95, Bonus Creep Seconds 0.55, Reel Count Seconds 1.1, Reel Result Hold Seconds 0.65, Detent Time Scale 1.0. 기존 Transport Revenue Hold Seconds는 자동 펼침 종료 유지 시간입니다. 새 수동 참조 연결은 없습니다. 구형 일반/특별 결과 시간은 기존 감소 표시 경로에만 남아 있습니다.
- 변경: InGameToolkitScreen.Reels.cs(신규), InGameToolkitScreen.Transport.cs, InGameScreen.uss, MarketPriceManager.cs, TransportBonusMultiplierTests.cs(신규). UXML·씬·프리팹 저장 연결은 이번 변경에서 수정하지 않았습니다.
- 검증: 컴파일 성공, USS 경고 없음. Transport 관련 Editor 테스트 6개(0/1/큰 보너스 누적 보존 2개, 기존 정박/재개 4개) 통과. 복사한 UI 화물/시세 snapshot으로 540×960 Game 뷰에서 숫자 표시 및 보너스 연출·궤짝 복귀를 확인했습니다. Gold 추가 ×0→누적1, Diamond 추가 ×1→누적5, Emerald 추가 ×7→누적35를 확인했으며 실제 시장/보유 재화/운송 snapshot은 변경하지 않았습니다. 캡처는 Assets/QA/TransportReels/02-reels.png, 03-restored.png입니다.
- 전체 실전 운송→정산·다른 해상도·실기기 터치는 이번 검증에 포함하지 않았습니다. 기존 MerchantLedger 아이콘 오류와 Pipeline 요청 연결 오류는 UI 변경과 별개입니다. 최종 Console 컴파일 오류/USS 경고는 0개이며 Play Mode를 종료하고 일시정지를 해제했습니다.

### 보너스 발생 빈도 조정 (2026-10-21)

- 화물별 독립 추첨은 유지하고, 실제 확률을 `운(%) × Bonus Chance Scale`로 낮췄습니다. MarketPriceManager Inspector의 새 계수 기본값은 0.1입니다. 운 50 기준 화물당 50%→5%, 화물 4종 중 하나 이상 발생할 확률은 구간당 93.75%→18.55%입니다. 운 100은 화물당 10%입니다.
- 운 강화 값과 추가 배율 0~9, 0일 때 원금·이전 누적 보존 규칙은 유지합니다. 위 숫자 릴 항목의 보너스 확률 유지 설명보다 이 항목을 우선합니다. 누적 보존 테스트는 추첨 계수를 명시적으로 1로 설정해 모든 보너스 결과를 계속 검사합니다.
- 검증: 컴파일 성공, 실제 씬 컴포넌트의 계수 0.1 및 운 0/50/100의 확률 0/5/10% 확인. Transport Editor 테스트 6개 통과. 씬·프리팹의 별도 연결은 필요 없으며 실제 플레이 빈도 체감은 추가 확인 대상입니다.

### 두 줄 운송 HUD (2026-10-22 최신, 시안 승인 반영)

- 평상시는 헤더 한 줄과 화물 한 줄입니다. `도착 예상` 버튼을 헤더로 옮기고, 각 화물은 기존 궤짝·누적 배율·수량을 가로로 배치합니다. 별도 수량 줄·긴 화물명·예상 정산 설명 줄을 제거했습니다. 화물 전체 이름과 수량은 툴팁으로 유지합니다.
- 540×960 Game 뷰 실측 접힘 높이는 약 44.6px, 예상 보상 펼침은 약 64.9px입니다. 보너스 회전·확정 동안에도 화물 행 높이가 유지됩니다. 보스 버튼과 상단 위치를 맞추며, 배경 alpha 0.7과 기존 Galmuri11 UI Outlined 폰트를 사용합니다.
- 기본 릴은 궤짝 오른쪽에서 회전합니다. 추가 릴은 작은 기본값과 곱셈 기호, 큰 추가 숫자로 구분하고, 확정 시 `×35`처럼 이번 곱셈 결과 하나로 합칩니다. 종료 후에는 실제 누적 배율로 돌아갑니다. 작은 릴 창과 코드의 행 높이는 모두 44 UI 단위입니다. 실제 확률·보상 지급·릴 타이밍은 이번 디자인 변경에서 수정하지 않았습니다.
- 마우스 호버·클릭/터치 고정·자동 펼침을 유지합니다. 고정 중에는 헤더 버튼 색상과 툴팁으로 표시하고 텍스트 길이를 고정합니다. 재화 예상액은 아래 한 줄로만 펼치며, 카운트는 유지하고 추가 높이를 요구하는 증가분 별도 줄은 숨겼습니다.
- 변경: InGameScreen.uxml/uss, InGameToolkitScreen.cs, InGameToolkitScreen.Transport.cs, InGameToolkitScreen.Reels.cs. 새 Inspector 필드나 수동 참조 연결은 없습니다. 기존 Transport reels 및 Transport Revenue Hold Seconds 조절 항목을 유지합니다. 씬·프리팹을 저장하거나 기존 Inspector 값을 덮어쓰지 않았습니다.
- 검증: C# 컴파일 성공, 새 UXML/USS 경고 없음. 실제 Game 뷰에서 접힘·펼침·추가 숫자 회전·곱셈 결과·궤짝/누적 배율 복귀를 확인했습니다. 복사한 UI용 화물/시세로 실제 공개 코루틴을 재생했으며 실제 적재·시장·보유 재화는 변경하지 않았습니다. 접힘/호버 상태 전환과 클릭 고정 후 이탈/고정 해제 상태를 확인했습니다. 호버는 상태 입력을 재현한 검사이며 네이티브 포인터 및 실기기 터치·전체 운송→정산은 미검증입니다. 별도 자동 테스트는 추가하지 않았습니다.
- 캡처: Assets/QA/TransportThin/01-collapsed.png, 02-expanded.png, 03-bonus-spin.png, 04-bonus-result.png, 05-reward-count.png, 06-final-collapsed.png. 기존 MerchantLedger 아이콘 오류 외 새 게임 오류는 관측하지 않았습니다. 검증 도구의 using/이벤트 생성 오류는 소스 컴파일 오류와 구분하며, 조회를 완전한 타입명으로 수정하고 호버 상태 검사로 대체했습니다. UI 미리보기 해제·Time.timeScale=1·일시정지 해제 후 Play Mode를 종료했습니다.

### 강화 목록과 지휘력 간격 (2026-10-22)

- `함대 정비` 화면에서 본선 체력·공격력·사격 속도 3개 행이 온전히 보이도록 `.upgrade-row` 높이를 152 UI px로 조절했습니다. 다음 항목의 일부가 화면 아래에 비치지 않습니다.
- 지휘력 제목/게이지 수치 행은 좌우 16 UI px, 위아래 4~6 UI px 안쪽 여백을 두고, 44 UI px 제목 행과 12 UI px 게이지 사이에 4 UI px 간격을 둡니다. 전투 자원 계산과 강화 동작은 바꾸지 않았습니다.
- 540×960 실제 Game 뷰에서 3개 행, 지휘력 행과 게이지를 확인했습니다. 캡처: `Assets/QA/RecruitmentPolish/Upgrade-540.png`.

### 화물 적재 최종 디자인 (2026-10-22)

이 절은 위의 4열 빈 슬롯·두 열 카탈로그·선택/상세 팝업 배치 기록을 대체합니다.

- 승인받은 시안을 실제 CargoScreen에 적용했습니다. 중복 슬롯과 선택/상세 팝업을 제거하고 5종 화물을 하나의 세로 목록에서 조절합니다. 상단에는 적재 중량과 세 재화 예상 수익, 하단에는 남은 공간과 보스 도전 버튼을 고정합니다.
- 화물 1개당 보상은 각 행 아래 `재화 아이콘 + 금액`으로 모읍니다. 칩은 왼쪽부터 내용 너비만 사용하고 간격은 24 UI px입니다. HUD에 연결된 Gold/Diamond/Emerald Sprite를 CargoToolkitScreen의 명시적 Inspector 필드에도 연결했습니다. 연결이 없는 다른 씬에는 재화명 대체 표시가 있습니다.
- 공용 HarborKorean 폰트, #303030 배경, #505050 사각 버튼과 공용 hover/disabled 스타일을 사용합니다. Cargo의 배치·간격은 CargoScreen.uss 안에서만 바꿨습니다. 100만 이상은 공용 K/M/B 포맷을 사용하며 정확한 금액은 툴팁에 표시합니다.
- 기존 적재/하역 Manager, 장비 효과를 포함한 수익 계산, 수익 카운트 연출, 길게 누르기, 드래그 취소, 화면 열기/닫기의 시간 배율 복원을 유지합니다. 적재 0개를 허용하는 기존 보스 도전 규칙도 유지합니다. 경제·확률·아이템 데이터는 바꾸지 않았습니다.
- 변경 파일: Assets/SB/UI/Cargo/CargoScreen.uxml, CargoScreen.uss, CargoCard.uxml, CargoToolkitScreen.cs, Assets/SB/Animations/Scenes/SampleScene.unity(3개 Sprite 참조), 본 문서.
- Inspector: 기존 Repeat Start Delay 0.25초, Repeat Interval 0.06초, Drag Cancel Distance 12, 수익 Count 0.5초/Delta 0.85초/Rise 10 값을 유지했습니다. Minimum Selected Slots는 새 목록에서 사용하지 않아 제거했습니다.
- 검증: 컴파일 성공, UXML/USS 경고 없음. 실제 540×960 화면과 360×640 캡처에서 겹침/잘림 없이 5종 목록·고정 하단 버튼을 확인했습니다. 저장하지 않는 SessionOnly 런타임 복사 데이터로 버튼 1회 입력, 40t 한도, 0개 하역 방지, 길게 누르기, 재열기 후 중복 입력 방지, 닫기 후 timeScale 1 복원을 확인했습니다. 금괴 8개의 예상 수익 163,841,600/8,960/720과 UI 목표값이 일치했습니다. 기기 터치와 전체 보스 전투는 이번 확인에 포함하지 않았습니다.
- 캡처: Assets/QA/CargoRedesign/Final.png(실제 저장된 적재 상태), Capacity-full-360.png(임시 QA, 카운트 연출 도중). 기존 MerchantLedger needs an icon. 오류는 남아 있으며 이번 Cargo UI의 새 런타임 오류는 관측하지 않았습니다.

## 화물 적재 픽셀 스타일 (2026-10-26)
- CargoScreen.uxml에 CargoPixel.uss를 연결했습니다. 픽셀 폰트·질감 배경·중량/예상 수익 요약 배경·수량 및 도전 버튼 프레임을 적용했습니다. 버튼은 모집과 같은 12px slice / 2px 배율입니다. 기존 수량·수익·중량·길게 누르기·도전 로직 및 Inspector 연결은 그대로입니다.
- 실제 1080×1920에서 화물 5행과 하단 버튼이 겹치지 않음을 확인했습니다. 적재 수량 변경·보스 시작은 실행하지 않았습니다. 새 USS 경고 없음, 기존 MerchantLedger 아이콘 오류는 별개입니다. 캡처 Assets/Artifacts/UI/CargoPixel/Applied-v2.png.

- 지휘 스킬 HUD의 이름/쿨타임 숫자를 숨기고, 아이콘 안쪽의 상단 고정 어두운 마스크 높이를 남은 쿨타임 비율로 갱신합니다. 마스크가 위로 줄어들어 아래부터 아이콘이 드러납니다. 지휘력 보유량·사용 중 지속시간은 이 쿨 표시 비율에 섞지 않습니다. 게이지 소모 수치는 유지합니다. CommanderToolkitController.cs / UpgradePixel.uss 변경, 컴파일 성공 및 이름 숨김/2개 마스크 연결 확인.

- 쿨타임 표현 보완: 위쪽 암막이 줄어드는 방식은 폐기하고, 하단 고정 금색 면이 완료 비율에 따라 위로 커지게 변경했습니다. 충전 경계는 밝은 금색 3px 선이며 재사용 대기 중에만 보입니다. 완료 시 금색 충전 면을 숨기고 기존 사용 가능 프레임을 표시합니다. 두 스킬 셀 사이 여백 16→32 UI px, 스크롤 영역 320→360 UI px. 실제 Game 뷰에 25%/75% 표시만 임시 주입해 시각 확인 후 컨트롤러 복원. 스킬 사용·게이지·재사용 수치는 변경하지 않았습니다. 캡처 Artifacts/UI/UpgradePixel/Skill-Fill-Preview-Bar.png.

- 강화 행은 개별 픽셀 패널(Upgrade-Row-Panel.png)을 사용합니다. 얇은 계단형 외곽선·황동 모서리·질감을 적용하고 9-slice(좌우16/상하10, 배율2px)로 늘립니다. 성공/실패는 이미지 틴트로 유지합니다. Point/무압축/밉맵 없음. 공통·콘텐츠 모두 같은 행 클래스를 사용하며 가격/강화 로직 변경 없음. 실제 콘텐츠 화면 캡처 Artifacts/UI/UpgradePixel/Row-Panels-Decorated-Crop.png.

- 강화 패널 뒤 바탕은 Upgrade-Chart-Backdrop.png로 교체했습니다. 픽셀 질감·해도 격자·가장자리 눈금·우하단의 희미한 나침반/점선 항로를 포함하며 기존 개별 카드 디자인은 유지합니다. 강화 영역에만 적용하고 Point/무압축/밉맵 없음으로 임포트했습니다. 원본 Artifacts/UI/UpgradePixel/Upgrade-Chart-Backdrop.svg, 실제 화면 Chart-Backdrop-Crop.png. 기능/Inspector 변경 없음.

- 공통으로 사용하는 강화 해도 패턴 Upgrade-Chart-Backdrop.png를 화물 적재 중량/예상 수익 요약 패널에도 적용했습니다. USS 파싱 오류와 컴파일 실패 없음.

- 재화 부족 상태에서 강화 버튼 전체를 붉은색으로 강조하고 가격/아이콘/상태 글자를 밝은 붉은색으로 표시합니다. 현재 선택된 강화 탭의 항목 중 보유량이 다음 비용보다 낮은 재화는 상단 재화바 아이콘과 수치에도 is-insufficient 경고색을 적용합니다. 화폐 차감·가격 계산은 변경하지 않았습니다.

- 재화바 최종 수정: 전용 Currency-Counter-Plate.png를 사용한 높이48 UI px의 얇은 카운터 3개로 구성합니다. 테두리는 1소스픽셀, 작은 모서리 장식, 아이콘36/수치30 UI px. 기존 큰 프레임을 축소하지 않고 재화바 크기에 맞는 소스를 제작했습니다. UpgradePixel.uss에서 연결하며 원본 SVG는 Artifacts/UI/UpgradePixel/Currency-Counter-Plate.svg. 실제 화면 Currency-Bar-Slim-Crop.png 확인.

- 재화바 B 시안 확정: 52×52 UI px의 아이콘 배지(내부 아이콘38)와 높이38의 숫자 티켓을 조합합니다. 숫자28px, 배지 테두리2px. 기존 동적 재화 요소를 그대로 USS로 스타일링해 보유량 갱신·아이콘 참조 로직은 변경하지 않았습니다. 티켓은 Currency-Badge-Ticket.png, 실제 Game 뷰 결과는 Artifacts/UI/UpgradePixel/Currency-Bar-B-Applied-Crop.png입니다.

- 재화바 후속 확정: 배경형 추가 시안 3번(항해 눈금판)을 적용했습니다. B안 배지/티켓 대신 높이64 UI px의 일체형 배경, 아이콘36/수치30, 하단 고정 눈금과 가는 재화 구분선을 사용합니다. Currency-Nautical-Bar.png(Point/무압축/밉맵 없음)를 UpgradePixel.uss에서 연결합니다. 실제 Game 뷰 캡처 Artifacts/UI/UpgradePixel/Currency-Bar-3-Applied-Crop.png 확인 후 Editor를 작업 전 정지 상태로 돌렸습니다. 재화 표시/소비 로직 및 Inspector 연결 변경 없음.

- 재화바 팔레트는 강화 패널 바탕과 같은 #30332E 및 크림 글자 #E5DDC6로 통일했습니다. 눈금·가장자리·구분선도 기존 황동/차콜 색을 사용하고 모양·아이콘 위치는 유지합니다. 원본 Currency-Nautical-Bar.svg / Currency-Slot-Separator.svg 및 PNG 재출력.

- 재화바 후속 높이는 48 UI px입니다. 아래 48~88 UI px에 플레이어 레벨·경험치 바를 추가했습니다. 새 PlayerProgressionToolkitHud는 같은 UIDocument와 PlayerProgressionManager를 명시적으로 참조합니다. 콘텐츠 강화는 1포인트 비용/보유 포인트를 표시하고 공통 강화는 기존 재화를 사용합니다. 보스/추적 HUD top=104, 함대 편성 viewport top=96으로 겹침을 피했습니다. 자세한 조절은 Player_Progression.md 참고.

- 경험치 HUD 후속 디자인: 일반 채움 막대를 가는 픽셀 항로와 새 전용 돛단배 아이콘으로 교체했습니다. Experience-Ship.png(32×20) / Experience-Route.png를 Point로 표시하며 기존 40 UI px 높이를 유지합니다. PlayerProgressionToolkitHud의 Sailing Seconds(0.4)와 Arrival Hold Seconds(0.08)로 이동/레벨 도착 시간을 조절합니다. 기존 전투 함선 스프라이트를 재사용하지 않으며 보상·레벨·포인트 계산은 변경하지 않았습니다.

- 지휘 스킬 HUD 후속 배치(2026-10-26): 사용자 참고 이미지처럼 상단 가로 슬롯 바와 우측 자동 사용 버튼, 하단의 얇은 지휘력 표시로 변경했습니다. command-area 높이164 UI px, 슬롯104×104/간격12, 지휘력 게이지6px입니다. 기존 프레임·질감·황동 색을 사용하고 쿨타임의 하단 충전 및 아이콘 안 남은 시간 표시를 연결했습니다. 현재 실제 장착2칸을 그대로 표시하고 슬롯 수는 CommanderSkillManager의 실제 Loadout을 따릅니다. InGameScreen.uxml / UpgradePixel.uss만 수정했으며 새 Inspector 연결은 없습니다. 실제 화면 Assets/Artifacts/UI/SkillStrip/Applied.png에서 슬롯 잘림·게이지 배치와 자동 사용 버튼 토글/복원을 확인했습니다. 백업 Artifacts/UI/SkillStrip/Before/.

- 최신 요청으로 실제 스킬 장착 슬롯을 6칸으로 확장했습니다. Assets/SB/Data/Commander/CommanderSkillLoadout.asset의 기존 두 스킬을 유지하고 추가 네 칸을 null로 저장했습니다. 현재 런타임 배열도 여섯 칸으로 확장하되 쿨타임/활성 상태는 보존했습니다. 빈 칸은 기존 + 표시, 스킬 탭에서 실제 장착할 수 있는 슬롯입니다. command-area196 UI px, 슬롯136×136/간격12로 여섯 칸을 한 화면에 배치하며 지휘력 프로그레스바는 display:none으로 숨깁니다. 지휘력 수치와 자동 사용 버튼은 표시합니다. 실제 Game 뷰에서 슬롯6개와 마지막 칸이 화면 안에 들어오는지, 게이지 숨김을 확인했습니다. Assets/Artifacts/UI/SkillStrip/Six-Slots.png. 새 Inspector 참조는 없습니다.

- 현행 최종 요청: 실제 장착 슬롯7칸(기존 스킬2+빈칸5)으로 확장하고 지휘력 텍스트/수치/자동 사용 버튼을 숨겼습니다. 아이콘136px를 유지하면서 command-area196→140 UI px, 세로 여백2px로 압축했습니다. 배경색 알파0.35/질감 tint 알파0.12로 바다를 비치며 자식 아이콘의 전체 opacity는 낮추지 않습니다. 운송의 파밍 복귀 버튼은 아이콘 줄 위쪽 우측에 겹쳐 배치해 별도 세로 공간을 차지하지 않습니다. UpgradePixel.uss, InGameScreen.uxml 및 CommanderSkillLoadout.asset 변경. 실제 Game 뷰에서 슬롯7개가 한 줄 안에 들어오고 지휘/자동 표시가 숨겨진 것을 확인했습니다. Assets/Artifacts/UI/SkillStrip/Seven-Compact.png. 새 Inspector 연결은 없습니다.

- 아이콘 간격 후속: 1080 UI px 기준 양 끝 여백과 아이콘 사이 간격을 모두16px로 맞췄습니다. command-area 가로 padding8px와 skill-cell 좌우 margin8px 조합이며, 아이콘136px/7칸/패널높이140px는 유지합니다. 실제 런타임의 좌측·중간6개·우측 총8개 간격을16px로 확인했습니다.

- 투명도 후속: 스킬 슬롯 배경은 불투명 #2A2F29, 프레임 tint와 아이콘 opacity는1입니다. 기존 공용 command-skill:disabled의 opacity0.65를 현재 픽셀 스킬 바에서만1로 덮어 빈 칸/사용 불가 슬롯도 흐려지지 않게 했습니다. 뒤쪽 command-area의 배경 알파0.35/질감 알파0.12는 유지합니다. UpgradePixel.uss 변경, 실제7개 슬롯의 불투명 상태와 패널 알파를 확인했습니다.

- 강화 목록 첫 화면은 공통 강화3개만 온전히 보이게 변경했습니다. UpgradePixel.uss의 행 높이176px/행 간격12px, maintenance-scroll max-height552px(176×3+12×2)입니다. 현재1080×1920 Game 뷰에서 실제 viewport552px, 완전히 보이는 행3개, 네 번째 시작점이 viewport 아래인 것을 확인했습니다. 캡처 Assets/Artifacts/UI/SkillStrip/Three-Upgrades-Visible.png. 기존 ScrollView와 구매 연결은 유지하며 새 Inspector 항목은 없습니다.

- 스킬 슬롯 표시 수 후속: 한 화면에6칸이 보이도록 아이콘을138×138px로 조정하고 cell 좌우 margin18px, 패널 가로 padding18px를 적용했습니다. 1080 UI px 기준 6×138+7×36=1080이므로 양끝과 슬롯 간격이 모두36px입니다. 실제 장착 슬롯7칸이면 마지막 칸은 기존 가로 ScrollView로 접근합니다. 슬롯에 맞춰 패널은148px, 배경 알파0.8/불투명 슬롯은 유지합니다.
- 스킬 패널 배경 알파 후속: command-area 배경색 알파는0.8입니다. 슬롯 자체의 불투명도와 질감 설정은 유지합니다.
- 스킬 슬롯 프레임 단순화: HUD 스킬 슬롯에서 Fleet-Frame 장식 이미지를 제거하고, 3px 단색 회색녹색 사각 테두리만 남겼습니다. 하단 구분선/쿨다운 경계선 두께에 맞추며 준비 완료 상태도 같은 프레임을 사용합니다. 아이콘 불투명도/크기, 쿨다운 표시, 슬롯 간격은 유지합니다.
- 빈 스킬 슬롯 상호작용: HUD의 빈 슬롯은 비활성화하지 않고 선택 가능하게 둡니다. 누르면 `CommanderSkillSettingsRequestedEvent`를 보내고 `InGameToolkitScreen`이 기존 스킬 탭 열기 동작을 호출해 함대 스킬 설정 패널을 엽니다. 장착된 스킬은 기존처럼 사용 버튼으로 동작하며, 사용 가능한 기술이 없는 비어있지 않은 오류 슬롯은 비활성 상태로 둡니다.
- 빈 슬롯 클릭 피드백: 설정 화면의 슬롯 선택 연동은 하지 않습니다. HUD의 빈 칸을 누르면 해당 버튼의 배경색만 잠시 밝게 표시한 뒤 기존 스킬 설정 UI를 엽니다. 장착 대상은 설정 화면에서 사용자가 직접 고릅니다.
- 기본 스킬 장착 상태: `CommanderSkillLoadout.asset`의 기존 장착 2개를 비우고 7개 슬롯을 모두 빈 상태로 설정했습니다. 다음 Play 시작 시 CommanderSkillManager가 이 기본 장착 데이터를 읽습니다.
- 콘텐츠 패널 상단 구분선: 전체 HUD 부모가 아니라 강화 패널과 스킬 설정 패널의 위쪽에 2px 황동색 선을 넣어 각 패널의 시작 경계를 표시합니다. 모집 패널도 같은 색/두께를 사용합니다.











## 보스 상단 체력바 (2026-10-28)
- 보스 프리팹 실제 크기 2배/중열 중앙. 기존 보스 아래 체력바를 숨기고 InGameScreen의 bossHealthHud를 사용합니다.
- BossHealthToolkit은 명시적 BossBattlePresentation 참조의 BossChanged와 실제 EntityHealth.OnHealthChanged로 갱신합니다. 사망/취소/비활성화 때 숨기고 구독을 해제합니다. 재도전 시 100%로 연결됩니다.
- 상단 위치 top96/left120/right190/height44, 빨간 트랙 높이36. 재화·경험치·우측 보스 버튼과 겹치지 않습니다. BossHealthQA 결과와 조절 항목은 Boss_Loot_Transport.md 참고.


- 보스 HP 외형: InGameScreen.uss의 boss-health-track은 Fleet-Frame-idle 픽셀 프레임 9-slice, 높이40/내부24. 아이콘 없음. 빨강 B94E43/밝은면 D18164/그림자71362F. 기존 체력 데이터 연결·차오름 시간 유지.

## 보스 체력바 위치와 운송 HUD 재정리 (2026-10-28)

- 보스 체력바는 화면 좌우 동일한 여백176으로 중앙 정렬(728 UI px 폭), 경험치바와 간격을 둔 top150에 놓습니다. 높이40, 기존 픽셀 9-slice와 붉은 팔레트 유지, 함선 아이콘 없음. 우측 조우 버튼과 겹치지 않습니다.
- 운송 routeCard는 top108/좌24/우184, 차콜 바탕(알파0.88), Panel-Paint 질감, 황동 상단선·진행 바를 사용합니다. 기존 Galmuri11 UI 폰트로 맞췄습니다.
- 헤더는 항로·해역, 진행도, 예상 수익 토글. 각 화물은 아이콘 옆에 큰 누적 배율/작은 수량을 세로로 묶고, 펼친 예상 수익은 별도의 어두운 하단 줄에 표시합니다. 보상 계산·실제 화물·시세 공개·마우스 올리기/클릭 고정 동작은 유지합니다.
- 변경 파일: InGameScreen.uss, InGameScreen.uxml, InGameToolkitScreen.Transport.cs(수량 요소를 배율 아래로 이동, 토글 문구). 새 Inspector 연결 없음.
- 실제 QA: Artifacts/QA/HudRefresh/BossBattle.png(중앙 x540), TransportFinalCrop.png(3종 화물, 배율과 수량, 수익 펼침), FinalResult.txt(실제 영역). 새 컴파일/USS 오류 없음. 기존 MerchantLedger 아이콘 오류 별도.

## 현상금 진입 불가 먹구름 (2026-10-28)

- 현상금 추격 버튼의 비활성 opacity를 0.45에서 1로 바꾸고, 사용 불가 상태에는 보스 도전의 `BossTransportCloud.png`와 기존 3입자 크기·움직임을 그대로 재사용합니다. 기존 버튼의 disabled 상태를 따라 표시하므로 입장 조건이나 클릭 차단 규칙을 별도로 복제하지 않습니다.
- `InGameToolkitScreen.BossTransport.cs`에서 두 버튼의 구름을 함께 갱신합니다. 숨겨진 화면과 일시정지 중에는 움직이지 않으며 참조는 연결 시 캐시하고 해제 시 초기화합니다. 기존 Inspector의 Boss Cloud Cycle Seconds / Drift Pixels / Density 값을 공용으로 사용하고 새 수동 연결은 없습니다.
- 변경 파일: `InGameScreen.uxml`, `InGameScreen.uss`, `InGameToolkitScreen.BossTransport.cs`. 보스 체력바 위치 시안은 아직 적용하지 않았습니다.
- Unity 컴파일 성공. 실제 운송 전투에서 현상금 버튼 opacity 1, 구름 표시와 입자 위치·알파 변화, 기존 보스 구름 동시 표시를 확인했습니다. 파밍 복귀 후 버튼 활성화와 두 구름 숨김, timeScale 1을 확인했습니다. 새 게임/USS 오류 없음. 기존 MerchantLedger 아이콘 오류 및 검증 도구의 Play 진입 직후 응답 시간 초과는 별개입니다. 캡처: `Assets/Artifacts/QA/BountyEntryCloud/Blocked.png`, `Available.png`.

## 보스 체력바 상단 밀착 확정 (2026-10-28)

- 사용자가 승인한 상단 밀착 시안으로 적용했습니다. 위의 중앙 정렬 위치를 대체하며, 퍼센트와 함선 아이콘은 표시하지 않습니다. `봉쇄 함대` 이름과 체력바만 표시합니다.
- `InGameScreen.uss`: HUD top96 / left36 / right180 / 높이72. 이름 높이32·아래 여백8, 게이지 높이32입니다. 경험치바와 20 UI px, 우측 보스 버튼과 24 UI px 간격이 있습니다. 카드용 프레임 이미지를 제거하고 차콜 바탕·양 끝 황동 선·기존 적갈색 채움으로 정리했습니다.
- 변경 파일은 `InGameScreen.uxml` / `InGameScreen.uss`입니다. 새 Inspector 연결은 없습니다. `BossHealthToolkit`의 실제 체력 연결, 입장 시 차오름, 사망 시 숨김 코드는 그대로 사용합니다.
- 실제 540×960 Game 뷰에서 이름·게이지 위치, 우측 버튼과 비겹침, 입장 시 빈 게이지와 보스 포커싱 후 채워진 게이지를 확인했습니다. HUD 라벨은 이름 1개이며 퍼센트 요소는 없습니다. 새 USS 파싱/게임 오류 없음. 기존 MerchantLedger 아이콘 오류는 별개입니다. 캡처: `Assets/Artifacts/QA/BossHudAttached/Applied.png`(입장), `Final.png`(체력 차오름 후). 검증 후 Play Mode를 종료하고 Editor 일시정지를 해제했습니다.
