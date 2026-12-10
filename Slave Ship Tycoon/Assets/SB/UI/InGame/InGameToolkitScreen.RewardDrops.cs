using System.Collections.Generic;
using SB.Core;
using SB.Core.EventBus;
using SB.Scripts;
using SB.Scripts.Commander;
using SB.Scripts.Currency;
using UnityEngine;
using UnityEngine.UIElements;

namespace SB.UI.InGame
{
    public sealed partial class InGameToolkitScreen
    {
        [Header("Enemy reward drops")]
        [SerializeField, Min(0.05f)] private float rewardBurstSeconds = 0.32f;
        [SerializeField, Min(0.01f)] private float rewardOrbSize = 0.4f;
        [SerializeField, Min(1f), Tooltip("World size of the fruit key relative to other drops.")]
        private float fruitKeyDropScale = 1.5f;
        [SerializeField, Min(0.05f)] private float rewardHudFlightSeconds = 0.6f;
        [SerializeField, Min(1f), Tooltip("Glow width relative to the fruit on the water.")]
        private float fruitDropGlowScale = 2.3f;
        [SerializeField, Range(0f, 1f)] private float fruitDropGlowOpacity = 0.85f;
        [SerializeField, Min(0.05f)] private float fruitPickupPulseSeconds = 0.32f;

        private sealed class EnemyRewardOrb
        {
            public CurrencyAddedEvent Reward;
            public bool IsFruit;
            public SpriteRenderer Renderer;
            public SpriteRenderer Ripple;
            public SpriteRenderer Glow;
            public SpriteRenderer Glint;
            public RewardOrbArt Art;
            public int SortSlot;
            public Vector3 Origin;
            public Vector3 Landing;
            public float Age;
            public float Phase;
            public float ClearedAt = -1f;
            public long UnshownAmount;
            public List<RewardFlightPacket> Flights;
        }

        private const float RewardRecoverySeconds = 4f;
        private const float RewardPickupPadding = 0.1792f;
        private const int RewardWorldSortBase = short.MinValue;
        private const int FruitWorldSortBase = -16384;
        private const int FruitWorldSortLimit = -16;
        private readonly System.Random rewardRandom = new System.Random();
        private readonly List<EnemyRewardOrb> rewardOrbs = new List<EnemyRewardOrb>();
        private readonly Dictionary<CurrencyType, VisualElement> rewardCurrencyIcons = new Dictionary<CurrencyType, VisualElement>();
        private readonly Dictionary<CurrencyType, decimal> pendingRewardBalances = new Dictionary<CurrencyType, decimal>();
        private readonly Dictionary<CurrencyType, float> rewardIconPulseUntil = new Dictionary<CurrencyType, float>();
        private readonly List<(Ship Ship, SpriteRenderer Hull, ShipWaterContact Water)> rewardFleet = new();
        private readonly List<Bounds> rewardHullContacts = new();
        private readonly Stack<int> freeRewardSortSlots = new();
        private int nextRewardSortSlot;
        private Camera rewardCamera;
        private ParallaxLayerManager rewardParallax;
        private SeaVoyageMotor rewardVoyage;
        private CommanderSkillFocusPresentation rewardFocus;
        private VisualElement rewardFlights;
        private VisualElement rewardFruitDestination;
        private float rewardFruitPulseStartedAt = -1f;
        private StyleScale rewardFruitOriginalStyle;
        private Vector3 rewardFruitOriginalScale;
        private double rewardLastSeaDistance;
        private float rewardLastVoyageDistance;

        private void BindEnemyRewardDrops()
        {
            rewardCamera = Camera.main;
            rewardParallax = FindFirstObjectByType<ParallaxLayerManager>();
            rewardVoyage = FindFirstObjectByType<SeaVoyageMotor>();
            rewardFocus = FindFirstObjectByType<CommanderSkillFocusPresentation>();
            rewardLastSeaDistance = rewardParallax != null ? rewardParallax.SeaTravelDistance : 0d;
            rewardLastVoyageDistance = rewardVoyage != null ? rewardVoyage.Distance : 0f;
            rewardFruitDestination = navigationRoot.Q(className: "nav-skills");

            rewardFlights = new VisualElement { name = "enemyRewardFlights", pickingMode = PickingMode.Ignore };
            rewardFlights.style.position = Position.Absolute;
            rewardFlights.style.left = rewardFlights.style.right = rewardFlights.style.top = rewardFlights.style.bottom = 0;
            root.Q("hud").Add(rewardFlights);

            Bus<StageBattleInitializedEvent>.OnEvent += BindRewardFleet;
            Bus<StageStartedEvent>.OnEvent += OnRewardStageStarted;
            Bus<StageBattleEndedEvent>.OnEvent += OnRewardBattleEnded;
            Bus<SeaCreatureEncounterClearedEvent>.OnEvent += OnRewardSeaEncounterCleared;
            Bus<FruitKeyDroppedEvent>.OnEvent += OnFruitKeyDropped;
            Bus<CaptainFruitAcquiredEvent>.OnEvent += OnCaptainFruitAcquired;
        }

