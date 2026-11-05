# 플레이어 레벨과 콘텐츠 강화

2026-10-26 구현. 일반 해적·크리쳐·보스·현상금 추적의 적 처치로 경험치를 얻고 레벨마다 스탯 포인트 1개를 받습니다. 포인트는 현재 현상금 추적의 최고 속도와 가속력에만 사용합니다. 공격력·사격 속도 등 공통 강화는 기존 재화를 사용합니다.

## 경험치 설정

`Assets/SB/SO/Reward/Chapter*_RewardTable.asset`의 `Enemy Rewards`에서 각 `Reward Type` 아래 `Experience`와 기존 재화 범위를 함께 설정합니다. 경험치는 고정 지급이며 재화 추첨 결과가 0이어도 지급합니다. 초기 시험값은 네 보상표 모두 Normal=10, Special=25, Boss=100입니다. 최종 밸런스 확정값은 아닙니다.

적 프리팹의 `EnemyRewardDropCompo.Reward Type`이 보상표 항목을 선택합니다. 기존 `hasDropped`로 같은 생애에 한 번만 지급하고 풀 재활성화 때 초기화합니다. 일반 함선/크리쳐의 기존 컴포넌트를 사용하며, 누락돼 있던 추적전 전용 5종에도 Editor 경로로 추가했습니다. 메인 해적선은 Boss, 나머지 4종은 Normal입니다. 추적전 함선의 `Drop Currency`는 꺼 기존 완료 다이아 보상을 유지하면서 처치 경험치만 지급합니다. 일반/크리쳐의 재화 지급은 기존처럼 켜져 있습니다.

보상표 선택은 기존 RewardManager의 현재 Chapter/Route 규칙을 그대로 사용합니다. 추적전 처치도 출발한 해역의 보상표를 따릅니다. 씬 `Currency/RewardManager`의 `Player Progression`은 명시적 참조입니다.

## 레벨 진행 범위

씬 `PlayerProgressionManager`의 `PlayerProgressionManager` 컴포넌트:

- `First Level Experience`: 1→2 필요량. 초기 시험값 100.
- `Experience Growth Rate`: 레벨당 필요량 배율. 초기 시험값 1.2. 필요량은 `ceil(첫 필요량 × 배율^(현재 레벨−1))`입니다. float 표현 오차로 120이 121이 되지 않도록 배율은 소수 여섯 자리로 정규화합니다.
- `Level / Experience / Available Points`: 초기 레벨·진행 경험치·미사용 포인트.
- `Pursuit Speed Points / Pursuit Acceleration Points`: 각 추격 능력에 투자한 포인트 수.
- 레벨·경험치·포인트·추격 투자 내역은 현재 실행 중에만 유지하며 앱 재시작 후에는 씬 초기값으로 돌아갑니다. `PlayerProgressionManager`는 PlayerPrefs를 읽거나 쓰지 않습니다.

경험치는 여러 레벨을 한 번에 올릴 수 있고 초과분은 다음 레벨에 남습니다. 레벨·경험치·남은 포인트·투자 내역은 실행 중에만 유지됩니다. 포인트 소비 시 일반 재화를 차감하지 않습니다. 기존 PlayerPrefs에 남아 있을 수 있는 이전 버전의 레벨 데이터는 읽지 않습니다. 다른 강화/함대/재화의 저장 동작은 이 변경 범위와 별개입니다.

## 강화와 UI 연결

- `ShipUpgradeManager.Player Progression`: 콘텐츠 강화의 포인트 소비와 시작 시 투자 복원. 콘텐츠 강화는 1회당 1포인트이며 비용 성장률을 사용하지 않습니다. 실제 능력 증가량과 증가량 배율은 기존 `Upgrade Growth Datas.Increase Value / Increase Growth Rate`에서 조절합니다.
- `UpgradeToolkitPanel.Player Progression`: 콘텐츠 탭의 보유 포인트, 1포인트 비용, 부족 상태와 구매 가능 여부를 갱신합니다.
- `InGameScreen`의 새 `PlayerProgressionToolkitHud`: 기존 UIDocument와 레벨 매니저를 명시적으로 연결했습니다. 재화바 아래 48~88 UI px에 레벨·경험치 바·현재/필요 경험치를 표시합니다. 별도의 레벨업/포인트 획득 안내 문구는 후속 요청으로 UXML에서 제거했습니다.
- 레벨 바 색상·간격은 `UpgradePixel.uss`의 `player-level-bar / experience-*`에서 조절합니다. 기존 차콜·크림·저채도 초록 팔레트를 사용합니다.
- 경험치 진행은 채워지는 일반 막대 대신 작은 함선이 가는 픽셀 항로를 이동하는 방식입니다. 전용 `Experience-Ship.png`는 새로 그린 32×20 픽셀 돛단배이며 기존 전투 함선 스프라이트를 사용하지 않습니다. 원본은 `Artifacts/UI/UpgradePixel/Experience-Ship.svg`입니다. 이동 중 짧은 물살이 켜지고 경험치 획득 시 0.4초 동안 새 위치로 이동합니다. 레벨업 때는 끝까지 도착해 0.08초 머문 뒤 새 항로의 남은 경험치 위치로 출발합니다. 연속 경험치 수신은 최신 목적지를 갱신하고, 화면 비활성화 시 진행 중 연출을 취소합니다. 두 시간은 HUD Inspector의 `Voyage Presentation`에서 조절합니다. Point/무압축/밉맵 없음이며 재화바 아래 40 UI px 행 높이를 유지합니다.
- 겹침 방지를 위해 보스/추적 HUD 시작 위치를 104 UI px, 함대 편성 상단을 96 UI px로 조정했습니다. 하단 메뉴와 전투 카메라는 기존 배치입니다.

