# 인게임 에셋 제작용 스프라이트 참고 경로

새 함선·해양 크리쳐·투사체·전투 이펙트를 제작하거나 시안을 요청할 때, 아래 기존 스프라이트를 먼저 열어 실제 게임의 형태와 묘사 수준을 확인한다. 경로는 프로젝트 루트 기준이다.

## 기본 확인 기준

- 이름이나 콘셉트만 보고 스타일을 추정하지 말고, 경로의 이미지를 직접 열어 확인한다.
- 새 에셋의 실루엣, 화면 내 크기, 외곽선 굵기, 색상 대비, 음영 단계와 세부 묘사량을 대상 역할이 비슷한 기존 에셋에 맞춘다.
- 함선은 선체 높이와 폭, 돛·돛대·깃발의 비율, 목재·금속 색감과 장식 크기를 기존 플레이어 함선에 맞춘다. 장착물은 함선보다 과하게 크거나 복잡하게 만들지 않는다.
- 해양 크리쳐는 기본·준비·공격 상태 스프라이트가 있으면 세트를 함께 확인한다. 포즈 간 캔버스·피벗·접합부와 실루엣이 튀지 않는지 비교한다.
- `_Unloaded`는 적재물 또는 장착물이 빠진 변형이다. 기본형과 혼동하지 말고 필요한 상태에 맞춰 참고한다.
- 애니메이션 시트와 이펙트는 정지 이미지뿐 아니라 프레임 흐름과 실제 전투 화면에서의 가독성도 확인한다.

## 플레이어 함선

기본 함선 스타일과 공통 비율을 확인할 때 우선 참고한다.

| 스프라이트 | 참고할 요소 |
| --- | --- |
| `Assets/SB/Art/Sprites/Ships/HarpoonRaider.png` | 습격선의 돛 문양, 작살 장치, 목재 선체와 금속 장식 |
| `Assets/SB/Art/Sprites/Ships/NetShip.png` | 그물 장치의 크기와 선체 위 무기 배치 |
| `Assets/SB/Art/Sprites/Ships/IroncladDefender.png` | 방어형 선체, 철판과 방패 문양 |
| `Assets/SB/Art/Sprites/Ships/LanternDefender.png` | 등불 방어선의 장치 배치와 색감 |
| `Assets/SB/Art/Sprites/Ships/HealingSupportShip.png` | 지원 역할 상징과 선체 위 큰 장비의 표현 |
| `Assets/SB/Art/Sprites/Ships/SmokeSupportShip.png` | 연막 지원 장비와 함선 실루엣 |
| `Assets/SB/Art/Sprites/Ships/InterceptorShip.png` | 요격선의 전투 장비와 선체 비율 |
| `Assets/SB/Art/Sprites/Ships/CrusherShip.png` | 충각 장치와 공격형 선체 형태 |
| `Assets/SB/Art/Sprites/Ships/ClarinetShip.png` | 악단 함선의 악기 무기와 장식 표현 |
| `Assets/SB/Art/Sprites/Ships/ViolinShip.png` | 악단 함선의 돛·악기 장식과 색상 구성 |
| `Assets/SB/Art/Sprites/Ships/TransportShip.png` | 수송선의 적재 구조와 선체 비율 |

적재/미적재 변형이 있는 함선은 두 파일을 나란히 확인한다.

- `Assets/SB/Art/Sprites/Ships/HarpoonRaider_Unloaded.png`
- `Assets/SB/Art/Sprites/Ships/NetShip_Unloaded.png`
- `Assets/SB/Art/Sprites/Ships/CrusherShip_Unloaded.png`

적 함선의 변형과 같은 세계관 내 표현은 다음 경로를 확인한다.

- 폴더: `Assets/SB/Art/Sprites/Ships/Enemies/`
- 대표 파일: `EnemyCrusherShip.png`, `EnemyGunship.png`, `EnemyHarpoonRaider.png`, `EnemyHealingSupportShip.png`, `EnemyIroncladDefender.png`, `EnemySmokeSupportShip.png`

## 해양 크리쳐

