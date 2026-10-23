using System;
using System.Collections.Generic;
using UnityEngine;

namespace SB.Scripts.Bounty
{
    [DisallowMultipleComponent]
    public sealed class BountyNightEnvironment : MonoBehaviour
    {
        [SerializeField] private GameObject farmingBackground;
        [SerializeField] private GameObject pursuitBackground;
        [SerializeField] private ParallaxLayer[] pursuitLayers = Array.Empty<ParallaxLayer>();
        [Header("Ship lighting")]
        [SerializeField, Tooltip("밤 해역에서 선체·돛에 곱할 주변광입니다. RGB만 적용하며 체력바·포구 섬광에는 적용하지 않습니다.")]
        private Color shipNightTint = new Color(.55f, .67f, .85f, 1f);
        [Header("Pursuit water")]
        [SerializeField] private Material nightWakeMaterial;
        [SerializeField] private Material nightWaterContactMaterial;
        [SerializeField] private Color wakeTint = new Color(.48f, .60f, .70f, .65f);
        [SerializeField, Min(.01f)] private float wakeMotionMultiplier = 2.8f;
        [SerializeField] private SpriteRenderer[] seaRenderers = Array.Empty<SpriteRenderer>();
        [SerializeField, Min(0f), Tooltip("추적 중 해면이 뒤로 흐르는 초당 월드 거리입니다.")]
        private float seaFlowSpeed = 8f;
        [SerializeField, Min(.01f)] private float accelerationSeconds = .45f;
        [Header("Pursuit formation motion")]
        [SerializeField, Min(0f), Tooltip("적 후열의 그림을 화면 안으로 당기는 거리입니다. 전투 슬롯은 이동하지 않습니다.")]
        private float enemyPresentationInset = .35f;
        [SerializeField, Min(1f), Tooltip("따라붙었다가 벌어지는 연출의 한 주기입니다. 초 단위입니다.")]
        private float catchupCycleSeconds = 8f;
        [SerializeField, Min(0f)] private float playerSurgeDistance = .08f;
        [SerializeField, Min(0f)] private float enemySurgeDistance = .32f;
        [SerializeField, Min(1f), Tooltip("추적 중 선미 포말이 뒤로 흐르는 거리 배율입니다.")]
        private float trailingFoamDistanceMultiplier = 1.65f;
        [Header("Main pirate escape burst")]
        [SerializeField, Min(0f)] private float firstBurstDelaySeconds = 4.5f;
        [SerializeField, Tooltip("다음 도주 가속까지의 간격 범위입니다. 전투 난수와 별도로 사용합니다.")]
        private Vector2 burstIntervalSeconds = new Vector2(8f, 12f);
        [SerializeField, Min(.01f)] private float burstAdvanceSeconds = .85f;
        [SerializeField, Min(.01f)] private float burstRecoverSeconds = 1.7f;
        [SerializeField, Min(0f)] private float responseDelaySeconds = .4f;
        [SerializeField, Min(0f), Tooltip("메인 해적선의 그림이 순간적으로 앞서 나가는 거리입니다.")]
        private float burstDistance = .45f;
        [SerializeField, Min(0f)] private float playerBurstLagDistance = .04f;
        [SerializeField, Min(1f)] private float mainBurstSpeedMultiplier = 1.45f;
        [SerializeField, Min(1f)] private float responseSeaSpeedMultiplier = 1.15f;
        private static readonly int EnvironmentTintId = Shader.PropertyToID("_EnvironmentTint");
        private static readonly int TravelOffsetId = Shader.PropertyToID("_TravelOffset");
        private readonly List<ShipLightingState> shipLighting = new List<ShipLightingState>();
        private readonly List<RendererMaterialState> waterContacts = new List<RendererMaterialState>();
        private readonly List<ShipWakeEffect> waterWakes = new List<ShipWakeEffect>();
        private readonly List<SailingWake> sailingWakeBursts = new List<SailingWake>();
        private readonly List<SailingShip> sailingBuoyancies = new List<SailingShip>();
        private readonly List<Projectiles.ShipProjectileAnchorCompo> sailingAnchors = new List<Projectiles.ShipProjectileAnchorCompo>();
        private MaterialPropertyBlock lightingProperties;
        private MaterialPropertyBlock seaProperties;
        private float seaDistance;
        private float currentFlowSpeed;
        private bool isScrolling;
        private bool farmingWasActive;
        private float sailingMotionTime;
        private readonly System.Random burstRandom = new System.Random();
        private Ship mainPirate;
        private bool isChasing;
        private bool burstActive;
        private float burstElapsed;
        private float burstCooldown;
        private float escapeBurstStrength;
        private float responseBurstStrength;
        public bool IsActive { get; private set; }

