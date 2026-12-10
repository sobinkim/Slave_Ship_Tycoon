using System;
using System.Collections.Generic;
using UnityEngine;

namespace SB.Scripts.Bounty
{
    [DisallowMultipleComponent, DefaultExecutionOrder(-60)]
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
        [SerializeField, Min(0f), Tooltip("직접 속도가 없을 때의 해면 속도입니다. 실제 추격 속도를 받을 때에는 배경·물살 배율의 기준 속도로 사용합니다.")]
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
        private static readonly int EnvironmentTintId = Shader.PropertyToID("_EnvironmentTint");
        private static readonly int TravelOffsetId = Shader.PropertyToID("_TravelOffset");
        private readonly List<ShipLightingState> shipLighting = new List<ShipLightingState>();
        private readonly List<RendererMaterialState> waterContacts = new List<RendererMaterialState>();
        private readonly List<ShipWakeEffect> waterWakes = new List<ShipWakeEffect>();
        private readonly List<SailingShip> sailingBuoyancies = new List<SailingShip>();
        private readonly List<Projectiles.ShipProjectileAnchorCompo> sailingAnchors = new List<Projectiles.ShipProjectileAnchorCompo>();
        private MaterialPropertyBlock lightingProperties;
        private MaterialPropertyBlock seaProperties;
        private float seaDistance;
        private float currentFlowSpeed;
        private float currentEnemyFlowSpeed;
        private float playerTravelSpeed;
        private float enemyTravelSpeed;
        private bool hasTravelSpeeds;
        private bool isScrolling;
        private bool farmingWasActive;
        private float sailingMotionTime;
        public bool IsActive { get; private set; }
        internal GameObject PursuitBackground => pursuitBackground;
        internal SpriteRenderer[] SeaRenderers => seaRenderers;

        private struct SailingShip
        {
            public Ship Owner;
            public int SpawnGeneration;
            public ShipBuoyancy Buoyancy;
            public bool IsEnemy;
            public bool IsRearColumn;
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
            }
            foreach (ShipBuoyancy buoyancy in ship.GetComponentsInChildren<ShipBuoyancy>(true))
            {
                bool isEnemy = ship.myShipData.ShipType == ShipType.Enemy;
                buoyancy.SetSailingSpeedOverride(isEnemy ? currentEnemyFlowSpeed : currentFlowSpeed);
                ship.SetSailingSpeed(isEnemy ? currentEnemyFlowSpeed : currentFlowSpeed, seaFlowSpeed);
                sailingBuoyancies.Add(new SailingShip { Owner = ship, SpawnGeneration = ship.SpawnGeneration, Buoyancy = buoyancy,
                    IsEnemy = isEnemy,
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
            ClearTravelSpeeds();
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
            foreach (SailingShip entry in sailingBuoyancies)
                if (entry.Owner != null && entry.Owner.SpawnGeneration == entry.SpawnGeneration)
                {
                    entry.Owner.ClearSailingSpeed();
                    if (entry.Buoyancy != null) entry.Buoyancy.ClearSailingSpeedOverride();
                }
            sailingBuoyancies.Clear();
            foreach (Projectiles.ShipProjectileAnchorCompo anchors in sailingAnchors)
                if (anchors != null) anchors.SetSailingPresentationTracking(false);
            sailingAnchors.Clear();
        }

        public void Enter()
        {
            if (IsActive) return;
            farmingWasActive = farmingBackground.activeSelf;
            farmingBackground.SetActive(false);
            pursuitBackground.SetActive(true);
            IsActive = true;
            seaDistance = currentFlowSpeed = 0f;
            currentEnemyFlowSpeed = 0f;
            sailingMotionTime = 0f;
            SetScrolling(true);
        }

        public void SetScrolling(bool scrolling)
        {
            isScrolling = scrolling;
            foreach (ParallaxLayer layer in pursuitLayers)
                if (layer != null) { if (scrolling) layer.StartScroll(); else layer.StopScroll(); }
        }

        public void SetTravelSpeeds(float playerSpeed, float enemySpeed)
        {
            hasTravelSpeeds = true;
            playerTravelSpeed = Mathf.Max(0f, playerSpeed);
            enemyTravelSpeed = Mathf.Max(0f, enemySpeed);
        }

        public void ClearTravelSpeeds()
        {
            hasTravelSpeeds = false;
            playerTravelSpeed = enemyTravelSpeed = 0f;
        }

        private void Update()
        {
            if (!IsActive) return;
            if (hasTravelSpeeds)
            {
                // Integrate the actual following fleet speed; a burst only moves the enemy relative to it.
                currentFlowSpeed = isScrolling ? playerTravelSpeed : Mathf.MoveTowards(currentFlowSpeed, 0f,
                    Mathf.Max(.01f, playerTravelSpeed) * Time.deltaTime / Mathf.Max(.01f, accelerationSeconds));
                currentEnemyFlowSpeed = isScrolling ? enemyTravelSpeed : Mathf.MoveTowards(currentEnemyFlowSpeed, 0f,
                    Mathf.Max(.01f, enemyTravelSpeed) * Time.deltaTime / Mathf.Max(.01f, accelerationSeconds));
            }
            else
            {
                currentFlowSpeed = Mathf.MoveTowards(currentFlowSpeed, isScrolling ? seaFlowSpeed : 0f,
                    seaFlowSpeed * Time.deltaTime / Mathf.Max(.01f, accelerationSeconds));
                currentEnemyFlowSpeed = currentFlowSpeed;
            }
            seaDistance += currentFlowSpeed * Time.deltaTime;
            SetSeaDistance(seaDistance);
            float travelMultiplier = currentFlowSpeed / Mathf.Max(.01f, seaFlowSpeed);
            foreach (ParallaxLayer layer in pursuitLayers)
                if (layer != null) layer.SetTravelSpeedMultiplier(travelMultiplier);
            float strength = seaFlowSpeed > 0f ? Mathf.Clamp01(currentFlowSpeed / seaFlowSpeed) : 0f;
            sailingMotionTime += Time.deltaTime * strength;
            float surge = hasTravelSpeeds ? 0f
                : (.5f - .5f * Mathf.Cos(sailingMotionTime * Mathf.PI * 2f / Mathf.Max(1f, catchupCycleSeconds))) * strength;
            foreach (SailingShip entry in sailingBuoyancies)
            {
                if (entry.Owner == null || entry.Owner.SpawnGeneration != entry.SpawnGeneration || entry.Buoyancy == null) continue;
                float speed = entry.IsEnemy ? currentEnemyFlowSpeed : currentFlowSpeed;
                entry.Owner.SetSailingSpeed(speed, seaFlowSpeed);
                entry.Buoyancy.SetSailingSpeedOverride(speed);
                entry.Buoyancy.SetSailingOffset(entry.IsEnemy
                    ? -(entry.IsRearColumn ? enemyPresentationInset : 0f) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(sailingMotionTime / Mathf.Max(.01f, accelerationSeconds))) + enemySurgeDistance * surge
                    : -playerSurgeDistance * surge);
            }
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