        private void BindRewardFleet(StageBattleInitializedEvent evt)
        {
            rewardFleet.Clear();
            AddRewardFleetShip(evt.BattleSpawnData.MainShip);
            foreach (Ship ship in evt.BattleSpawnData.EscortShips) AddRewardFleetShip(ship);
        }

        private void AddRewardFleetShip(Ship ship)
        {
            if (ship == null) return;
            SpriteRenderer hull = ship.GetCompo<EntityAnimator>()?.RuntimeAnimator?.GetComponent<SpriteRenderer>();
            if (hull != null) rewardFleet.Add((ship, hull, ship.GetComponentInChildren<ShipWaterContact>()));
        }

        private void OnRewardBattleEnded(StageBattleEndedEvent evt) => MarkRewardDropsForCollection(evt.IsClear);
        private void OnRewardSeaEncounterCleared(SeaCreatureEncounterClearedEvent evt) => MarkRewardDropsForCollection(true);

        private void OnRewardStageStarted(StageStartedEvent evt)
        {
            foreach (EnemyRewardOrb orb in rewardOrbs)
                if (orb.ClearedAt < 0f && orb.Flights == null && orb.Renderer != null)
                    CollectRewardDrop(orb, orb.Renderer.transform.position);
        }

        private void MarkRewardDropsForCollection(bool cleared)
        {
            foreach (EnemyRewardOrb orb in rewardOrbs)
                if (orb.Flights == null && orb.ClearedAt < 0f)
                    orb.ClearedAt = cleared ? Time.time : 0f;
            if (!cleared)
                foreach (EnemyRewardOrb orb in rewardOrbs)
                    if (orb.Flights == null && orb.Renderer != null) CollectRewardDrop(orb, orb.Renderer.transform.position);
        }

        private bool TryShowEnemyRewardDrop(CurrencyAddedEvent evt)
        {
            if (!(evt.EnemyDrop is EnemyCurrencyDropVisual drop) || rewardCamera == null ||
                rewardFlights?.panel == null || !rewardCurrencyIcons.ContainsKey(evt.CurrencyType))
                return false;

            RewardOrbArt art = GetRewardOrbArt(evt.CurrencyType);
            if (art == null) return false;
            ShowEnemyRewardDrop(new EnemyRewardOrb { Reward = evt, Art = art, UnshownAmount = evt.AddedAmount },
                drop, evt.CurrencyType.ToString());
            pendingRewardBalances.TryGetValue(evt.CurrencyType, out decimal pending);
            pendingRewardBalances[evt.CurrencyType] = pending + evt.AddedAmount;
            return true;
        }

        private void OnFruitKeyDropped(FruitKeyDroppedEvent evt)
        {
            Sprite icon = CommanderSkillManager.FruitKeyIcon;
            if (rewardCamera == null || rewardFlights?.panel == null || icon == null)
            {
                PresentFruitKeyPickup();
                return;
            }

            if (!fruitRewardOrbArt.TryGetValue(icon, out RewardOrbArt art))
            {
                art = CreateRewardOrbArt(icon, "Fruit Key");
                fruitRewardOrbArt.Add(icon, art);
            }
            ShowEnemyRewardDrop(new EnemyRewardOrb
            {
                IsFruit = true, Art = art, UnshownAmount = 1
            },
                new EnemyCurrencyDropVisual(evt.Origin, evt.SurfaceY), "Fruit Key");
        }

