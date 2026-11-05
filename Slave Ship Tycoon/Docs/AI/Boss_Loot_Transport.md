# 보스 조우 → 전리품 → 운송 (2026-10-28)

## 현재 확정 동작

- 첫 화면부터 빠르게 달리는 아군을 **3초** 보여줍니다. 3~4.3초에 카메라가 보스로 넘어가며, 전환 뒤인 **4.6초까지 아군 속도 1.8·바다 속도 5.72·바람 강도 1을 유지**합니다. 전환 시간은 아군 오프닝 3초에 포함하지 않습니다.
- 보스 포커스는 좌우 훑기·작은 상하 곡선·연속 확대와 0.14초 관성을 사용합니다. 보스 공격 외형은 5초부터, 포구 3연발은 5.17/5.49/5.81초입니다. 기존 ATTACK 애니메이션과 실제 포구 위치의 ShipMuzzleFlash를 재사용하며 실제 탄·피해·쿨타임·보상 처리는 하지 않습니다.
- 보스 포격 후 **6.05~7.15초에 양쪽 함대가 함께 보이는 전투 구도로 복귀**합니다. 아군은 6~6.2초 속도 0.8→2.2로 가속하고 6.9초까지 빠르게 접근합니다. 6.9~7.4초 짧게 감속한 뒤 **7.5초에 전투를 시작**합니다. 두 번째 아군 포커스나 질주 바람 재점화 없이 곧바로 교전합니다.
- 바람 표시 강도와 실제 바다 속도를 분리했습니다. Intro Wind Strength는 바람의 농도/표시, Intro Travel Strength는 속도를 제어합니다. 바람을 감추거나 다시 보여줄 때 바다 속도가 출렁이지 않습니다. 바람의 이동 속도도 같은 항해 속도 곡선을 따릅니다.
- 재화·경험치·스킬·강화·하단 메뉴는 유지합니다. 전체 화면 가림막과 추가 WARNING은 사용하지 않습니다. 일반 해적 WARNING/운송 DEPARTURE는 유지합니다.
- 보스 포커스 중에만 카메라 크기를 최대 0.64배까지 줄입니다. 아군 전환 때 원래 시야로 돌아오며 종료·취소 시 위치·회전·배율·완충 속도와 CameraImpactShake 활성 상태를 복원합니다. 일반 전투/낮·밤 카메라 기본값은 변경하지 않습니다.

## 전리품과 운송

- 2026-10-29 최신 연결은 **페이드아웃 → 운송 해역 전환 → 페이드인과 기존 운송 진입 UI를 겹쳐 재생 → 적 함대 진입**입니다. 완전히 밝아진 뒤 DEPARTURE가 다시 시작되던 분리 재생을 대체합니다. 페이드는 UI 숨김 대상으로 등록하지 않고 전경에 유지해 알파가 중간에 끊기거나 복원되지 않게 합니다. 검증은 Artifacts/QA/TransportEntryBlend/Result.txt와 UI_InGame_Cargo.md 최신 항목 참고.

- 페이드 후속 확정: 보스 전리품 연출 후 기존 화면을 **0.45초 페이드아웃**하고, 완전히 가려진 순간 운송 챕터로 전환합니다. 이어 기존 **0.2초 유지+1초 페이드인**이 끝난 뒤 DEPARTURE와 적 함대 진입을 순서대로 진행합니다. 아래의 즉시 암전 진입 설명을 대체합니다.
- `EntryFadeToolkit.FadeOut()` / `IsCovered`와 Feedback의 보스→운송 전환 분기를 추가했습니다. Cover Seconds는 Inspector에서 조절합니다. 다른 진입의 기존 Play 동작과 앞서 연결한 운송 연출 대기/참조는 유지합니다. 전환 취소 시 다음 챕터를 중복 진행하지 않으며, 화물 준비 실패 등으로 진입 요청이 오지 않아도 페이드를 복귀시켜 화면이 검게 남지 않게 합니다.
- 실제 전체 흐름 QA: `Artifacts/QA/TransportFadeSequence/Result.txt`. 페이드아웃 알파 0부터 중간값 관측, 챕터 교체 순간 알파 1, 페이드인 중간값 관측 통과. 운송 시작 후 페이드 종료 1.210초, DEPARTURE 종료 3.253초, 함대 이동 시작 3.256초. 겹침/선행 이동 0프레임, 전투 시작 1회, 최종 페이드 숨김 및 Cancel 후 상태/알파/표시 해제 확인. 새 컴파일·게임 오류 없음. 기존 MerchantLedger 오류는 별개입니다. 수정 파일: EntryFadeToolkit.cs / InGameFeedbackToolkit.cs, 추가 수동 연결 없음.