## 확인

`AgentScripts/VerifyPlayerProgression.cs`는 Edit Mode에서 임시 객체로 실행합니다. 경험치 경계, 여러 레벨 획득, 포인트 부족, 두 추격 능력 강화, 공통 강화의 골드 소비, 처치 중복 방지와 풀 재활성화, 재화 없는 경험치 지급, 네 보상표의 모든 종류를 확인합니다. 결과는 `Artifacts/QA/PlayerProgression/Checks.txt`입니다.

27개 확인을 통과했습니다. 실제 크리쳐 자동 전투에서 Lv.3 경험치 140/144 → Lv.7 경험치 266/299, 남은 포인트 4로 진행되는 것을 확인했습니다. 당시에는 저장도 확인했으나, 2026-10-27 결정으로 레벨 저장/불러오기를 제거했습니다. 일반 함선/크리쳐 프리팹 13종의 기존 재화 드랍 설정 유지, 추적전 5종의 경험치 지급 설정을 확인했습니다. `Assets/Artifacts/UI/PlayerProgression/Combat-Level-Hud.png`와 `Fleet-Level-Hud.png`는 실제 Game 뷰 캡처입니다. 컴파일 실패·새 USS 경고 없음, 기존 `MerchantLedger needs an icon.` 오류는 별개입니다. 새 Inspector 참조와 보상표·추적 프리팹 연결은 SampleScene 및 에셋에 저장했습니다. 실기기 터치/다른 종횡비는 이번 확인 범위에 포함하지 않습니다.

기존 `AgentScripts/VerifyPursuitUpgradeUi.cs`도 콘텐츠 구역 요소 구조와 포인트 비용·상태 기준으로 갱신했습니다. 이 UI 입력 검증 전체는 이번에 재실행하지 않았으며, 위 27개 동작 확인과 실제 Game 뷰로 검증했습니다.

함선 항로 후속 확인: 실제 UI에서 0%/50%/100% 위치가 항로 안에 들어오고, 표시 전용 60%→100% 도착→다음 항로 20% 연출을 프레임으로 확인했습니다. `Artifacts/QA/ExperienceShip/VoyageSamples.tsv`에 1.0 도착과 다음 항로 0.2 정지가 기록돼 있습니다. 미리보기는 HUD 표시만 조작하고 실제 경험치·포인트는 바꾸지 않았습니다. 종료 후 실제 진행률로 복원했습니다. 움직임 예시는 `Artifacts/UI/ExperienceShip/Voyage-Preview.gif`입니다.

후속 디자인: `레벨 업! +1 포인트` 안내 요소를 제거했습니다. 함선 아래 경험치 채움은 높이 10 UI px의 파란 바다 띠로 표시합니다. 어두운 파랑 바탕, 중간 파랑 채움, 밝은 수면선과 하단 그늘로 구성하며 배의 항로 이동과 같은 진행률을 사용합니다. 스타일은 UpgradePixel.uss의 experience-route/fill/wake, 요소 제거는 InGameScreen.uxml입니다. 새 Inspector 연결이나 성장 수치 변경은 없습니다. 실제 화면 `Assets/Artifacts/UI/ExperienceShip/Sea-Bar.png`에서 확인했습니다.

최신 후속: 파란 경험치 영역은 작은 하단 띠에서 레벨 행 전체(전체 화면 폭 × 40 UI px)로 확장했습니다. 레벨/경험치 숫자는 그 위에 겹쳐 표시하고 가는 어두운 외곽선을 사용합니다. 배 항로와 채움도 같은 전체 폭을 사용해 배가 경험치 끝을 따라 움직입니다. 행 높이와 재화바 위치는 유지합니다. InGameScreen.uxml / UpgradePixel.uss 변경, 실제 화면 `Assets/Artifacts/UI/ExperienceShip/Full-Row-Sea.png` 확인.

두께 후속 조절: 전체 행 높이를 40→34→28 UI px로 줄였습니다. 배 아이콘은 48×28 UI px, 중심 오프셋 -24px입니다. 전체 폭 경험치 채움과 레벨/경험치 글자 크기는 유지합니다. 현재 적용 색상은 위 바다 팔레트이며, 가독성을 높이는 짙은 남색 바탕·밝은 청록 채움은 제안 단계입니다.
