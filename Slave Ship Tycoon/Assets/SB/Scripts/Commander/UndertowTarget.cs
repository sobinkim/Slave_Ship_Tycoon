using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SB.Scripts.Commander
{
    internal sealed class UndertowTarget
    {
        private const float VisibleHeightAtBreach = 0.26f;
        private const float MaxSpiritBaseSize = 0.95f;

        private static readonly int SurfaceClipId = Shader.PropertyToID("_UndertowSurface");
        private static readonly int CurseId = Shader.PropertyToID("_UndertowCurse");
        private static readonly int RiseOffsetId = Shader.PropertyToID("_UndertowRiseOffset");
        private static readonly int PortalFlowId = Shader.PropertyToID("_UndertowPortalFlow");
        private static readonly int PortalMistId = Shader.PropertyToID("_UndertowPortalMist");
        private static readonly int BreachMistId = Shader.PropertyToID("_UndertowBreachMist");
        private static readonly int SpiritFormId = Shader.PropertyToID("_UndertowSpiritForm");
        private static readonly int SpiritMotionId = Shader.PropertyToID("_UndertowSpiritMotion");
        private readonly Enemy enemy;
        private readonly int generation;
        private readonly SpriteRenderer body;
        private readonly SeaCreatureEnemy creature;
        private readonly ShipWaterContact shipWater;
        private readonly SeaCreatureSurfacePresentation presentation;
        private readonly SpriteRenderer hand;
        private readonly SpriteRenderer fingertips;
        private readonly SpriteRenderer ripple;
        private readonly SpriteRenderer spirit;
        private readonly SpriteRenderer portal;
        private readonly SpriteRenderer creatureRipple;
        private readonly SpriteRenderer[] creatureFoam;
        private readonly List<SpriteRenderer> sinkRenderers = new();
        private readonly MaterialPropertyBlock properties = new();
        private readonly UndertowSkillData data;
        private readonly GameObject root;
        private readonly float rearDirection;
        private bool bodyEffectApplied;
        private bool resurfaceWakeActive;
        private bool released;
        private bool portalReopening;
        private Vector3 portalAnchor;
        private Vector2 portalSize;
        private float handDirection;
        private float tugDistancePlayed;
        private float spiritSize;
        private float spiritEffort;
        private float surfacedAt = -1f;

        internal float Delay { get; }
        internal bool IsCurrent => !released && enemy != null && enemy.SpawnGeneration == generation &&
            enemy.isActiveAndEnabled && !enemy.IsDead && body != null;

        internal UndertowTarget(Enemy enemy, SpriteRenderer body, Transform parent,
            CommanderSkillFocusPresentation focus, UndertowSkillData data, int index, float rearDirection)
        {
            this.enemy = enemy;
            this.body = body;
            this.data = data;
            this.rearDirection = rearDirection;
            creature = enemy as SeaCreatureEnemy;
            presentation = creature?.SurfacePresentation;
            shipWater = creature == null ? enemy.GetComponentInChildren<ShipWaterContact>() : null;
            generation = enemy.SpawnGeneration;
            Delay = index * data.TargetStagger;
            root = new GameObject("Undertow Target");
            root.transform.SetParent(parent, false);

            SortingGroup sorting = body.GetComponentInParent<SortingGroup>();
            int layer = sorting != null ? sorting.sortingLayerID : body.sortingLayerID;
            int order = sorting != null ? sorting.sortingOrder : body.sortingOrder;
            hand = CreateSprite("Grasp", data.ReachingHand, data.SurfaceSpriteMaterial, layer, order - 1, focus);
            fingertips = CreateSprite("Grasp Fingertips", data.GraspingFingertips, data.SurfaceSpriteMaterial, layer, order + 2, focus);
            ripple = CreateSprite("Surface Ripples", data.Ripple, null, layer, order + 1, focus);
            if (data.Spirit != null)
                spirit = CreateSprite("Clinging Spirit", data.Spirit, data.SurfaceSpriteMaterial, layer, order + 1, focus);
            if (data.PortalCanvas != null)
                portal = CreateSprite("Undertow Portal", data.PortalCanvas, data.SurfaceSpriteMaterial, layer, order - 2, focus);
            var sourceRipple = presentation?.SurfaceRipple;
            if (sourceRipple != null && sourceRipple.sprite != null)
                creatureRipple = CreateSprite("Creature Surface Ripple", sourceRipple.sprite, sourceRipple.sharedMaterial, layer, order + 1, focus);
            var sourceFoam = presentation?.SurfaceFoam;
            if (sourceFoam != null && sourceFoam.sprite != null)
            {
                creatureFoam = new SpriteRenderer[4];
                for (int i = 0; i < creatureFoam.Length; i++)
                    creatureFoam[i] = CreateSprite("Creature Surface Foam", sourceFoam.sprite, sourceFoam.sharedMaterial, layer, order + 2, focus);
            }
            Transform visual = creature != null ? creature.VisualRoot : body.transform;
            foreach (SpriteRenderer renderer in (visual != null ? visual : body.transform).GetComponentsInChildren<SpriteRenderer>(true))
                if (renderer.sharedMaterial != null && renderer.sharedMaterial.HasProperty(SurfaceClipId))
                    sinkRenderers.Add(renderer);
            enemy.UndertowInvalidated += Release;
            enemy.IsPulledUnderwater = true;
        }

        internal void Tick(float age)
        {
            if (age < 0f) return;

            Bounds bounds = body.bounds;
            float waterY = creature != null ? creature.RewardWaterY
                : shipWater != null && shipWater.isActiveAndEnabled ? shipWater.SurfaceWorldY
                : Mathf.Lerp(bounds.min.y, bounds.center.y, 0.20f);
            float direction = creature != null ? (creature.FacesRight ? -1f : 1f) : rearDirection;
            float height = Mathf.Max(0.28f, bounds.max.y - waterY);
            float width = Mathf.Max(0.42f, bounds.size.x);
            float pull = Ease(data.PullStart, data.SinkEnd, age);
            float rise = SeaCreatureSurfacePresentation.EmergenceCurve(Mathf.InverseLerp(data.RiseStart, data.RiseEnd, age));
            float sinkDepth = height + 0.12f;
            float sinkDistance = pull * (1f - rise) * sinkDepth;
            bool rising = age >= data.RiseStart && age < data.RiseEnd && presentation != null;
            float risePitch = rising ? presentation.GetEmergencePitch(rise, -direction) * Mathf.Deg2Rad : 0f;
            float riseOffset = rising ? (1f - rise) * presentation.EmergenceForwardDistance * direction : 0f;
            if (surfacedAt < 0f && age >= data.RiseStart && height - sinkDistance >= height * VisibleHeightAtBreach)
                surfacedAt = age;

            enemy.IsPulledUnderwater = age < data.RiseEnd;
            enemy.IsProtectedByUndertow = age >= data.GripStart && age < data.RiseEnd;
            float curse = age >= data.SinkEnd ? 1f - Ease(data.ReleaseStart, data.End, age) : 0f;
            float tug = ApplyCurseTugs(age);
            curse *= 0.86f + 0.14f * tug;
            SetBodyEffects(waterY, sinkDistance, risePitch, riseOffset, new Vector4(curse, bounds.center.x, bounds.center.y, height));
            bool marlin = creature != null && creature.Kind == SeaCreatureKind.Marlin;
            float effectScale = marlin ? data.MarlinEffectScale : 1f;
            float effectWidth = width * effectScale;
            if (marlin)
                effectWidth = Mathf.Min(effectWidth, Mathf.Max(0.72f, height * data.MarlinEffectWidthToHeight));
            if (spirit != null && spiritSize <= 0f)
                spiritSize = Mathf.Clamp(Mathf.Max(height * 1.14f, effectWidth * 0.59f), 0.45f, MaxSpiritBaseSize) * data.SpiritSize;
            float handSize = Mathf.Max(height * 1.35f * effectScale, effectWidth * 0.88f) * data.HandScale;
            DrawHand(age, bounds.center, waterY, height, effectWidth, direction, pull, sinkDistance, handSize);
            float mistHeight = Mathf.Clamp(handSize, 0.65f, 1.55f) * data.PortalMistHeight;
            Vector3 breachCenter = bounds.center + Vector3.right * riseOffset;
            float breachOffset = presentation != null
                ? presentation.EmergenceForwardDistance * direction * height * (1f - VisibleHeightAtBreach) / sinkDepth
                : 0f;
            DrawPortal(age, bounds.center, waterY, new Vector2(effectWidth, mistHeight), direction, pull, breachOffset);
            DrawRipples(age, bounds.center, waterY, effectWidth);
            DrawCreatureWater(age, bounds.center, waterY, effectWidth);
            if (surfacedAt >= 0f)
                DrawResurfaceWake(age - surfacedAt, new Vector2(effectWidth / width, effectScale), -direction);
            DrawSpirit(age, breachCenter, waterY, effectWidth, height, direction, tug, sinkDistance);
        }

        private float ApplyCurseTugs(float age)
        {
            if (creature == null || age < data.RiseEnd) return 0f;
            float cursedAge = Mathf.Min(age, data.ReleaseStart) - data.RiseEnd;
            float distance = 0f;
            float pulse = 0f;
            for (int i = 1; i * data.TugInterval < data.Duration; i++)
            {
                float start = i * data.TugInterval;
                if (cursedAge <= start) break;
                bool strong = i % 3 == 0;
                float duration = Mathf.Min(data.TugInterval, strong ? 0.23f : 0.14f);
                float progress = Mathf.InverseLerp(start, start + duration, cursedAge);
                distance += Mathf.SmoothStep(0f, 1f, progress) * (strong ? data.StrongTugDistance : data.WeakTugDistance);
                pulse = Mathf.Sin(progress * Mathf.PI);
            }
            creature.QueueUndertowTug(Mathf.Max(0f, distance - tugDistancePlayed));
            tugDistancePlayed = distance;
            return age < data.ReleaseStart ? pulse : 0f;
        }

        private void DrawHand(float age, Vector3 center, float waterY, float height, float width, float direction,
            float pull, float sinkDistance, float size)
        {
            hand.enabled = age >= data.ReachStart && age < data.SinkEnd;
            bool gripping = age >= data.GripStart;
            fingertips.enabled = hand.enabled && gripping && fingertips.sprite != null;
            if (!hand.enabled) return;
            if (handDirection == 0f) handDirection = direction;
            float reach = Ease(data.ReachStart, data.GestureStart, age);
            float approach = Ease(data.GrabReachStart, data.GripStart, age);
            float raised = reach * (1f - approach);
            float gesture = Mathf.InverseLerp(data.GestureStart, data.GrabReachStart, age);
            float gestureEnvelope = Mathf.Sin(gesture * Mathf.PI);
            gestureEnvelope *= gestureEnvelope;
            float wristSway = Mathf.Sin(gesture * 2f * Mathf.PI) * gestureEnvelope;
            float tuck = Ease(data.GripStart, data.PullStart, age);
            float reachScaleEnd = Mathf.Lerp(data.GrabReachStart, data.GripStart, 0.76f);
            float posedSize = size * Mathf.Lerp(1.15f, 1f, Ease(data.GrabReachStart, reachScaleEnd, age));

            hand.sprite = gripping ? data.GrabbingHand : data.ReachingHand;
            hand.flipX = handDirection < 0f;
            float retreat = Ease(0.68f, 1f, pull) * size * 0.55f;
            float x = center.x + handDirection * width * (0.30f + 0.08f * raised - 0.05f * tuck);
            float y = waterY + Mathf.Lerp(-size * 0.60f, height * 0.40f, reach)
                + size * (data.ExtraReachHeight * raised + 0.045f * gestureEnvelope)
                - (posedSize - size) * 0.30f * (1f - reach) - sinkDistance - retreat;
            Quaternion rotation = Quaternion.Euler(0f, 0f, handDirection * (-7f * raised + 30f * wristSway));
            Vector3 wristOffset = Vector3.up * (posedSize * 0.40f);
            Vector3 position = new Vector3(x, y - size * 0.40f, center.z) + rotation * wristOffset;
            hand.transform.SetPositionAndRotation(position, rotation);
            hand.transform.localScale = Vector3.one * (posedSize / hand.sprite.bounds.size.y);
            Vector4 surface = new(0f, waterY, 1f, 0f);
            SetSurface(hand, surface);
            if (!fingertips.enabled) return;
            fingertips.flipX = hand.flipX;
            fingertips.transform.SetPositionAndRotation(position, rotation);
            fingertips.transform.localScale = hand.transform.localScale;
            SetSurface(fingertips, surface);
        }

        private void DrawPortal(float age, Vector3 center, float waterY, Vector2 size, float direction, float pull,
            float breachOffset)
        {
            if (portal == null) return;

            float reopenAt = Mathf.Max(data.SinkEnd, data.RiseStart - 0.12f);
            bool reopening = age >= reopenAt;
            float opening = reopening ? Ease(reopenAt, data.RiseStart + 0.06f, age) : Ease(0f, data.ReachStart, age);
            float closing = reopening
                ? surfacedAt >= 0f ? 1f - ResurfaceOpacity(age - surfacedAt) : 0f
                : Ease(0.16f, 1f, pull);
            float mistClosing = closing;
            float breachMist = 1f;
            if (reopening && surfacedAt >= 0f)
            {
                float sinceBreach = age - surfacedAt;
                float mistHold = Mathf.Max(data.ResurfaceEffectSeconds, data.ResurfacePlumeSeconds * 0.62f);
                mistClosing = Ease(mistHold, mistHold + data.ResurfaceMistFadeSeconds, sinceBreach);
                breachMist = Ease(0f, data.ResurfacePlumeSeconds, sinceBreach);
            }
            float opacity = opening * (1f - closing);
            if (opening <= 0f || (opacity <= 0f && mistClosing >= 1f))
            {
                portal.enabled = false;
                return;
            }

            if (!portal.enabled || portalReopening != reopening)
            {
                float x = center.x + (reopening ? breachOffset : direction * size.x * 0.30f);
                portalAnchor = new Vector3(x, waterY, center.z);
                portalSize = size;
                portalReopening = reopening;
                portal.transform.position = portalAnchor + Vector3.up * (portalSize.y * 0.38f);
                portal.enabled = true;
            }

            Vector3 dimensions = portal.sprite.bounds.size;
            float aperture = Mathf.Lerp(0.30f, 1f, opening);
            portal.transform.localScale = new Vector3(portalSize.x * 1.34f / dimensions.x, portalSize.y / dimensions.y, 1f);
            float mistStart = reopening ? Mathf.Lerp(data.RiseStart, data.RiseEnd, 0.28f) : 0f;
            float mistRise = reopening ? data.ResurfaceMistRiseSeconds : data.PortalMistRiseSeconds;
            float travel = Mathf.InverseLerp(mistStart, mistStart + mistRise, age);
            portal.GetPropertyBlock(properties);
            properties.SetVector(PortalFlowId, new Vector4(age - mistStart + Delay * 4f, 1f, dimensions.x, dimensions.y));
            properties.SetVector(PortalMistId, new Vector4(travel, aperture, opacity, mistClosing));
            properties.SetFloat(BreachMistId, breachMist);
            portal.SetPropertyBlock(properties);
        }

        private float ResurfaceOpacity(float age) =>
            1f - Ease(data.ResurfaceEffectSeconds, data.ResurfaceEffectEnd, age);

        private void DrawResurfaceWake(float age, Vector2 size, float facing)
        {
            if (presentation == null) return;
            float opacity = ResurfaceOpacity(age);
            if (opacity <= 0f && !resurfaceWakeActive) return;
            presentation.DrawUndertowEmergenceWake(age, opacity, size, facing);
            resurfaceWakeActive = opacity > 0f;
        }

        private void DrawSpirit(float age, Vector3 center, float waterY, float width, float height, float direction,
            float tug, float sinkDistance)
        {
            if (spirit == null) return;
            float formation = surfacedAt < 0f ? 0f : Ease(surfacedAt, surfacedAt + data.SpiritFormSeconds, age);
            float fade = Ease(data.ReleaseStart, data.End, age);
            spirit.enabled = formation > 0f && fade < 1f;
            if (!spirit.enabled) return;

            float size = spiritSize;
            float effortRate = tug > spiritEffort ? 28f : 4.6f;
            spiritEffort = Mathf.MoveTowards(spiritEffort, tug, Time.deltaTime * effortRate);
            float fromX = portalReopening ? portalAnchor.x : center.x;
            float phase = (age - surfacedAt) * 6.2f + Delay * 10f;
            float pulse = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(phase), 3f);
            float sway = Mathf.Sin(phase * 0.53f - 0.8f);
            float followX = center.x + direction * (width * (0.57f + tug * 0.19f + fade * 0.13f) + sway * size * 0.045f);
            float hover = Mathf.Sin(phase - 0.9f) * size * 0.07f;
            float followY = waterY + height * 0.50f + size * 0.12f - sinkDistance - fade * size * 0.64f + hover;
            float travel = 1f - (1f - formation) * (1f - formation);
            float lift = Mathf.Sin(formation * Mathf.PI) * size * 0.30f;
            float y = Mathf.Lerp(waterY + size * 0.12f, followY, travel) + lift;
            float roll = -direction * (9f * (1f - formation) + tug * 16f + sway * 7f);
            spirit.transform.SetPositionAndRotation(new Vector3(Mathf.Lerp(fromX, followX, travel), y, center.z),
                Quaternion.Euler(0f, 0f, roll));
            spirit.flipX = direction < 0f;
            float opacity = Ease(0f, 0.40f, formation) * (1f - fade) * data.SpiritOpacity * (0.93f + pulse * 0.07f);
            spirit.color = new Color(1f, 1f, 1f, opacity);
            Vector3 dimensions = spirit.sprite.bounds.size;
            float scale = size * Mathf.Lerp(0.44f, 1f, formation) / dimensions.y;
            float scaleX = scale * (Mathf.Lerp(0.99f, 1.04f, pulse) - spiritEffort * 0.08f);
            float scaleY = scale * (Mathf.Lerp(1.04f, 1.10f, pulse) + spiritEffort * 0.07f);
            spirit.transform.localScale = new Vector3(scaleX, scaleY, 1f);

            spirit.GetPropertyBlock(properties);
            properties.SetVector(SurfaceClipId, new Vector4(0f, waterY, 1f, 0f));
            properties.SetFloat(SpiritFormId, formation);
            properties.SetVector(SpiritMotionId, new Vector4(phase, spiritEffort, 1f, 0f));
            spirit.SetPropertyBlock(properties);
        }

        private void DrawRipples(float age, Vector3 center, float waterY, float width)
        {
            bool resurfaces = age >= data.RiseStart;
            float end = resurfaces ? data.RiseEnd + 0.34f : data.SinkEnd + 0.05f;
            float start = resurfaces ? data.RiseStart : data.PullStart;
            float progress = Mathf.InverseLerp(start, end, age);
            ripple.enabled = age >= start && progress < 1f && creatureRipple == null;
            if (!ripple.enabled) return;
            float opacity = Mathf.Sin(progress * Mathf.PI) * (resurfaces ? 0.82f : 0.90f);
            ripple.color = new Color(1f, 1f, 1f, opacity);
            float size = width * Mathf.Lerp(0.60f, 1.50f, progress);
            ripple.transform.position = new Vector3(center.x, waterY + width * 0.025f, center.z);
            ripple.transform.localScale = Vector3.one * (size / ripple.sprite.bounds.size.x);
        }

        private void DrawCreatureWater(float age, Vector3 center, float waterY, float width)
        {
            float start = data.PullStart;
            float end = data.SinkEnd + 0.04f;
            float progress = Mathf.InverseLerp(start, end, age);
            bool visible = start >= 0f && age >= start && age < end;
            float strength = Ease(0f, 0.31f, progress) * (1f - Ease(0.38f, 1f, progress));
            float flow = 1f - Ease(0f, 1f, progress);

            if (creatureRipple != null)
            {
                creatureRipple.enabled = visible;
                if (visible)
                {
                    float scale = width * Mathf.Lerp(0.56f, 1.48f, flow) / creatureRipple.sprite.bounds.size.x;
                    creatureRipple.transform.position = new Vector3(center.x, waterY, center.z);
                    creatureRipple.transform.localScale = new Vector3(scale, scale * 0.31f, 1f);
                    creatureRipple.color = new Color(0.61f, 0.88f, 0.90f, strength * 0.83f);
                }
            }

            if (creatureFoam == null) return;
            for (int i = 0; i < creatureFoam.Length; i++)
            {
                SpriteRenderer foam = creatureFoam[i];
                foam.enabled = visible;
                if (!visible) continue;

                float side = i % 2 == 0 ? -1f : 1f;
                float band = (i / 2 + 1) * 0.5f;
                float x = side * width * Mathf.Lerp(0.09f, 0.72f, flow) * band;
                float lift = strength * 0.035f;
                foam.transform.position = new Vector3(center.x + x, waterY + width * lift, center.z);
                float scale = width * Mathf.Lerp(0.27f, 0.12f, progress) / foam.sprite.bounds.size.x;
                foam.transform.localScale = new Vector3(scale, scale * 0.40f, 1f);
                foam.color = new Color(0.72f, 0.91f, 0.92f, strength * 0.63f);
            }
        }

        private void SetBodyEffects(float waterY, float distance, float risePitch, float riseOffset, Vector4 curse)
        {
            bool sinking = distance > 0.001f || Mathf.Abs(risePitch) > 0.001f;
            bool active = sinking || curse.x > 0f;
            if (!active && !bodyEffectApplied) return;
            bodyEffectApplied = active;
            Vector4 state = sinking ? new Vector4(distance, waterY, 1f, risePitch) : Vector4.zero;
            foreach (SpriteRenderer renderer in sinkRenderers)
                if (renderer != null)
                {
                    renderer.GetPropertyBlock(properties);
                    properties.SetVector(SurfaceClipId, state);
                    properties.SetVector(CurseId, active ? curse : Vector4.zero);
                    properties.SetFloat(RiseOffsetId, riseOffset);
                    renderer.SetPropertyBlock(properties);
                }
        }

        private void SetSurface(SpriteRenderer renderer, Vector4 state)
        {
            renderer.GetPropertyBlock(properties);
            properties.SetVector(SurfaceClipId, state);
            renderer.SetPropertyBlock(properties);
        }

        private SpriteRenderer CreateSprite(string name, Sprite sprite, Material material, int layer, int order,
            CommanderSkillFocusPresentation focus)
        {
            var visual = new GameObject(name) { layer = body.gameObject.layer };
            visual.transform.SetParent(root.transform, false);
            var renderer = visual.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            if (material != null) renderer.sharedMaterial = material;
            renderer.sortingLayerID = layer;
            renderer.sortingOrder = order;
            renderer.enabled = false;
            focus?.IncludeCombatantEffect(renderer);
            return renderer;
        }

        internal void Release()
        {
            if (released) return;
            released = true;
            if (enemy != null)
            {
                enemy.UndertowInvalidated -= Release;
                if (enemy.SpawnGeneration == generation)
                {
                    SetBodyEffects(0f, 0f, 0f, 0f, Vector4.zero);
                    if (resurfaceWakeActive && presentation != null)
                        presentation.DrawUndertowEmergenceWake(0f, 0f, Vector2.one, 1f);
                    enemy.IsPulledUnderwater = false;
                    enemy.IsProtectedByUndertow = false;
                    creature?.ClearUndertowTug();
                }
            }
            if (root != null)
            {
                root.SetActive(false);
                Object.Destroy(root);
            }
        }

        private static float Ease(float start, float end, float age) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, age));
    }
}