        private struct SailingShip
        {
            public ShipBuoyancy Buoyancy;
            public Ship Owner;
            public bool IsEnemy;
            public bool IsRearColumn;
        }

        private struct SailingWake
        {
            public ShipWakeEffect Effect;
            public Ship Owner;
        }

        public void BeginChase(Ship target)
        {
            mainPirate = target;
            isChasing = target != null;
            burstActive = false;
            escapeBurstStrength = responseBurstStrength = burstElapsed = 0f;
            burstCooldown = Mathf.Max(0f, firstBurstDelaySeconds);
        }

        public void StopChase()
        {
            isChasing = false;
            burstActive = false;
        }

        private struct ShipLightingState
        {
            public SpriteRenderer Renderer;
            public Color OriginalTint;
        }

        private struct RendererMaterialState
        {
            public SpriteRenderer Renderer;
            public Material OriginalMaterial;
        }

        public void ApplyShipLighting(Ship ship)
        {
            if (!IsActive || ship == null) return;
            if (lightingProperties == null) lightingProperties = new MaterialPropertyBlock();
            foreach (SpriteRenderer renderer in ship.GetComponentsInChildren<SpriteRenderer>(true))
            {
                Material material = renderer.sharedMaterial;
                if (material != null && material.shader.name == "Fleet/Ship Water Contact" && nightWaterContactMaterial != null)
                {
                    waterContacts.Add(new RendererMaterialState { Renderer = renderer, OriginalMaterial = material });
                    renderer.sharedMaterial = nightWaterContactMaterial;
                }
                if (material == null || !material.HasProperty(EnvironmentTintId)) continue;
                renderer.GetPropertyBlock(lightingProperties);
                Color original = lightingProperties.HasColor(EnvironmentTintId)
                    ? lightingProperties.GetColor(EnvironmentTintId) : material.GetColor(EnvironmentTintId);
                shipLighting.Add(new ShipLightingState { Renderer = renderer, OriginalTint = original });
                lightingProperties.SetColor(EnvironmentTintId, original * shipNightTint);
                renderer.SetPropertyBlock(lightingProperties);
            }
            foreach (ShipWakeEffect wake in ship.GetComponentsInChildren<ShipWakeEffect>(true))
            {
                wake.SetWaterPresentation(nightWakeMaterial, wakeTint, wakeMotionMultiplier, trailingFoamDistanceMultiplier);
                waterWakes.Add(wake);
                sailingWakeBursts.Add(new SailingWake { Effect = wake, Owner = ship });
            }
            foreach (ShipBuoyancy buoyancy in ship.GetComponentsInChildren<ShipBuoyancy>(true))
            {
                buoyancy.SetSailingSpeedOverride(currentFlowSpeed);
                sailingBuoyancies.Add(new SailingShip { Buoyancy = buoyancy, Owner = ship,
                    IsEnemy = ship.myShipData.ShipType == ShipType.Enemy,
                    IsRearColumn = ship.myShipData.SpawnSlot.x == StageEnemyLayout.ColumnCount - 1 });
            }
            var anchors = ship.GetCompo<Projectiles.ShipProjectileAnchorCompo>();
            if (anchors != null)
            {
                anchors.SetSailingPresentationTracking(true);
                sailingAnchors.Add(anchors);
            }
        }