- 2026-10-28 운송 첫 진입 순서: 보스 사망·전리품 연출 → 전체 화면 암전(기존 0.2초 유지+1초 복귀) → 기존 DEPARTURE 운송 진입 연출 → 적 함대 등장 → 전투입니다. 이전에는 DEPARTURE가 암전 오버레이를 숨기고 함대 진입도 뒤에서 진행됐습니다. 이제 `InGameFeedbackToolkit`이 암전 종료를 기다리며, `StageEncounterDirector`는 운송 스폰에서만 진입 UI 완료를 기다린 뒤 이동 시간을 진행합니다. 일반/보스/추적 진입과 운송 후속 구간 타이밍은 유지합니다.
- 연결: Feedback의 Entry Fade → 같은 InGameFeedback의 EntryFadeToolkit, StageEncounterDirector의 Entry Presentation → InGameFeedbackToolkit. SampleScene에 명시 연결했으며 추가 수동 연결은 없습니다.
- 검증: 실제 보스 사망부터 운송 첫 전투까지 재생했습니다. Sell 시작 기준 암전 종료 1.204초, 기존 진입 연출 1.204~3.265초, 함대 이동 시작 3.269초. 암전/진입 연출 겹침 0프레임, 연출 중 함대 선행 이동 0프레임, 운송 전투 시작 1회, 암전 해제·timeScale 1 확인. `Artifacts/QA/TransportEntrySequence/Result.txt` 및 01-black/02-entry/03-arrival.png 참고. 새 컴파일·런타임 오류 없음, 기존 MerchantLedger 아이콘 오류 별도.
- 변경 파일: EntryFadeToolkit.cs, InGameFeedbackToolkit.cs, StageEncounterDirector.cs, StageSpawnManager.cs, SampleScene.unity. 새 조절 수치는 없으며 기존 암전·DEPARTURE·함대 도착 시간을 사용합니다.

- 보스를 토벌해 얻은 물품을 항구까지 운송해 수익을 얻는 설정입니다. 도전 전 화물 선택은 유지합니다. 선택한 화물이 왜 보스에게 있는지는 미정입니다.
- 보스 사망 시 풀 반환 전 EnemyWillDespawnEvent에서 현재 외형을 복사하고 상자 **7~10개**를 위로 뿌립니다. 실제 화물량·중량·보상과 연출 상자 개수는 독립입니다. 기존 단순 침몰(1.4초, 아래 0.8, -9도)을 유지하며 철회한 폭발은 추가하지 않습니다.
- 최신 상자 연출은 **좁은 타원형 범위의 불규칙한 분산**입니다. 각 상자의 출발 위치·방향·높이·비행 시간·지연·착수 각도를 다르게 합니다. 가로 균등 배분/거의 같은 착수 Y 좌표를 제거했습니다. 수평 퍼짐은 감쇠하고, 착수 뒤 작은 부유 동작을 유지합니다.
- 마지막 착수 시각을 각 상자의 Delay+Duration 최댓값으로 계산하고 이후 0.6초 유지합니다. 길어진 개별 비행이 끝나기 전에 다음 장면으로 넘어가지 않습니다.
- 승리 조건은 적 전멸입니다. 보스가 먼저 죽어도 호위선이 남으면 계속 전투합니다. 이후 StageClear → LoopClear → AffterStageClearEvent → 다음 Sell 챕터로 이어집니다. 별도 회수 없이 기존 PrepareTransportCargo/본함 적재 연출을 사용합니다.

## 실제 연결과 Inspector

