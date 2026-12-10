using System.Collections.Generic;
using SB.Core;
using SB.Core.EventBus;
using UnityEngine;
using UnityEngine.Playables;

namespace SB.Scripts.Visual
{
    [DisallowMultipleComponent, DefaultExecutionOrder(300)]
    public sealed class BossBattlePresentation : MonoBehaviour
    {
        [Header("Timeline")]
        [SerializeField] private PlayableDirector director;
        [SerializeField] private PlayableAsset introduction;
        [SerializeField] private Transform enemyOffsetProxy;
        [SerializeField] private Transform playerOffsetProxy;
        [Header("Scene references")]
        [SerializeField] private Transform playerFleetRoot;
        [SerializeField] private Transform enemyFleetRoot;
        [SerializeField] private Transform enemyFleetDestination;
        [SerializeField] private Camera gameplayCamera;
        [SerializeField] private ParallaxLayerManager parallaxLayers;
        [Header("Arrival and approach pacing")]
        [SerializeField, Min(0f)] private float introBrakeStartsAt = 5.8f;
        [SerializeField, Min(.01f)] private float introBrakeSeconds = .85f;
        [SerializeField, Tooltip("첫 화면부터 아군이 항해 속도에 도달한 상태로 물살과 흔들림을 재생합니다.")]
        private bool startAtCruiseSpeed = true;
        [Header("Reused rush wind")]
        [SerializeField, Tooltip("아군 질주 구간의 기존 바람 강도입니다. 보스 포커스에서는 사라집니다.")]
        private AnimationCurve introWindStrength = new AnimationCurve(new Keyframe(0f, .7f), new Keyframe(.25f, .9f),
            new Keyframe(4.6f, 1f), new Keyframe(4.95f, 0f), new Keyframe(6.3f, 0f),
            new Keyframe(7.3f, .7f), new Keyframe(8.65f, .7f), new Keyframe(9.5f, 0f), new Keyframe(9.75f, 0f));
        [SerializeField, Min(.01f), Tooltip("기존 질주 바람의 이동 속도 배율입니다.")]
        private float introWindSpeedRatio = 1.3f;
        [SerializeField, Min(1f), Tooltip("질주 바람이 강한 구간의 바다 이동 속도 배율입니다.")]
        private float introTravelSpeedMultiplier = 2.2f;
        [SerializeField, Tooltip("질주 속도 곡선입니다. 바람의 표시/숨김과 별개로 바다 속도를 유지합니다. 1은 최대 질주 속도입니다.")]
        private AnimationCurve introTravelStrength = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(4.6f, 1f),
            new Keyframe(5f, .444444f), new Keyframe(9.75f, .444444f));
        [Header("Boss focus and player approach")]
        [SerializeField, Tooltip("보스 도착 위치를 수평 중앙에 비추는 비율입니다. 1은 보스 도착 구도, 0은 원래 전투 구도입니다.")]
        private AnimationCurve bossFocusWeight = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(.35f, 0f),
            new Keyframe(1.45f, 1f), new Keyframe(3.45f, 1f), new Keyframe(4.45f, 0f), new Keyframe(6.9f, 0f));
        [SerializeField, Tooltip("아군을 비추는 비율입니다. 1일 때 아군의 전진을 따라가고 0으로 낮아지며 전투 구도로 돌아옵니다.")]
        private AnimationCurve playerFocusWeight = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(.35f, 1f),
            new Keyframe(1.45f, 0f), new Keyframe(3.45f, 0f), new Keyframe(4.45f, 1f), new Keyframe(5.6f, 1f),
            new Keyframe(6.65f, 0f), new Keyframe(6.9f, 0f));
        [SerializeField] private float playerFocusOffsetX;
        [SerializeField, Tooltip("보스 옆을 가로질러 훑는 수평 카메라 경로입니다. 월드 단위입니다.")]
        private AnimationCurve bossFocusDrift = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(1f, .8f),
            new Keyframe(1.65f, .55f), new Keyframe(2.3f, .1f), new Keyframe(3.05f, -.4f),
            new Keyframe(3.65f, -.75f), new Keyframe(4.45f, 0f), new Keyframe(6.9f, 0f));
        [SerializeField, Tooltip("보스를 훑으며 낮아졌다가 올라오는 수직 카메라 경로입니다. UI에는 적용하지 않습니다.")]
        private AnimationCurve bossFocusLift = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(1.2f, -.1f),
            new Keyframe(1.9f, -.18f), new Keyframe(2.5f, -.04f), new Keyframe(3.1f, .1f),
            new Keyframe(3.7f, .06f), new Keyframe(4.3f, 0f), new Keyframe(6.9f, 0f));
        [SerializeField, Min(.01f), Tooltip("입장 카메라 위치와 확대가 목표 경로를 따라가는 완충 시간입니다. 포격 반동은 별도로 적용합니다.")]
        private float cameraFollowSmoothSeconds = .14f;
        [SerializeField] private AnimationCurve enemyArrivalStrength = new AnimationCurve(new Keyframe(0f, 0f),
            new Keyframe(.35f, 0f), new Keyframe(.8f, 1f), new Keyframe(1.3f, 1f), new Keyframe(1.95f, 0f), new Keyframe(6.9f, 0f));
        [SerializeField, Min(0f)] private float approachStartsAt;
        [SerializeField, Min(.01f)] private float approachAccelerationSeconds = .65f;
        [Header("Boss threat beat (presentation only)")]
        [SerializeField, Min(0f)] private float threatStartsAt = 2.15f;
        [SerializeField, Min(.01f)] private float threatPoseSeconds = .65f;
        [SerializeField, Min(0f)] private float threatMuzzleDelay = .17f;
        [SerializeField, Min(1)] private int threatShotCount = 3;
        [SerializeField, Min(.1f), Tooltip("보스 위협 포격의 발사 간격입니다.")]
        private float threatShotInterval = .32f;
        [SerializeField, Tooltip("보스 포커스 중에만 적용하는 카메라 크기 배율입니다. 1은 일반 구도이며 전투 전에 복원합니다.")]
        private AnimationCurve bossCloseupScale = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 1f),
            new Keyframe(1.65f, .82f), new Keyframe(2.15f, .7f), new Keyframe(2.5f, .64f),
            new Keyframe(3.05f, .68f), new Keyframe(3.7f, .9f), new Keyframe(4.25f, 1f), new Keyframe(6.9f, 1f));
        [SerializeField, Tooltip("위협 포격 순간의 짧은 수평 카메라 반동입니다. 월드 단위이며 UI에는 적용하지 않습니다.")]
        private AnimationCurve threatCameraRecoil = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(2.32f, 0f),
            new Keyframe(2.35f, .09f), new Keyframe(2.43f, -.035f), new Keyframe(2.55f, .012f), new Keyframe(2.68f, 0f), new Keyframe(6.9f, 0f));
        [Header("Loot presentation only — independent of cargo amounts")]
        [SerializeField] private SpriteRenderer cratePrefab;
        [SerializeField] private Transform lootRoot;
        [SerializeField] private Material lootCrateMaterial;
        [SerializeField] private Sprite lootContactSprite;
        [SerializeField] private Material lootContactMaterial;
        [SerializeField, Range(.1f, .6f)] private float crateSubmergedFraction = .35f;
        [SerializeField, Min(.05f)] private float crateSettleSeconds = .3f;
        [SerializeField] private Color crateWaterTint = new Color(.2f, .52f, .57f, .55f);
        [SerializeField, Range(7, 10)] private int minimumCrates = 7;
        [SerializeField, Range(7, 10)] private int maximumCrates = 10;
        [SerializeField, Min(.05f)] private float crateWorldWidth = .55f;
        [SerializeField, Min(.1f)] private float scatterSeconds = .95f;
        [SerializeField, Min(.1f)] private float scatterWidth = 2.3f;
        [SerializeField, Min(.1f), Tooltip("상자가 수면에서 위아래로 퍼지는 반경입니다. 가로 한 줄로 착수하지 않게 합니다.")]
        private float scatterDepth = .65f;
        [SerializeField, Tooltip("상자마다 다른 비행 시간 배율입니다. Scatter Seconds에 곱합니다.")]
        private Vector2 crateFlightTimeRange = new Vector2(.8f, 1.15f);
        [SerializeField] private Vector2 arcHeightRange = new Vector2(1.7f, 2.8f);
        [SerializeField, Min(0f)] private float crateStaggerSeconds = .035f;
        [SerializeField, Min(0f), Tooltip("마지막 상자가 수면에 떨어진 뒤 보여주는 시간입니다. 적재는 기존 운송 루프에서 진행합니다.")]
        private float lootHoldSeconds = .6f;
        [SerializeField, Min(.1f)] private float wreckSinkSeconds = 1.4f;

        private enum Presentation { None, Introduction, Victory }
        private bool krakenIntroduction;
        private float krakenIntroductionAge;
        private sealed class LootCrate
        {
            public SpriteRenderer Renderer, Contact;
            public float HeightWorld, WaterY;
            public MaterialPropertyBlock Surface;
            public Vector3 Start, Landing;
            public float Height, Spin, RestRotation, Delay, Duration;
        }
        private readonly List<LootCrate> crates = new List<LootCrate>();
        private readonly List<SpriteRenderer> wreckSprites = new List<SpriteRenderer>();
        private readonly List<Color> wreckColors = new List<Color>();
        private readonly System.Random cosmeticRandom = new System.Random();
        private BattleSpawnData battle;
        private Enemy boss;
        private int bossGeneration;
        private Presentation mode;
        private Transform wreck;
        private Vector3 wreckOrigin, lootOrigin;
        private Vector3 playerOrigin, enemyOrigin, enemyCombatOrigin;
        private Vector3 cameraOrigin, backgroundOrigin;
        private Quaternion cameraRotation;
        private CameraImpactShake cameraShake;
        private bool hasCameraPose, shakeWasEnabled;
        private bool lootCaptured;
        private float lootElapsed, victoryRemainingSeconds;
        private float cameraSize, savedThreatAttackSpeed;
        private Vector3 smoothedCameraPosition, cameraFollowVelocity;
        private float smoothedCameraSize, cameraSizeVelocity;
        private bool cameraMotionInitialized;
        private EntityAnimator threatAnimator;
        private SB.Scripts.AttackCompo.ArcProjectileAttackCompo threatGuns;
        private SB.Scripts.Projectiles.ShipMuzzleEffect threatMuzzle;
        private Transform threatMuzzleSource;
        private int threatPoseIndex, threatShotsFired;
        private readonly List<(SB.Scripts.Projectiles.ShipMuzzleEffect Effect, Transform Source)> threatMuzzles = new();
        private bool canShowThreat, threatStarted, threatPoseActive, threatMuzzlePlayed, hasThreatSpeedParameter;

        public bool IsPlaying => mode != Presentation.None;
        public event System.Action<Enemy> BossChanged;
        public Enemy CurrentBoss => boss != null && boss.SpawnGeneration == bossGeneration && !boss.IsDead ? boss : null;
        public bool IsIntroductionPlaying => mode == Presentation.Introduction;
        public float IntroBossFocusWeight => IsIntroductionPlaying && krakenIntroduction
            ? Mathf.Clamp01(krakenIntroductionAge / .3f) : IsIntroductionPlaying && director != null
            ? Mathf.Clamp01(bossFocusWeight.Evaluate((float)director.time)) : 0f;
        public float IntroWindStrength => IsIntroductionPlaying && director != null
            ? Mathf.Clamp01(introWindStrength.Evaluate((float)director.time)) : 0f;
        public float IntroWindSpeedRatio => introWindSpeedRatio * (director != null
            ? Mathf.Clamp01(introTravelStrength.Evaluate((float)director.time)) : 1f);
        public bool IsVictoryPlaying => mode == Presentation.Victory;
        public bool VictoryCompleted { get; private set; }
        public int VisualCrateCount => crates.Count;
        public bool IsConfigured => isActiveAndEnabled && director != null && introduction != null &&
            enemyOffsetProxy != null && playerOffsetProxy != null &&
            playerFleetRoot != null && enemyFleetRoot != null && enemyFleetDestination != null && gameplayCamera != null &&
            cratePrefab != null && cratePrefab.sprite != null && lootRoot != null;

        private void OnEnable() => Bus<EnemyWillDespawnEvent>.OnEvent += OnEnemyDefeated;
        private void OnDisable()
        {
            Bus<EnemyWillDespawnEvent>.OnEvent -= OnEnemyDefeated;
            Cancel();
        }

        public bool TryPlayIntroduction(BattleSpawnData spawnedBattle, Enemy focus)
        {
            Cancel();
            if (!IsConfigured || focus == null) return false;
            battle = spawnedBattle;
            boss = focus;
            bossGeneration = focus.SpawnGeneration;
            CacheBossThreat();
            BossChanged?.Invoke(boss);
            playerOrigin = playerFleetRoot.position;
            enemyOrigin = enemyFleetRoot.position;
            enemyCombatOrigin = new Vector3(enemyFleetDestination.position.x, enemyOrigin.y, enemyOrigin.z);
            CaptureCamera();
            mode = Presentation.Introduction;
            SetMoving(battle.MainShip, true);
            foreach (Ship ship in battle.EscortShips) SetMoving(ship, true);
            foreach (Enemy enemy in battle.EnemySpawnData.Enemies) SetMoving(enemy, true);
            Bus<StartEncounterSequence>.Raise(new StartEncounterSequence());
            if (focus is SB.Scripts.Boss.Kraken.KrakenPartEnemy)
            {
                // Submerged parts emerge in place instead of sailing in like a ship fleet.
                krakenIntroduction = true;
                krakenIntroductionAge = 0f;
                enemyFleetRoot.position = enemyCombatOrigin;
                parallaxLayers?.SetTravelStrength(0f);
                return true;
            }
            Play(introduction);
            ApplyFleet();
            return true;
        }

        public bool TryPlayVictory()
        {
            if (!IsConfigured || boss == null || boss.SpawnGeneration != bossGeneration) return false;
            VictoryCompleted = false;
            if (!lootCaptured) CaptureLoot(boss);
            float lastLandingAt = 0f;
            foreach (LootCrate crate in crates) lastLandingAt = Mathf.Max(lastLandingAt, crate.Delay + crate.Duration);
            victoryRemainingSeconds = Mathf.Max(0f, lastLandingAt - lootElapsed) + lootHoldSeconds;
            mode = Presentation.Victory;
            return true;
        }

        private void Play(PlayableAsset timeline)
        {
            director.Stop();
            enemyOffsetProxy.localPosition = playerOffsetProxy.localPosition = Vector3.zero;
            director.playableAsset = timeline;
            director.playOnAwake = false;
            director.timeUpdateMode = DirectorUpdateMode.GameTime;
            director.extrapolationMode = DirectorWrapMode.Hold;
            director.time = 0d;
            director.Evaluate();
            director.Play();
        }

        private void LateUpdate()
        {
            if (lootCaptured && !VictoryCompleted)
            {
                lootElapsed += Time.deltaTime;
                UpdateLoot();
            }
            if (!IsPlaying) return;
            if (krakenIntroduction && mode == Presentation.Introduction)
            {
                krakenIntroductionAge += Time.deltaTime;
                if (krakenIntroductionAge >= 2.3f) CompletePresentation();
                return;
            }
            if (mode == Presentation.Victory)
            {
                victoryRemainingSeconds -= Time.deltaTime;
                if (victoryRemainingSeconds <= 0f) CompletePresentation();
                return;
            }
            if (director == null) { Cancel(); return; }
            ApplyFleet();
            if (director.time >= director.duration - .0001d) CompletePresentation();
        }

        private void ApplyFleet()
        {
            if (mode == Presentation.Introduction)
            {
                enemyFleetRoot.position = enemyCombatOrigin + enemyOffsetProxy.localPosition;
                playerFleetRoot.position = playerOrigin + playerOffsetProxy.localPosition;
                float time = (float)director.time;
                ApplyBossThreat(time);
                if (boss != null && boss.SpawnGeneration == bossGeneration && gameplayCamera != null)
                {
                    Vector3 position = cameraOrigin;
                    float bossWeight = Mathf.Clamp01(bossFocusWeight.Evaluate(time));
                    float playerWeight = Mathf.Clamp01(playerFocusWeight.Evaluate(time));
                    float restWeight = Mathf.Max(0f, 1f - bossWeight - playerWeight);
                    float totalWeight = Mathf.Max(1f, restWeight + bossWeight + playerWeight);
                    float bossFocusX = boss.transform.position.x - enemyOffsetProxy.localPosition.x;
                    position.x = (cameraOrigin.x * restWeight +
                        (bossFocusX + bossFocusDrift.Evaluate(time)) * bossWeight +
                        (playerFleetRoot.position.x + playerFocusOffsetX) * playerWeight) / totalWeight;
                    float targetSize = cameraSize;
                    if (gameplayCamera.orthographic)
                    {
                        float closeup = Mathf.Lerp(1f, Mathf.Clamp(bossCloseupScale.Evaluate(time), .5f, 1f), bossWeight);
                        Vector3 anchor = new Vector3(bossFocusX, boss.transform.position.y, cameraOrigin.z);
                        position = Vector3.Lerp(anchor, position, closeup);
                        targetSize = cameraSize * closeup;
                    }
                    position.y += bossFocusLift.Evaluate(time) * bossWeight;
                    if (!cameraMotionInitialized)
                    {
                        smoothedCameraPosition = position;
                        smoothedCameraSize = targetSize;
                        cameraMotionInitialized = true;
                    }
                    else if (Time.deltaTime > 0f)
                    {
                        smoothedCameraPosition = Vector3.SmoothDamp(smoothedCameraPosition, position, ref cameraFollowVelocity,
                            cameraFollowSmoothSeconds, Mathf.Infinity, Time.deltaTime);
                        smoothedCameraSize = Mathf.SmoothDamp(smoothedCameraSize, targetSize, ref cameraSizeVelocity,
                            cameraFollowSmoothSeconds, Mathf.Infinity, Time.deltaTime);
                    }
                    position = smoothedCameraPosition;
                    for (int i = 0; i < threatShotsFired; i++)
                        position.x += threatCameraRecoil.Evaluate(time - i * threatShotInterval);
                    if (gameplayCamera.orthographic) gameplayCamera.orthographicSize = smoothedCameraSize;
                    gameplayCamera.transform.SetPositionAndRotation(position, cameraRotation);
                    if (parallaxLayers != null)
                        parallaxLayers.transform.position = backgroundOrigin + Vector3.right * (position.x - cameraOrigin.x);
                }
                float strength = (startAtCruiseSpeed ? 1f : Mathf.SmoothStep(0f, 1f, (time - approachStartsAt) / Mathf.Max(.01f, approachAccelerationSeconds))) *
                    (1f - Mathf.SmoothStep(0f, 1f, (time - introBrakeStartsAt) / Mathf.Max(.01f, introBrakeSeconds)));
                float enemyStrength = Mathf.Clamp01(enemyArrivalStrength.Evaluate(time));
                float travelSpeed = strength * Mathf.Clamp01(introTravelStrength.Evaluate(time)) * introTravelSpeedMultiplier;
                parallaxLayers?.SetTravelSpeedMultiplier(Mathf.Max(travelSpeed, enemyStrength));
                ApplySailing(battle.MainShip, strength);
                foreach (Ship ship in battle.EscortShips) ApplySailing(ship, strength);
                foreach (Enemy enemy in battle.EnemySpawnData.Enemies) ApplySailing(enemy, enemyStrength);
            }
        }

        private void CompletePresentation()
        {
            bool wasIntroduction = mode == Presentation.Introduction;
            krakenIntroduction = false;
            VictoryCompleted = mode == Presentation.Victory;
            mode = Presentation.None;
            ClearBossThreat();
            director.Stop();
            if (wasIntroduction)
            {
                playerFleetRoot.position = playerOrigin;
                enemyFleetRoot.position = enemyCombatOrigin;
                RestoreCamera();
                SetMoving(battle.MainShip, false);
                foreach (Ship ship in battle.EscortShips) SetMoving(ship, false);
                foreach (Enemy enemy in battle.EnemySpawnData.Enemies) SetMoving(enemy, false);
                parallaxLayers?.SetTravelStrength(0f);
            }
            if (wasIntroduction)
            {
                Bus<StopEncounterSequence>.Raise(new StopEncounterSequence());
                Bus<BattleStartEvent>.Raise(new BattleStartEvent(battle));
            }
        }

        private void OnEnemyDefeated(EnemyWillDespawnEvent evt)
        {
            if (boss == null || evt.Enemy != boss || boss.SpawnGeneration != bossGeneration || lootCaptured) return;
            BossChanged?.Invoke(null);
            CaptureLoot(boss);
        }

        private void CaptureLoot(Enemy defeated)
        {
            lootCaptured = true;
            lootElapsed = 0f;
            wreckOrigin = defeated.transform.position;
            wreck = new GameObject("BossWreckPresentation").transform;
            wreck.SetParent(lootRoot, false);
            wreck.position = wreckOrigin;
            var sourceAnimator = defeated.GetCompo<EntityAnimator>()?.RuntimeAnimator;
            SpriteRenderer[] renderers = sourceAnimator != null
                ? sourceAnimator.GetComponentsInChildren<SpriteRenderer>() : defeated.GetComponentsInChildren<SpriteRenderer>();
            if (defeated is SB.Scripts.Boss.Kraken.KrakenPartEnemy)
                renderers = System.Array.Empty<SpriteRenderer>(); // The boss already played its own sinking motion.
            Bounds bounds = new Bounds(wreckOrigin, Vector3.zero);
            bool hasBounds = false;
            foreach (SpriteRenderer source in renderers)
            {
                if (!source.enabled || source.sprite == null || !source.gameObject.activeInHierarchy) continue;
                if (!hasBounds) { bounds = source.bounds; hasBounds = true; } else bounds.Encapsulate(source.bounds);
                var copy = new GameObject(source.name + "_Wreck").AddComponent<SpriteRenderer>();
                copy.transform.SetParent(wreck, false);
                copy.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
                copy.transform.localScale = source.transform.lossyScale;
                copy.sprite = source.sprite;
                copy.sharedMaterial = source.sharedMaterial;
                var properties = new MaterialPropertyBlock();
                source.GetPropertyBlock(properties);
                copy.SetPropertyBlock(properties);
                copy.color = source.color;
                copy.flipX = source.flipX;
                copy.flipY = source.flipY;
                copy.sortingLayerID = source.sortingLayerID;
                copy.sortingOrder = source.sortingOrder;
                wreckSprites.Add(copy);
                wreckColors.Add(source.color);
            }
            lootOrigin = hasBounds ? new Vector3(bounds.center.x, bounds.min.y + bounds.size.y * .3f, wreckOrigin.z)
                : wreckOrigin + Vector3.up * .5f;
            int min = Mathf.Clamp(Mathf.Min(minimumCrates, maximumCrates), 7, 10);
            int max = Mathf.Clamp(Mathf.Max(minimumCrates, maximumCrates), min, 10);
            int count = cosmeticRandom.Next(min, max + 1);
            for (int i = 0; i < count; i++)
            {
                SpriteRenderer crate = Instantiate(cratePrefab, lootRoot);
                crate.name = "BossLoot_" + (i + 1);
                crate.maskInteraction = SpriteMaskInteraction.None;
                if (lootCrateMaterial != null) crate.sharedMaterial = lootCrateMaterial;
                crate.enabled = false;
                float scale = crateWorldWidth * Mathf.Lerp(.9f, 1.1f, Random01()) / Mathf.Max(.01f, crate.sprite.bounds.size.x);
                crate.transform.localScale = new Vector3(scale, scale, 1f);
                crate.transform.position = lootOrigin;
                crate.sortingOrder = Mathf.Max(crate.sortingOrder, 30 + i);
                float angle = (i + Random01()) * Mathf.PI * 2f / count;
                float radius = Mathf.Sqrt(Mathf.Lerp(.1f, 1f, Random01()));
                SpriteRenderer contact = null;
                if (lootContactSprite != null && lootContactMaterial != null)
                {
                    contact = new GameObject("BossLootContact_" + (i + 1)).AddComponent<SpriteRenderer>();
                    contact.transform.SetParent(lootRoot, false);
                    contact.sprite = lootContactSprite;
                    contact.sharedMaterial = lootContactMaterial;
                    contact.sortingLayerID = crate.sortingLayerID;
                    contact.sortingOrder = crate.sortingOrder - 1;
                    contact.enabled = false;
                }
                crates.Add(new LootCrate { Renderer = crate, Contact = contact,
                    HeightWorld = crate.sprite.bounds.size.y * Mathf.Abs(crate.transform.lossyScale.y), Surface = new MaterialPropertyBlock(),
                    Start = lootOrigin + new Vector3((Random01() - .5f) * .25f, Random01() * .1f, 0f),
                    Landing = lootOrigin + new Vector3(Mathf.Cos(angle) * radius * scatterWidth,
                        -.55f + Mathf.Sin(angle) * radius * scatterDepth, 0f),
                    Height = Mathf.Lerp(arcHeightRange.x, arcHeightRange.y, Random01()),
                    Spin = Mathf.Lerp(-100f, 100f, Random01()), RestRotation = Mathf.Lerp(-10f, 10f, Random01()),
                    Delay = i == 0 ? 0f : Random01() * (count - 1) * crateStaggerSeconds,
                    Duration = scatterSeconds * Mathf.Max(.1f, Mathf.Lerp(crateFlightTimeRange.x, crateFlightTimeRange.y, Random01())) });
            }
        }

        private void UpdateLoot()
        {
            if (wreck != null)
            {
                float sink = Mathf.Clamp01(lootElapsed / Mathf.Max(.1f, wreckSinkSeconds));
                wreck.position = wreckOrigin + Vector3.down * (.8f * sink);
                wreck.localRotation = Quaternion.Euler(0f, 0f, -9f * sink);
                for (int i = 0; i < wreckSprites.Count; i++)
                {
                    Color color = Color.Lerp(Color.white, wreckColors[i], Mathf.Clamp01(lootElapsed / .12f));
                    color.a = wreckColors[i].a * (1f - sink);
                    wreckSprites[i].color = color;
                }
            }
            for (int i = 0; i < crates.Count; i++)
            {
                LootCrate crate = crates[i];
                if (crate.Renderer == null) continue;
                crate.Renderer.enabled = lootElapsed >= crate.Delay;
                float flight = Mathf.Clamp01((lootElapsed - crate.Delay) / Mathf.Max(.1f, crate.Duration));
                float spread = 1f - (1f - flight) * (1f - flight);
                Vector3 position = new Vector3(Mathf.Lerp(crate.Start.x, crate.Landing.x, spread),
                    Mathf.Lerp(crate.Start.y, crate.Landing.y, flight), crate.Start.z) + Vector3.up * (4f * crate.Height * flight * (1f - flight));
                float rotation = crate.Spin * Mathf.Sin(flight * Mathf.PI) + crate.RestRotation * flight;
                float landedSeconds = Mathf.Max(0f, lootElapsed - crate.Delay - crate.Duration);
                float settle = Mathf.SmoothStep(0f, 1f, landedSeconds / Mathf.Max(.05f, crateSettleSeconds));
                crate.WaterY = crate.Landing.y + crate.HeightWorld * (crateSubmergedFraction - .5f);
                if (flight >= 1f)
                    position.y -= crate.HeightWorld * .2f * settle;
                crate.Renderer.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 0f, rotation));
                if (lootCrateMaterial != null)
                {
                    Transform body = crate.Renderer.transform;
                    crate.Surface.SetFloat("_SurfaceSubmersion", flight > .5f ? 1f : 0f);
                    crate.Surface.SetVector("_SurfacePlane", new Vector4(body.TransformVector(Vector3.right).y,
                        body.TransformVector(Vector3.up).y, body.position.y - crate.WaterY, 0f));
                    crate.Surface.SetVector("_SurfaceParams", new Vector4(.045f, .012f, .003f, 0f));
                    crate.Surface.SetColor("_SurfaceTint", crateWaterTint);
                    crate.Renderer.SetPropertyBlock(crate.Surface);
                }
                Color crateColor = Color.white;
                crateColor.a = 1f - Mathf.SmoothStep(0f, 1f, (landedSeconds - .35f) / .65f);
                crate.Renderer.color = crateColor;
                if (crate.Contact != null)
                {
                    crate.Contact.enabled = flight >= 1f && landedSeconds < .65f;
                    crate.Contact.transform.position = new Vector3(crate.Landing.x, crate.WaterY, crate.Landing.z);
                    float ripple = Mathf.Clamp01(landedSeconds / .65f);
                    float width = crateWorldWidth * Mathf.Lerp(1f, 1.6f, ripple);
                    crate.Contact.transform.localScale = new Vector3(width / lootContactSprite.bounds.size.x,
                        crate.HeightWorld * .18f / lootContactSprite.bounds.size.y, 1f);
                    crate.Contact.color = new Color(1f, 1f, 1f, (1f - ripple) * .65f);
                }
            }
        }

        private float Random01() => (float)cosmeticRandom.NextDouble();

        private void CacheBossThreat()
        {
            threatAnimator = boss.GetCompo<EntityAnimator>();
            threatGuns = boss.GetCompo<SB.Scripts.AttackCompo.Base_ShipAttackCompo>() as SB.Scripts.AttackCompo.ArcProjectileAttackCompo;
            if (threatAnimator?.RuntimeAnimator == null || threatGuns == null) return;
            foreach (AnimatorControllerParameter parameter in threatAnimator.RuntimeAnimator.parameters)
            {
                canShowThreat |= parameter.name == "ATTACK" && parameter.type == AnimatorControllerParameterType.Bool;
                hasThreatSpeedParameter |= parameter.name == "AttackSpeedMultiplier" && parameter.type == AnimatorControllerParameterType.Float;
            }
            if (hasThreatSpeedParameter) savedThreatAttackSpeed = threatAnimator.RuntimeAnimator.GetFloat("AttackSpeedMultiplier");
        }

        private void ApplyBossThreat(float time)
        {
            if (!canShowThreat || boss == null || boss.SpawnGeneration != bossGeneration || boss.IsDead) return;
            if (!threatStarted && time >= threatStartsAt)
            {
                threatStarted = true;
                if (time >= threatStartsAt + threatPoseSeconds + (threatShotCount - 1) * threatShotInterval) return;
                boss.ChangeState(ShipStateType.Idle);
                if (hasThreatSpeedParameter) threatAnimator.SetParam("AttackSpeedMultiplier", 1f);
                threatAnimator.SetParam("ATTACK", true);
                threatPoseActive = true;
            }
            if (!threatPoseActive) return;
            int poseIndex = Mathf.Min(threatShotCount - 1, Mathf.FloorToInt((time - threatStartsAt) / threatShotInterval));
            if (poseIndex > threatPoseIndex)
            {
                threatPoseIndex = poseIndex;
                Animator animator = threatAnimator.RuntimeAnimator;
                animator.Play(animator.GetCurrentAnimatorStateInfo(0).fullPathHash, 0, 0f);
            }
            while (threatShotsFired < threatShotCount && time >= threatStartsAt + threatMuzzleDelay + threatShotsFired * threatShotInterval)
            {
                threatShotsFired++;
                threatMuzzlePlayed = true;
                threatMuzzle = threatGuns.PlayPresentationMuzzle(Vector3.left, out threatMuzzleSource);
                if (threatMuzzle != null) threatMuzzles.Add((threatMuzzle, threatMuzzleSource));
            }
            if (time >= threatStartsAt + threatPoseSeconds + (threatShotCount - 1) * threatShotInterval) ClearThreatPose();
        }

        private void ClearThreatPose()
        {
            if (threatPoseActive && threatAnimator != null && boss != null && boss.SpawnGeneration == bossGeneration)
            {
                threatAnimator.SetParam("ATTACK", false);
                if (hasThreatSpeedParameter) threatAnimator.SetParam("AttackSpeedMultiplier", savedThreatAttackSpeed);
            }
            threatPoseActive = false;
        }

        private void ClearBossThreat()
        {
            ClearThreatPose();
            foreach (var muzzle in threatMuzzles)
                if (muzzle.Effect != null && muzzle.Source != null) muzzle.Effect.StopAt(muzzle.Source);
            threatMuzzles.Clear();
            threatPoseIndex = threatShotsFired = 0;
            threatMuzzle = null;
            threatMuzzleSource = null;
            threatAnimator = null;
            threatGuns = null;
            canShowThreat = threatStarted = threatMuzzlePlayed = hasThreatSpeedParameter = false;
        }

        private void CaptureCamera()
        {
            cameraShake = gameplayCamera.GetComponent<CameraImpactShake>();
            shakeWasEnabled = cameraShake != null && cameraShake.enabled;
            if (shakeWasEnabled) cameraShake.enabled = false;
            cameraOrigin = gameplayCamera.transform.position;
            cameraSize = gameplayCamera.orthographicSize;
            cameraFollowVelocity = Vector3.zero;
            cameraSizeVelocity = 0f;
            cameraMotionInitialized = false;
            cameraRotation = gameplayCamera.transform.rotation;
            backgroundOrigin = parallaxLayers != null ? parallaxLayers.transform.position : Vector3.zero;
            hasCameraPose = true;
        }

        private void RestoreCamera()
        {
            cameraFollowVelocity = Vector3.zero;
            cameraSizeVelocity = 0f;
            cameraMotionInitialized = false;
            if (!hasCameraPose) return;
            if (gameplayCamera != null)
            {
                gameplayCamera.transform.SetPositionAndRotation(cameraOrigin, cameraRotation);
                gameplayCamera.orthographicSize = cameraSize;
            }
            if (parallaxLayers != null) parallaxLayers.transform.position = backgroundOrigin;
            if (cameraShake != null) cameraShake.enabled = shakeWasEnabled;
            hasCameraPose = false;
        }

        private static void SetMoving(Ship ship, bool moving)
        {
            if (ship == null || ship.IsDead) return;
            if (moving) ship.SetSailingPresentation(1f); else ship.ClearSailingPresentation();
            ship.ChangeState(moving ? ShipStateType.Move : ShipStateType.Idle);
        }

        private void ApplySailing(Ship ship, float strength)
        {
            if (ship == null || ship.IsDead) return;
            if (parallaxLayers != null) ship.SetSailingPresentation(strength, parallaxLayers.SeaTravelSpeed, parallaxLayers.SeaCruiseSpeed);
            else ship.SetSailingPresentation(strength);
        }

        public void Cancel()
        {
            krakenIntroduction = false;
            BossChanged?.Invoke(null);
            ClearBossThreat();
            bool wasIntroduction = mode == Presentation.Introduction;
            if (director != null) director.Stop();
            if (wasIntroduction)
            {
                if (playerFleetRoot != null) playerFleetRoot.position = playerOrigin;
                if (enemyFleetRoot != null) enemyFleetRoot.position = enemyOrigin;
                SetMoving(battle.MainShip, false);
                foreach (Ship ship in battle.EscortShips) SetMoving(ship, false);
                if (battle.EnemySpawnData.Enemies != null) foreach (Enemy enemy in battle.EnemySpawnData.Enemies) SetMoving(enemy, false);
                parallaxLayers?.SetTravelStrength(0f);
                Bus<StopEncounterSequence>.Raise(new StopEncounterSequence());
            }
            mode = Presentation.None;
            RestoreCamera();
            if (wreck != null) { wreck.gameObject.SetActive(false); Destroy(wreck.gameObject); }
            wreck = null;
            foreach (LootCrate crate in crates)
            {
                if (crate.Contact != null) { crate.Contact.gameObject.SetActive(false); Destroy(crate.Contact.gameObject); }
                if (crate.Renderer != null) { crate.Renderer.gameObject.SetActive(false); Destroy(crate.Renderer.gameObject); }
            }
            crates.Clear(); wreckSprites.Clear(); wreckColors.Clear();
            lootCaptured = false;
            VictoryCompleted = false;
            boss = null;
            battle = default;
        }

    }
}