        private void ShowEnemyRewardDrop(EnemyRewardOrb orb, EnemyCurrencyDropVisual drop, string rewardName)
        {
            float dropSize = orb.IsFruit ? rewardOrbSize * fruitKeyDropScale : rewardOrbSize;
            int sortSlot = freeRewardSortSlots.Count > 0 ? freeRewardSortSlots.Pop() : nextRewardSortSlot++;
            var visual = new GameObject("Floating " + rewardName + " Reward", typeof(SpriteRenderer));
            var renderer = visual.GetComponent<SpriteRenderer>();
            renderer.sprite = orb.Art.Dry;
            renderer.sortingLayerName = "Ship";
            // Keep both bands behind the fleet, with all fruit effects above ordinary rewards.
            renderer.sortingOrder = orb.IsFruit
                ? FruitWorldSortBase + Mathf.Min(sortSlot, (FruitWorldSortLimit - FruitWorldSortBase - 3) / 4) * 4 + 2
                : RewardWorldSortBase + Mathf.Min(sortSlot, (FruitWorldSortBase - RewardWorldSortBase) / 2 - 1) * 2 + 1;
            visual.transform.localScale = Vector3.one * dropSize;
            float surfaceY = rewardParallax != null
                ? Mathf.Min(drop.SurfaceY, rewardParallax.SeaTopY - dropSize * 0.26f)
                : drop.SurfaceY;
            Vector3 origin = drop.Origin;
            origin.y = Mathf.Clamp(origin.y, surfaceY - 0.07f, surfaceY + 0.23f);
            Vector3 landing = origin;
            landing.x += Mathf.Lerp(-0.55f, 0.65f, (float)rewardRandom.NextDouble());
            landing.y = surfaceY;
            visual.transform.position = origin;

            var ripple = new GameObject("Reward water ripples", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            ripple.transform.SetParent(visual.transform, false);
            ripple.sprite = rewardRippleSprite;
            ripple.sortingLayerID = renderer.sortingLayerID;
            ripple.sortingOrder = renderer.sortingOrder - (orb.IsFruit ? 2 : 1);
            ripple.enabled = false;
            rewardFocus?.IncludeCombatantEffect(renderer);
            rewardFocus?.IncludeCombatantEffect(ripple);
            orb.Renderer = renderer;
            orb.Ripple = ripple;
            orb.SortSlot = sortSlot;
            orb.Origin = origin;
            orb.Landing = landing;
            orb.Phase = (float)rewardRandom.NextDouble() * Mathf.PI * 2f;
            if (orb.IsFruit)
            {
                AttachFruitDropLight(orb);
                UpdateFruitDropLight(orb, 0f);
            }
            rewardOrbs.Add(orb);
        }

        private void UpdateEnemyRewardDrops()
        {
            if (rewardFlights == null) return;
            double seaDistance = rewardParallax != null ? rewardParallax.SeaTravelDistance : rewardLastSeaDistance;
            float voyageDistance = rewardVoyage != null ? rewardVoyage.Distance : rewardLastVoyageDistance;
            float voyageDelta = voyageDistance - rewardLastVoyageDistance;
            float forwardVoyage = Mathf.Max(0f, voyageDelta);
            float seaStep = Mathf.Max(0f, (float)(seaDistance - rewardLastSeaDistance));
            float parallaxStep = Mathf.Max(0f, seaStep - forwardVoyage);
            rewardLastSeaDistance = seaDistance;
            rewardLastVoyageDistance = voyageDistance;

            if (rewardOrbs.Count > 0) RefreshRewardHullContacts();
            for (int i = rewardOrbs.Count - 1; i >= 0; i--)
            {
                EnemyRewardOrb orb = rewardOrbs[i];
                if (orb.Flights == null && orb.Renderer != null && rewardCamera != null)
                    UpdateWorldRewardOrb(orb, Mathf.Min(0f, voyageDelta), parallaxStep, forwardVoyage);

                if (orb.Flights != null)
                {
                    if (UpdateRewardFlight(orb)) continue;
                }
                if (orb.Renderer != null && orb.Flights == null && rewardCamera != null && rewardFlights.panel != null &&
                    (orb.ClearedAt < 0f || Time.time - orb.ClearedAt < RewardRecoverySeconds)) continue;
                FinishRewardDrop(i);
            }

            foreach (var entry in rewardCurrencyIcons)
            {
                if (!rewardIconPulseUntil.TryGetValue(entry.Key, out float until)) continue;
                float pulse = Mathf.Clamp01((until - Time.unscaledTime) / 0.20f);
                entry.Value.style.scale = new Scale(Vector3.one * (1f + Mathf.Sin(pulse * Mathf.PI * 0.75f) * 0.22f));
                if (pulse <= 0f) rewardIconPulseUntil.Remove(entry.Key);
            }
            UpdateFruitPickupPulse();
        }

        private void UpdateWorldRewardOrb(EnemyRewardOrb orb, float resetStep, float parallaxStep, float voyageStep)
        {
            // Track the sweep relative to the hull after any physical voyage or voyage reset.
            Vector3 previous = orb.Renderer.transform.position + Vector3.right * (resetStep + voyageStep);
            orb.Origin.x += resetStep;
            orb.Landing.x += resetStep;
            orb.Age += Time.deltaTime;
            float burst = Mathf.Clamp01(orb.Age / Mathf.Max(0.05f, rewardBurstSeconds));
            float travel = parallaxStep + voyageStep;

            if (orb.ClearedAt >= 0f && travel > 0f)
            {
                orb.Origin.x -= parallaxStep;
                if (burst >= 1f && TryGetRewardCollector(orb.Landing.y, out Bounds hull))
                {
                    float x = orb.Landing.x;
                    float nextX = x < hull.min.x - voyageStep
                        ? Mathf.Min(hull.min.x, x + travel + voyageStep)
                        : x - parallaxStep;
                    float gap = Mathf.Abs(x - Mathf.Clamp(x, hull.min.x, hull.max.x));
                    if (gap < 1.2f)
                    {
                        orb.Landing.y = Mathf.MoveTowards(orb.Landing.y, hull.center.y, travel * 0.7f);
                        if (x > hull.max.x) nextX = Mathf.Max(nextX, hull.max.x);
                    }
                    orb.Landing.x = nextX;
                }
                else orb.Landing.x -= parallaxStep;
            }

            if (burst >= 1f)
                orb.Landing.x += Mathf.Sin(orb.Age * 1.7f + orb.Phase) * 0.10f * Time.deltaTime;
            Vector3 position = Vector3.Lerp(orb.Origin, orb.Landing, burst * (2f - burst));
            if (burst < 1f)
                position.y += 0.25f * 4f * burst * (1f - burst);
            else
            {
                float floatingAge = orb.Age - rewardBurstSeconds;
                float bobHeight = orb.Renderer.transform.localScale.y * 0.18f;
                position.y += Mathf.Sin(floatingAge * 4.2f + orb.Phase) * bobHeight * Mathf.Clamp01(floatingAge * 8f);
            }
            orb.Renderer.transform.position = position;
            UpdateRewardWaterVisual(orb, position, burst);
            if (orb.IsFruit) UpdateFruitDropLight(orb, burst);

            if (burst >= 0.4f && TryTouchRewardFleet(previous, position, out Vector3 contact))
                CollectRewardDrop(orb, contact);
            else if (orb.ClearedAt >= 0f && Time.time - orb.ClearedAt >= RewardRecoverySeconds)
                CollectRewardDrop(orb, position);
        }

        private void CollectRewardDrop(EnemyRewardOrb orb, Vector3 position)
        {
            if (!orb.IsFruit)
            {
                BeginRewardFlight(orb, position);
                return;
            }

            ReleaseRewardWorldVisual(orb);
            PresentFruitKeyPickup();
        }

        private static void PresentFruitKeyPickup() =>
            Bus<InGameMessageRequestedEvent>.Raise(new InGameMessageRequestedEvent("열매 열쇠 획득"));

        private bool fruitPickupPulsePending;

        private void OnCaptainFruitAcquired(CaptainFruitAcquiredEvent evt)
        {
            fruitPickupPulsePending = true;
            Bus<InGameMessageRequestedEvent>.Raise(new InGameMessageRequestedEvent($"{evt.Fruit.FruitName} 열매 획득"));
        }

        private void UpdateFruitPickupPulse()
        {
            if (fruitPickupPulsePending && rewardFruitDestination?.panel != null &&
                navigationRoot.resolvedStyle.display != DisplayStyle.None)
            {
                fruitPickupPulsePending = false;
                if (rewardFruitPulseStartedAt < 0f)
                {
                    rewardFruitOriginalStyle = rewardFruitDestination.style.scale;
                    rewardFruitOriginalScale = rewardFruitDestination.resolvedStyle.scale.value;
                }
                rewardFruitPulseStartedAt = Time.unscaledTime;
            }
            if (rewardFruitPulseStartedAt < 0f) return;
            float progress = Mathf.Clamp01((Time.unscaledTime - rewardFruitPulseStartedAt) / fruitPickupPulseSeconds);
            if (progress >= 1f)
            {
                ResetFruitPickupPulse();
                return;
            }
            float swell = Mathf.Sin(Mathf.Pow(progress, 0.45f) * Mathf.PI);
            rewardFruitDestination.style.scale = new Scale(rewardFruitOriginalScale * (1f + 0.48f * swell));
        }

        private void ResetFruitPickupPulse()
        {
            if (rewardFruitPulseStartedAt >= 0f && rewardFruitDestination != null)
                rewardFruitDestination.style.scale = rewardFruitOriginalStyle;
            rewardFruitPulseStartedAt = -1f;
        }

        private void RefreshRewardHullContacts()
        {
            rewardHullContacts.Clear();
            foreach (var entry in rewardFleet)
            {
                if (entry.Ship == null || !entry.Ship.isActiveAndEnabled || entry.Ship.IsDead || entry.Hull == null) continue;
                Bounds bounds = entry.Hull.bounds;
                float surfaceY = entry.Water != null && entry.Water.isActiveAndEnabled ? entry.Water.SurfaceWorldY : bounds.min.y;
                bounds.center = new Vector3(bounds.center.x, surfaceY + 0.08f, bounds.center.z);
                bounds.size = new Vector3(bounds.size.x, 0.32f, 0.1f);
                rewardHullContacts.Add(bounds);
            }
        }

        private bool TryTouchRewardFleet(Vector3 from, Vector3 to, out Vector3 contact)
        {
            contact = to;
            Vector3 movement = to - from;
            movement.z = 0f;
            float closest = movement.magnitude;
            Vector3 direction = closest > 0.0001f ? movement / closest : Vector3.zero;
            bool touched = false;
            foreach (Bounds hull in rewardHullContacts)
            {
                Bounds reach = hull;
                reach.Expand(RewardPickupPadding);
                Vector3 start = new Vector3(from.x, from.y, hull.center.z);
                if (reach.Contains(start))
                {
                    contact = from;
                    return true;
                }
                if (direction == Vector3.zero || !reach.IntersectRay(new Ray(start, direction), out float distance) ||
                    distance > closest) continue;
                closest = distance;
                contact = from + direction * distance;
                touched = true;
            }
            return touched;
        }

        private bool TryGetRewardCollector(float y, out Bounds hull)
        {
            hull = default;
            float bestDistance = float.PositiveInfinity;
            foreach (Bounds bounds in rewardHullContacts)
            {
                float distance = Mathf.Abs(y - bounds.center.y);
                if (distance > bestDistance + 0.1f ||
                    (Mathf.Abs(distance - bestDistance) <= 0.1f && bounds.max.x <= hull.max.x)) continue;
                hull = bounds;
                bestDistance = distance;
            }
            return !float.IsPositiveInfinity(bestDistance);
        }

        private void FinishRewardDrop(int index)
        {
            EnemyRewardOrb orb = rewardOrbs[index];
            if (orb.Flights != null)
                foreach (RewardFlightPacket packet in orb.Flights) packet.Head.RemoveFromHierarchy();
            ReleaseRewardWorldVisual(orb);
            rewardOrbs.RemoveAt(index);
            if (!orb.IsFruit) RevealRewardAmount(orb.Reward.CurrencyType, orb.UnshownAmount);
        }

        private void RevealRewardAmount(CurrencyType currency, long amount)
        {
            if (amount <= 0) return;
            decimal pending = pendingRewardBalances[currency] - amount;
            if (pending > 0m) pendingRewardBalances[currency] = pending;
            else pendingRewardBalances.Remove(currency);
            rewardIconPulseUntil[currency] = Time.unscaledTime + 0.20f;
            if (currencyManager != null) SetBalance(currency, currencyManager.GetCurrency(currency));
        }

        private void ReleaseRewardWorldVisual(EnemyRewardOrb orb)
        {
            if (orb.Renderer == null) return;
            orb.Renderer.gameObject.SetActive(false);
            Destroy(orb.Renderer.gameObject);
            orb.Renderer = null;
            freeRewardSortSlots.Push(orb.SortSlot);
        }

        private void ClearEnemyRewardDrops()
        {
            Bus<StageBattleInitializedEvent>.OnEvent -= BindRewardFleet;
            Bus<StageStartedEvent>.OnEvent -= OnRewardStageStarted;
            Bus<StageBattleEndedEvent>.OnEvent -= OnRewardBattleEnded;
            Bus<SeaCreatureEncounterClearedEvent>.OnEvent -= OnRewardSeaEncounterCleared;
            Bus<FruitKeyDroppedEvent>.OnEvent -= OnFruitKeyDropped;
            Bus<CaptainFruitAcquiredEvent>.OnEvent -= OnCaptainFruitAcquired;
            for (int i = rewardOrbs.Count - 1; i >= 0; i--) FinishRewardDrop(i);
            foreach (VisualElement icon in rewardCurrencyIcons.Values) icon.style.scale = new Scale(Vector3.one);
            rewardIconPulseUntil.Clear();
            rewardFleet.Clear();
            rewardHullContacts.Clear();
            ResetFruitPickupPulse();
            rewardFruitDestination = null;
            freeRewardSortSlots.Clear();
            nextRewardSortSlot = 0;
            if (rewardFlights != null)
            {
                rewardFlights.RemoveFromHierarchy();
                rewardFlights = null;
            }
            ClearRewardOrbArt();
        }
    }
}