SampleScene의 BossBattleCinematics > BossBattlePresentation을 StageSpawnManager, GameFlowManager, InGameFeedbackToolkit에 연결했습니다. BountyPursuit > RushWindEffect의 Boss Presentation도 명시적으로 연결해 같은 메시·재질·색감의 우→좌 바람을 재사용합니다. 런타임 검색이나 새 패키지는 없습니다. 남은 수동 연결 없음.

- BossIntroduction.playable: **7.5초**. 아군 이동 -12 → -3.72(4.6초) → -3.2(5초) → -2.4(6초) → -2.1(6.2초) → -0.56(6.9초) → 0(7.4초), 7.5초 전투 시작. 0~5초 이동 키와 첫 3초 질주는 유지합니다.
- Start At Cruise Speed: true. Approach Starts At: 0. Intro Brake Starts At: **6.9 / Seconds: 0.5**.
- Intro Travel Speed Multiplier: 2.2. Intro Travel Strength: 0~4.6초 1, 5~6초 0.444444, 6~6.2초 1로 올라가 마지막 접근 가속을 바다에 반영합니다. 실제 감속은 Intro Brake가 처리합니다.
- Intro Wind Speed Ratio: 2.2(최대). 실제 바람 속도 배율은 Intro Travel Strength를 곱합니다. Intro Wind Strength: 첫 질주/전환 동안 1 유지, 4.6~4.95초 잦아든 뒤 0 유지. 짧은 마지막 접근에서는 질주 바람을 다시 띄우지 않습니다.
- Boss Focus Weight / Player Focus Weight: 함대별 구도 가중치. Boss Focus Weight는 6.05~7.15초 1→0, Player Focus Weight는 4.3초 이후 0입니다. Boss Focus Drift: +0.8 → -0.75 월드 단위. Boss Focus Lift: -0.18 → +0.1. Camera Follow Smooth Seconds: 0.14.
- Threat Starts At: 5 / Pose Seconds: 0.65 / Muzzle Delay: 0.17 / Shot Count: 3 / Shot Interval: 0.32. Threat Camera Recoil 최대 +0.09/-0.035.
- Minimum/Maximum Crates: 7/10. Crate World Width: 0.32. Scatter Width: **1.25**, Scatter Depth: **0.65**(중심 기준 반경).
- Scatter Seconds: 0.95. Crate Flight Time Range: **0.8~1.15배**. Arc Height Range: **1.4~2.3**. Crate Stagger Seconds: 0.035. Loot Hold Seconds: 0.6. Wreck Sink Seconds: 1.4.

배경 끝을 드러내지 않도록 BackgroundRoot를 카메라의 수평 이동량만큼 옮기고 복원합니다. 시간 배율 0에서는 카메라 완충을 계산하지 않습니다. 다음 전투 준비·패배·비활성화·취소 때 위협 공격 외형/포구·보스 복사본·상자를 정리합니다.

## 최신 검증

### 후반 합류 속도 개선 (2026-10-28, 이전 9.75초 설정 대체)

- 사용자 영상 `화면 녹화 중 2026-10-28 230655.mp4`의 후반 접근을 확인했습니다. 마지막 포격 후 느린 접근·긴 감속·도착 뒤 대기로 긴장감이 풀리는 구간을 줄였습니다. 총 길이 9.75→7.5초, 포격 시각 5.17/5.49/5.81초와 첫 3초 질주는 유지합니다.
- 실제 Game 재생 `Artifacts/QA/BossApproach-20261028/Result.csv`: 0.5/2.5초 속도 1.8001/1.8004, 6.5초 속도 2.2004, 6.9초부터 감속해 7.4초 도착. 위협 포격 3발, 전투 시작 1회, 카메라 위치·배율·아군 루트 복원 모두 통과했습니다. 새 런타임 오류는 없고 기존 MerchantLedger 아이콘 오류는 별개입니다.
- 변경은 `BossIntroductionPlayer.anim`, `BossIntroduction.playable`, SampleScene의 위 Inspector 값과 곡선입니다. 런타임 C#·전투 밸런스·새 참조 연결은 변경하지 않았습니다. 수정 전 자산은 `Artifacts/QA/BossApproach-20261028/Before/`에 있습니다. 검증 후 Editor를 원래 정지 상태로 복원했습니다.
- 적용 기록 `ApplyPacing.cs`, 검증 `VerifyPacing.cs`, 후반 연속 캡처 `After/`. 아래의 이전 QA 및 9.75초 기록은 과거 설정 자료입니다.