        public void RestoreShipLighting()
        {
            foreach (ShipLightingState state in shipLighting)
            {
                if (state.Renderer == null) continue;
                // Read the current block so other effects retain their own shader values.
                state.Renderer.GetPropertyBlock(lightingProperties);
                lightingProperties.SetColor(EnvironmentTintId, state.OriginalTint);
                state.Renderer.SetPropertyBlock(lightingProperties);
            }
            shipLighting.Clear();
            foreach (RendererMaterialState state in waterContacts)
                if (state.Renderer != null) state.Renderer.sharedMaterial = state.OriginalMaterial;
            waterContacts.Clear();
            foreach (ShipWakeEffect wake in waterWakes)
                if (wake != null) wake.ResetWaterPresentation();
            waterWakes.Clear();
            sailingWakeBursts.Clear();
            foreach (SailingShip entry in sailingBuoyancies)
                if (entry.Buoyancy != null) entry.Buoyancy.ClearSailingSpeedOverride();
            sailingBuoyancies.Clear();
            foreach (Projectiles.ShipProjectileAnchorCompo anchors in sailingAnchors)
                if (anchors != null) anchors.SetSailingPresentationTracking(false);
            sailingAnchors.Clear();
            StopChase();
            mainPirate = null;
            escapeBurstStrength = responseBurstStrength = burstElapsed = burstCooldown = 0f;
        }

        public void Enter()
        {
            if (IsActive) return;
            farmingWasActive = farmingBackground.activeSelf;
            farmingBackground.SetActive(false);
            pursuitBackground.SetActive(true);
            IsActive = true;
            seaDistance = currentFlowSpeed = 0f;
            sailingMotionTime = 0f;
            SetScrolling(true);
        }

        public void SetScrolling(bool scrolling)
        {
            isScrolling = scrolling;
            foreach (ParallaxLayer layer in pursuitLayers)
                if (layer != null) { if (scrolling) layer.StartScroll(); else layer.StopScroll(); }
        }

        private void Update()
        {
            if (!IsActive) return;
            UpdateEscapeBurst(Time.deltaTime);
            float targetFlowSpeed = isScrolling
                ? seaFlowSpeed * Mathf.Lerp(1f, responseSeaSpeedMultiplier, responseBurstStrength) : 0f;
            currentFlowSpeed = Mathf.MoveTowards(currentFlowSpeed, targetFlowSpeed,
                seaFlowSpeed * Mathf.Max(1f, responseSeaSpeedMultiplier) * Time.deltaTime / Mathf.Max(.01f, accelerationSeconds));
            seaDistance += currentFlowSpeed * Time.deltaTime;
            SetSeaDistance(seaDistance);
            float strength = seaFlowSpeed > 0f ? Mathf.Clamp01(currentFlowSpeed / seaFlowSpeed) : 0f;
            sailingMotionTime += Time.deltaTime * strength;
            float surge = (.5f - .5f * Mathf.Cos(sailingMotionTime * Mathf.PI * 2f / Mathf.Max(1f, catchupCycleSeconds))) * strength;
            foreach (SailingShip entry in sailingBuoyancies)
            {
                if (entry.Buoyancy == null) continue;
                bool usesEscapeBurst = UsesEscapeBurst(entry.Owner);
                entry.Buoyancy.SetSailingSpeedOverride(currentFlowSpeed *
                    (usesEscapeBurst ? Mathf.Lerp(1f, mainBurstSpeedMultiplier, escapeBurstStrength) : 1f));
                float offset = entry.IsEnemy
                    ? -(entry.IsRearColumn ? enemyPresentationInset : 0f) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(sailingMotionTime / Mathf.Max(.01f, accelerationSeconds))) + enemySurgeDistance * surge
                    : -playerSurgeDistance * surge - playerBurstLagDistance * escapeBurstStrength;
                if (usesEscapeBurst) offset += burstDistance * escapeBurstStrength;
                entry.Buoyancy.SetSailingOffset(offset);
            }
            foreach (SailingWake entry in sailingWakeBursts)
                if (entry.Effect != null)
                    entry.Effect.SetSailingBurst(UsesEscapeBurst(entry.Owner) ? escapeBurstStrength
                        : entry.Owner != null && entry.Owner.myShipData.ShipType != ShipType.Enemy ? responseBurstStrength : 0f);
        }