기존 해양 크리쳐의 실루엣, 표정, 질감과 상태별 포즈를 확인한다.

- 폴더: `Assets/SB/Art/Sprites/SeaCreatures/`
- 해적 테마 기본형: `PirateUrchinRetracted.png`, `PirateCannonfish.png`, `PirateMarlin.png`, `PiratePuffer.png`, `PirateSailfish.png`
- 유령 바다 크리쳐: `GhostAnglerfish.png`, `GhostBombJellyfish.png`, `GhostCormorant.png`, `GhostHammerhead.png`
- 대형 크리쳐: `ReefbackLeviathan_V4.png`, `ReefGlider_V4.png`
- 날치 상태·부속 스프라이트: `Assets/SB/Art/Sprites/SeaCreatures/FlyingFish/`

준비·공격·눈 감김 등 상태별 파일은 같은 폴더에서 이름이 대응되는 스프라이트를 함께 확인한다. 예: `GhostAnglerfishReady.png`, `GhostAnglerfishStrike.png`.

## 투사체와 전투 이펙트

- 투사체 폴더: `Assets/SB/Art/Sprites/Projectiles/`
- 관련 투사체 예시: `Cannonball.png`, `RaiderHarpoon.png`, `HealingCapsule.png`, `EnemyHealingCapsule.png`, `SmokeBomb.png`, `CrusherStake.png`
- 이펙트 폴더: `Assets/SB/Art/Sprites/Effects/`
- 연막 입자 시트: `Assets/SB/Art/Effects/SmokeSupport/PixelSmokePuffs.png`
- 함선과 수면 접점 예시: `ShipWaterContactQuad.png`, `ShipWaterWake_Right.png`

투사체는 발사 주체와 탄환 크기·방향·색상 대비가 어울리는지 확인한다. 이펙트 제작 시에는 별도 기준 문서 [`Attack_VFX_Guide.md`](Attack_VFX_Guide.md)의 판정과 대상 외형 확인 항목도 따른다.

## 애니메이션 참고

- 함선 애니메이션: `Assets/SB/Art/Sprites/Ships/Animations/`
- 함선 발사 시트: `Assets/SB/Art/Sprites/Ships/Animation/`
- Unity에서 연결된 함선 상태 클립: `Assets/SB/Animations/Ships/`
- 크라켄 리소스: `Assets/SB/Art/Sprites/Kraken/`

움직임이 있는 에셋은 해당 폴더의 상태별 프레임을 함께 확인하고, 기준 포즈·피벗·접합점과 프레임 간 크기 변화를 유지한다.

## 감염 주사기 발사 함선

확정 시안은 **흰색 돛, 검은색 습격선 갈고리 문양, 두꺼운 주사기 발사 장치**를 사용한다. 에셋을 제작할 때는 부위별로 아래 파일을 확인한다. 경로는 프로젝트 루트 기준이다.

| 부위 | 참고 스프라이트 | 비교할 요소 |
| --- | --- | --- |
| 돛·선체 | `Assets/SB/Art/Sprites/Ships/HarpoonRaider.png` | 아군 습격선의 돛 곡선, 선체 높이, 목재 명암 |
| 갈고리 문양 | `Assets/SB/Art/Sprites/Ships/Enemies/RoleEmblems/PlayerHarpoonHook.png` | 갈고리 실루엣과 내부 여백. 새 시안에서는 흰 돛 위에 검은색으로 표현 |
| 발사 장치 배치 | `Assets/SB/Art/Sprites/Ships/NetShip.png` | 갑판에 얹힌 장치의 높이와 돛을 가리는 면적 |
| 장치 외곽·받침 | `Assets/SB/Art/Sprites/Ships/IroncladDefender.png` | 두꺼운 금속 파츠의 모서리와 명암 단계 |
| 초록 액체 | `Assets/SB/Art/Sprites/Ships/HealingSupportShip.png` | 액체 색이 목재와 금속 사이에서 읽히는 정도 |

최종 인게임 크기에서 흰 돛 위의 갈고리, 선체 위의 발사 장치, 장치 내부의 초록 액체가 각각 구분되는지 기존 함선 옆에서 비교한다.