- CinematicPolishQA.cs / CinematicPolishResult.txt: 실제 Game 화면에서 오프닝·전환·재등장·3연발·사망·착수를 연속 확인했습니다.
- 오프닝/전환 속도 1.79952~1.80046, 재등장 속도 0.79967~0.80035, 재등장 바다 속도 2.54222로 일정했습니다. 전투 시작/클리어 각각 1회, 3연발, 카메라·배율 복원 통과.
- 상자 8개, 착수 범위 가로 1.956 / 세로 0.730, 비행 시간 0.761~1.084초. 마지막 착수 1.108초 뒤 유지 시간을 거쳐 1.727초에 연출 종료했습니다. 전부 착수한 뒤 전환됨을 확인했습니다.
- LootCancelQA.cs / LootCancelResult.txt: 상자 9개가 비행 중인 0.3초에 취소해 상자 0개·활성 전리품 오브젝트 0개·카메라/배율 복원·연출 종료를 확인했습니다.
- 미리보기: Artifacts/QA/BossCinematics/Polished-Intro.gif / Polished-Loot.gif. Settings 적용 기록: OpeningChargeIntro.cs, LootScatterSettings.cs.
- 기존 HandoffCruise/OpeningCharge/CameraFlow/TripleShot 등의 QA/GIF는 이전 버전 기록입니다. 과거 MCP 승인 검토 사용량 제한은 해소됐고 이번 변경은 실제 Scene/Timeline에 저장됐습니다. 이전 도구를 임의로 다시 실행하지 않습니다.
- 새 컴파일/런타임 오류 없음. 기존 MerchantLedger 아이콘 설정 오류와 Play 종료 시 SeaVoyageMotor의 파괴된 Transform 참조 오류는 별도입니다. Chapter 1 외 외형·장기 호위선 잔존 전투·모바일 실기기는 이번 검증 범위 밖입니다.

## 이번 변경 파일

- Assets/SB/Scripts/Visual/BossBattlePresentation.cs: 타원형 분산과 개별 비행 시간/회전, 마지막 착수 대기, 바람 농도와 항해 속도 분리.
- Assets/SB/Content/BossCinematics/Timeline/BossIntroductionPlayer.anim: 재등장 구간 일정 속도와 도착 감속.
- Assets/SB/Animations/Scenes/SampleScene.unity: Intro Travel Strength와 상자 분산 Inspector 값.
- Docs/AI/Game_Playstyle.md / UI_InGame_Cargo.md / 이 문서: 최신 상태/검증.

## 보스 크기/배치 후속 변경
- EnemyCrusherBoss.prefab 루트 localScale은 최신 요청으로 (2,2,2)입니다. 이전 3배 시험에서 2배로 줄였습니다. 런타임 확대 보정은 추가하지 않았습니다.
- Chapter1_Boss.asset의 보스와 encounterFocusSlot을 슬롯 3에서 4로 이동했습니다. 좌표 (1,1), 중열·가운데 행입니다.
- 실제 스폰 scale (2,2,2), SpawnSlot (1,1)을 확인했습니다. LargeBoss.png는 이전 3배 시험 기록입니다.


## 보스 상단 체력바