        private bool UsesEscapeBurst(Ship ship)
        {
            if (ship == null || mainPirate == null) return false;
            if (ship == mainPirate) return true;
            // The escort ahead in the same lane keeps its gap, so the flagship cannot run into it.
            return ship.myShipData.ShipType == ShipType.Enemy &&
                ship.myShipData.SpawnSlot.y == mainPirate.myShipData.SpawnSlot.y &&
                ship.myShipData.SpawnSlot.x > mainPirate.myShipData.SpawnSlot.x;
        }

        private void UpdateEscapeBurst(float deltaTime)
        {
            if (isChasing && (mainPirate == null || mainPirate.IsDead)) StopChase();
            if (!isChasing || !isScrolling)
            {
                escapeBurstStrength = Mathf.MoveTowards(escapeBurstStrength, 0f, deltaTime / Mathf.Max(.01f, burstRecoverSeconds));
                responseBurstStrength = Mathf.MoveTowards(responseBurstStrength, 0f, deltaTime / Mathf.Max(.01f, burstRecoverSeconds));
                return;
            }
            if (!burstActive)
            {
                burstCooldown -= deltaTime;
                if (burstCooldown > 0f) return;
                burstActive = true;
                burstElapsed = 0f;
            }
            burstElapsed += deltaTime;
            escapeBurstStrength = EvaluateBurst(burstElapsed);
            responseBurstStrength = EvaluateBurst(burstElapsed - Mathf.Max(0f, responseDelaySeconds));
            float duration = Mathf.Max(.01f, burstAdvanceSeconds) + Mathf.Max(.01f, burstRecoverSeconds);
            if (burstElapsed < duration + Mathf.Max(0f, responseDelaySeconds)) return;
            burstActive = false;
            escapeBurstStrength = responseBurstStrength = 0f;
            float minimum = Mathf.Max(.01f, burstIntervalSeconds.x);
            float maximum = Mathf.Max(minimum, burstIntervalSeconds.y);
            burstCooldown = Mathf.Lerp(minimum, maximum, (float)burstRandom.NextDouble());
        }

        private float EvaluateBurst(float elapsed)
        {
            if (elapsed <= 0f) return 0f;
            float advance = Mathf.Max(.01f, burstAdvanceSeconds);
            return elapsed < advance
                ? Mathf.SmoothStep(0f, 1f, elapsed / advance)
                : Mathf.SmoothStep(1f, 0f, Mathf.Clamp01((elapsed - advance) / Mathf.Max(.01f, burstRecoverSeconds)));
        }

        private void SetSeaDistance(float distance)
        {
            if (seaProperties == null) seaProperties = new MaterialPropertyBlock();
            foreach (SpriteRenderer renderer in seaRenderers)
            {
                if (renderer == null) continue;
                renderer.GetPropertyBlock(seaProperties);
                seaProperties.SetFloat(TravelOffsetId, distance);
                renderer.SetPropertyBlock(seaProperties);
            }
        }

        public void Leave()
        {
            RestoreShipLighting();
            if (!IsActive) return;
            SetScrolling(false);
            SetSeaDistance(0f);
            if (pursuitBackground != null) pursuitBackground.SetActive(false);
            if (farmingBackground != null) farmingBackground.SetActive(farmingWasActive);
            IsActive = false;
        }

        private void OnDisable() => Leave();
    }
}