- 사용자 참고 이미지처럼 전투 화면 상단에 아이콘과 긴 빨간 바로 표시합니다. 자원/경험치바 아래, 우측 보스 버튼과 겹치지 않는 위치입니다. 기존 함선 아래 체력바는 EnemyCrusherBoss.prefab의 ShipHullFeedback.Show Health Bar=false와 하위 HealthBar 비활성화로 숨겼습니다. 다른 일반 함선은 변경하지 않았습니다.
- InGameScreen.uxml/uss의 bossHealthHud/Fill과 BossHealthToolkit.cs를 사용합니다. InGameScreen 오브젝트의 UIDocument·BossBattlePresentation·Boss Portrait를 Inspector에서 명시적으로 연결했습니다.
- BossBattlePresentation.BossChanged와 EntityHealth.OnHealthChanged로 실제 보스 체력을 갱신합니다. 취소·사망·비활성화 시 구독을 해제하고 숨깁니다. Update 검색/새 패키지 없음.
- 표시 조절: InGameScreen.uss의 .boss-health-hud(top 96, left 120, right 190, height 44), .boss-health-track(height 36), 내부 전용 색상 토큰. 캐릭터 이름·중복 수치는 추가하지 않았습니다.
- BossHealthQA.cs / BossHealthResult.txt: 실제 2배 스폰·중열 중앙, HUD 표시, 체력 비율 0.75→fill 75%, 하단 바 숨김, fill이 내부 프레임을 넘지 않음, 사망/취소 시 숨김을 확인했습니다. 재도전에서도 체력/상단 바가 100%로 재연결됐습니다. BossHealth-75.png 캡처는 실제 Game 화면입니다.
- 변경 파일: EnemyCrusherBoss.prefab, InGameScreen.uxml/uss, 새 BossHealthToolkit.cs, BossBattlePresentation.cs의 보스 변경 알림, SampleScene.unity의 HUD 연결. 남은 수동 연결 없음. 기존 MerchantLedger 아이콘 오류는 별도이며 새 컴파일/USS 오류는 없습니다.

- 보스 HP 바 옆 함선 초상 제거. 보스 전용 BossCrusherStake.prefab을 연결하고 원본 CrusherStake 대비 XY 2배(2.2, 2.8, 1)로 설정. 일반 함선 탄은 원본 크기 유지.

- 보스 HP 등장: 아군 오프닝에서는 숨김. IntroBossFocusWeight 0.9 도달 시 빈 바에서 0.65초 동안 빠르게 차오름. 실제 HP 변경 없이 표시만 보간하며 취소/사망 시 정리. BossHealthToolkit > Introduction Fill Seconds로 조절.

- 보스 체력바 등장 연출 기본 차오름 시간을 1.8초로 늦춤(Inspector: BossHealthToolkit > Introduction Fill Seconds).

- 보스 진입: 체력바 프레임은 첫 질주부터 표시하고 보스 포커싱 때 1.8초 충전. BossHealthToolkit 진입 페이드 0.18초 암전/0.4초 복귀. 경험치바 아래부터 lowerPanelBackground 위까지 전투 영역에만 적용, HUD는 앞에 유지. 취소/비활성 시 페이드와 충전 코루틴 정리. Artifacts/QA/BossCinematics/BossEntryFade.txt에서 시작 표시·알파·영역·취소 정리 확인.

- 진입 페이드 변경: 최상위 FeedbackPanelSettings(500)의 InGameFeedback에 전체 화면 오버레이로 이동. 암전 0.8초, 복귀 0.4초. BossHealthToolkit Fade Document 명시 연결.

- 진입 페이드 최종: 시작 즉시 전체 화면 암전(alpha 1), 한 프레임 유지 후 0.8초 동안 밝아짐. 어두워지는 선행 구간 제거.

- 동일한 전체 화면 암전(0.2초 유지 → 1초 복귀)을 현상금 추적 Entering 전환에도 연결. BossHealthToolkit Pursuit 명시 참조, Changed 구독. 추적 복귀 시 진행 중 페이드 정리.

- 운송 해역 SellChapterStartedEvent에도 전체 화면 진입 페이드 연결(암전 0.2초 → 1초 밝아짐). ShipCargoVisualizer의 화물 변경은 애니메이션 없이 즉시 갑판에 배치. 화물 수량·운송 준비·정산 로직 유지.

- 운송 화물 표시 보강: 재사용 본선도 ResetSpawnedPlayerFleet에서 CargoManager를 재바인딩. RefreshCargo는 기존 상자 포함 전체 위치·크기·활성 상태를 다시 맞춤.

- 페이드 중단 후 암전 잔류 보강: 페이드 코루틴이 없는데 오버레이가 남으면 LateUpdate에서 숨김. 유지/복귀 시간은 unscaled 기준으로 진행. Editor 일시정지 중에는 프레임 자체가 멈추므로 연출도 정지.

- 페이드 수명 관리 변경: EntryFadeToolkit을 InGameFeedback UIDocument에 배치, 표시/진행/종료를 한 소유자가 관리. BossHealthToolkit은 진입 요청만 전달하며 체력 해제에서 페이드를 중단하지 않음. 기존 코루틴-null 감시 제거. 최초 실행 중단 트리거는 로그로 확정 불가. QA EntryFadeLifecycle.txt: timeScale=0 종료, 비활성 시 정리, 재활성 후 재생 종료 확인.

## 마지막 접근 구도 폴리싱 (2026-10-28)

- 사용자 영상 20261028-1022-20.3743329.mp4 확인: 남은 거리가 짧은데 아군을 다시 중앙에 추적하고 바람을 재점화해 두 번째 장거리 질주처럼 보이는 문제.
- Scene의 Player Focus Weight는 4.3초 이후 0 유지. Boss Focus Weight는 6.3~7.8초 1→0. 보스 확대 구도에서 원래 양쪽 함대 구도로 한 번만 복귀합니다. 카메라 기본값·이동 클립·전체 9.75초·첫 질주 3초·위협 3연발은 유지합니다.
- Scene의 Intro Wind Strength는 4.95초 이후 0 유지. 실제 접근 속도와 바다 속도 곡선은 유지합니다.
- 최신 적용 스크립트: Artifacts/QA/BossCinematics/NaturalReturnShot.cs. OpeningChargeIntro.cs를 다시 실행하면 이 구도 변경을 덮으므로 이전 설정 자료로 취급합니다.
- 실제 재생 검증: NaturalReturnQA.cs / NaturalReturnResult.txt. 6.1~9.75초 연속 화면 확인, 후반 wind=0, battleStarts=1, cameraRestored=True, sizeRestored=True. 미리보기 NaturalReturn.gif.
- 변경 자산: Assets/SB/Animations/Scenes/SampleScene.unity의 위 3개 Inspector 곡선. 새 런타임 로직이나 외부 연결 없음.

## 상자 착수와 체력바 외형 폴리싱 (2026-10-28)

- BossBattlePresentation: 전리품 상자 폭 0.32→0.55, 개체별 0.9~1.1배. 갑판 적재 프리팹의 X/Y 압축 비율을 계승하지 않고 원본 그림 비율로 표시. 기존 적재 상자 외형은 유지합니다.
- 비행 높이 0.9~1.5, 회전 ±100도, 착수 각도 ±10도. 착수 후 반복 상하 부유를 제거하고 0.3초에 걸쳐 조금 더 잠깁니다. 수면 아래는 기존 Ship Cloth Waterline 셰이더로 잘라내고 경계에 물빛을 적용합니다.
- BossLootCrate.mat / BossLootContact.mat은 전리품 전용입니다. 기존 ShipWaterContactQuad 스프라이트/셰이더를 재사용한 짧은 잔물결을 표시합니다. 사라짐/취소 시 상자와 접촉 렌더러를 함께 정리합니다.
- Inspector: Crate World Width, Crate Submerged Fraction(0.35), Crate Settle Seconds(0.3), Crate Water Tint, Arc Height Range. Loot Crate Material/Contact Sprite/Contact Material은 Scene에 명시 연결했습니다. 수동 연결 없음.
- 상단 보스 HP는 아이콘 없이 기존 Fleet-Frame-idle의 9-slice를 재사용합니다. 좌28/우184/높이40, 안쪽 붉은색은 B94E43, 명암은 기존 UI에 맞춘 따뜻한 저채도 계열입니다. 기존 HUD 폭·하단 UI는 유지합니다.
- 검증: LootWaterQA.cs / LootWaterResult.txt. 상자7개, 마지막 착수 후 전환, 전투시작1/클리어1/위협3발, 카메라·배율 복원, 종료 뒤 상자/접촉 활성 오브젝트0개. 새 컴파일 오류 없음. 미리보기 LootWater.gif, BossHudStyled.png.
- 변경: BossBattlePresentation.cs, InGameScreen.uss, 전용 머티리얼2개, SampleScene.unity. 보상·화물량과 무관하게 상자7~10개 유지.

- 보스바 위치 후속: InGameScreen.uss의 top150/left176/right176/height40으로 중앙 정렬. 아이콘 없음. 실제 검증 BossBattle.png 참고. 운송 HUD 변경은 UI_InGame_Cargo.md 최신 항목.
