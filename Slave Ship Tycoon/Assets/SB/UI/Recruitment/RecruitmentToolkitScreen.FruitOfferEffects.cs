using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;

namespace SB.UI.Recruitment
{
    public sealed partial class RecruitmentToolkitScreen
    {
        private readonly struct FruitCardHalo
        {
            public readonly Color Color;
            public readonly float Strength;
            public readonly Vector2 Offset;
            public readonly float Scale;
            public readonly float Angle;
            public readonly float Flash;
            public readonly float Bloom;

            public FruitCardHalo(Color color, float strength, Vector2 offset, float scale, float angle,
                float flash = 0f, float bloom = 0f)
            {
                Color = color;
                Strength = strength;
                Offset = offset;
                Scale = scale;
                Angle = angle;
                Flash = flash;
                Bloom = bloom;
            }
        }

        [Header("Fruit chest reveal")]
        [SerializeField, Min(1)] private int fruitChestTapsToOpen = 4;
        [SerializeField, Min(0.1f), Tooltip("연속 두드리기로 인정하는 클릭 사이의 최대 시간(초)")]
        private float fruitChestTapInterval = 0.75f;
        private const float ChestRattleSeconds = 0.28f;
        private const float FruitChestAspect = 128f / 88f;
        private const float FruitChestFloor = 227f / 267f;
        private const float FruitChestSeam = 44f / 88f;
        [SerializeField, Min(0f), Tooltip("상자 높이 대비 뚜껑이 튀어 오르는 높이")]
        private float fruitLidLaunchHeight = 1.32f;
        private const float FruitLidTouchdown = 0.40f;
        private static readonly Vector2 FruitLidFloorOffset = new(0.21f, 0.56f);
        [SerializeField, Min(0.1f)] private float fruitRevealSeconds = 1.28f;
        [SerializeField, Min(0.1f)] private float fruitTurnSeconds = 0.47f;
        [SerializeField, Min(0f)] private float fruitStampShakePixels = 54f;
        [SerializeField, Min(0.1f)] private float fruitStampRecoilSeconds = 0.64f;
        [SerializeField, Range(0f, 0.4f)] private float fruitStampImpactZoom = 0.35f;
        [SerializeField, Tooltip("도장 착지 위치의 축별 최대 편차(UI 픽셀)")]
        private Vector2 fruitStampPositionJitter = new(22f, 30f);

        private Vector2 fruitRayCenter;
        private Color fruitRayColor;
        private float fruitRayProgress;
        private float fruitRayStrength;
        private float fruitLidOpen;
        private float fruitChestGlow;
        private float fruitLidFloorContact;
        private int fruitChestTaps;
        private double lastFruitChestTap;
        private float chestKick;

        private void TapFruitChest()
        {
            int required = Mathf.Max(1, fruitChestTapsToOpen);
            if (fruitOfferPhase != FruitOfferPhase.Opening || fruitChestTaps >= required) return;

            double now = Time.realtimeSinceStartupAsDouble;
            ResetExpiredChestTaps(now, required);
            fruitChestTaps++;
            lastFruitChestTap = now;
            float charge = (float)fruitChestTaps / required;
            chestKick = Mathf.Min(1.35f, chestKick * 0.3f + Mathf.Lerp(0.42f, 1f, charge));
            PlayChargeTick(charge, true);
            UpdateFruitChestProgress(required);
            SetFruitPose(fruitChest, new Vector2(0f, 10f), new Vector2(1.035f, 0.96f), 0f, 1f);
            fruitChestGlow = Mathf.Lerp(0.48f, 1f, charge);
            if (fruitChestTaps == required)
            {
                tapFruitChest.AddToClassList("hidden");
            }
        }

        private void ResetExpiredChestTaps(double now, int required)
        {
            if (fruitChestTaps == 0 || fruitChestTaps >= required ||
                now - lastFruitChestTap <= fruitChestTapInterval) return;

            fruitChestTaps = 0;
            chestKick = 0f;
            UpdateFruitChestProgress(required);
        }

        private IEnumerator RevealFruitOffer()
        {
            SetFruitPose(fruitChest, Vector2.zero, Vector2.one, 0f, 0f);
            SetFruitPose(fruitChestLid, Vector2.zero, Vector2.one, 0f, 1f);
            fruitChestGlow = 0f;
            fruitLidOpen = 0f;
            fruitLidFloorContact = 0f;
            fruitChestTaps = 0;
            chestKick = 0f;
            lastFruitChestTap = double.NegativeInfinity;
            while (!(fruitChest.contentRect.width > 0f && fruitChest.contentRect.height > 0f))
                yield return null;

            Rect art = FruitChestArtRect(fruitChest.contentRect.size);

            const float entranceSeconds = 0.22f;
            double start = Time.realtimeSinceStartupAsDouble;
            while (Time.realtimeSinceStartupAsDouble - start < entranceSeconds)
            {
                float progress = (float)(Time.realtimeSinceStartupAsDouble - start) / entranceSeconds;
                float drop = EaseOut(progress);
                float land = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(0.60f, 1f, progress));
                SetFruitPose(fruitChest, new Vector2(0f, Mathf.Lerp(-100f, 0f, drop) + land * 15f),
                    new Vector2(1f + land * 0.045f, 1f - land * 0.065f), 0f, drop);
                yield return null;
            }

            int required = Mathf.Max(1, fruitChestTapsToOpen);
            fruitChestProgress.Clear();
            for (int i = 0; i < required; i++)
            {
                var step = new VisualElement { pickingMode = PickingMode.Ignore };
                step.AddToClassList("fruit-chest-progress-step");
                fruitChestProgress.Add(step);
            }
            UpdateFruitChestProgress(required);
            fruitChestProgress.RemoveFromClassList("hidden");
            tapFruitChest.RemoveFromClassList("hidden");
            tapFruitChest.Focus();
            while (true)
            {
                double now = Time.realtimeSinceStartupAsDouble;
                ResetExpiredChestTaps(now, required);
                float age = (float)(now - lastFruitChestTap);
                if (fruitChestTaps == required && age >= ChestRattleSeconds * 0.58f) break;

                float charge = (float)fruitChestTaps / required;
                float decay = 1f - Mathf.Clamp01(age / ChestRattleSeconds);
                float wave = age < ChestRattleSeconds ? Mathf.Sin(age * 47f) * decay : 0f;
                float lift = Mathf.Abs(wave) * chestKick;
                float rock = wave * chestKick;
                float press = fruitChestTaps == 0 ? 0f : 1f - Mathf.Clamp01(age / 0.10f);
                SetFruitPose(fruitChest, new Vector2(PixelStep(rock * 13f), -lift * 6f),
                    new Vector2(1f + lift * 0.055f + press * 0.025f, 1f - lift * 0.03f - press * 0.04f), rock * 6f, 1f);
                float breath = FruitChestIdleOpening((float)(Time.realtimeSinceStartupAsDouble - start));
                fruitLidOpen = Mathf.Clamp01(breath * 0.25f + charge * 0.14f + lift * 0.56f);
                SetFruitChestHingePose(art, fruitLidOpen);
                fruitChestGlow = 0.78f * fruitLidOpen;
                fruitChestLight.MarkDirtyRepaint();
                yield return null;
            }

            fruitChestProgress.AddToClassList("hidden");
            fruitOfferRays.RemoveFromClassList("hidden");
            fruitOfferCards.RemoveFromClassList("hidden");
            fruitRayStrength = 0f;
            yield return null;
            while (!(fruitOfferCards.layout.width > 0f && fruitOfferCards.layout.height > 0f &&
                     fruitOfferRays.contentRect.width > 0f && fruitOfferRays.contentRect.height > 0f))
                yield return null;

            art = FruitChestArtRect(fruitChest.contentRect.size);
            Vector2 seam = new(art.center.x, art.yMin + art.height * FruitChestSeam);
            Vector2 size = FruitDeckSize;
            Vector2 worldSeam = fruitChest.LocalToWorld(seam);
            Vector2 launchPoint = fruitOfferCards.WorldToLocal(worldSeam) - size * 0.5f;
            Vector2 rayCenter = fruitOfferRays.WorldToLocal(worldSeam);
            Vector2 raySize = fruitOfferRays.contentRect.size;
            Vector2 sparkOrigin = new(rayCenter.x / Mathf.Max(1f, raySize.x), rayCenter.y / Mathf.Max(1f, raySize.y));
            for (int depth = fruitCards.Count - 1; depth >= 0; depth--)
            {
                FruitOfferCard card = FruitCardAtDepth(depth);
                card.Root.BringToFront();
                ApplyFruitCardPose(card, launchPoint, 0.075f, 0f, 0f);
                card.Edge.SetDepth(depth);
            }
            fruitOfferCards.style.opacity = 1f;

            Color gold = new Color32(255, 192, 99, 255);
            VisualElement[] sparks = CreateFruitSparks(14, gold);
            VisualElement[] lidDust = CreateFruitLidDust();
            Vector2 dustOrigin = fruitOfferSparks.WorldToLocal(fruitChest.LocalToWorld(
                seam + Vector2.Scale(art.size, FruitLidFloorOffset + Vector2.up * 0.035f)));
            Translate lidTranslate = fruitChestLid.style.translate.value;
            Vector2 lidOffset = new(lidTranslate.x.value, lidTranslate.y.value);
            float lidAngle = fruitChestLid.style.rotate.value.angle.value;
            fruitOfferTitle.parent.style.visibility = Visibility.Hidden;
            PlayArrivalSound(0);
            float revealTime = Mathf.Max(0.1f, fruitRevealSeconds);
            start = Time.realtimeSinceStartupAsDouble;
            for (float elapsed = 0f; elapsed < revealTime; elapsed = (float)(Time.realtimeSinceStartupAsDouble - start))
            {
                float progress = elapsed / revealTime;
                float open = EaseOut(Mathf.InverseLerp(0f, 0.10f, progress));
                float impact = 1f - EaseOut(Mathf.InverseLerp(0f, 0.12f, progress));
                SetFruitPose(fruitChest, Vector2.up * (art.height * 0.055f * impact),
                    new Vector2(1f + impact * 0.020f, 1f - impact * 0.065f), 0f, 1f);
                SetFruitChestLidFlight(art, progress, lidOffset, lidAngle);
                AnimateFruitLidDust(lidDust, dustOrigin, art.width,
                    Mathf.InverseLerp(FruitLidTouchdown, FruitLidTouchdown + 0.30f, progress));
                fruitLidOpen = Mathf.Max(0.07f, open);
                fruitChestGlow = 1f - Mathf.InverseLerp(0.23f, 0.73f, progress);
                fruitChestLight.MarkDirtyRepaint();
                SetFruitRays(rayCenter, gold, progress, 1f - Mathf.InverseLerp(0.19f, 0.63f, progress));

                for (int depth = 0; depth < fruitCards.Count; depth++)
                {
                    FruitOfferCard card = FruitCardAtDepth(depth);
                    float side = depth == 1 ? -1f : 1f;
                    Vector2 landing = FruitCardOffset(depth);
                    float launch = Mathf.InverseLerp(0.095f + depth * 0.017f, 0.92f, progress);
                    float flight = 1f - Mathf.Pow(1f - launch, 5f);
                    float arc = Mathf.Sin(launch * Mathf.PI);
                    float orbit = launch * Mathf.PI * 4f + depth * 2.09f;
                    Vector2 offset = Vector2.Lerp(launchPoint, landing, flight) +
                        new Vector2(Mathf.Sin(orbit) * size.x * 0.40f * side,
                            -size.y * (0.26f + Mathf.Cos(orbit) * 0.035f)) * arc;
                    float scale = Mathf.Lerp(0.075f, FruitCardScale(depth), flight);
                    float angle = FruitCardTilt(depth) * flight + side * 24f * Mathf.Sin(orbit) * arc;
                    float spin = Mathf.Cos(Mathf.Lerp(Mathf.PI, Mathf.PI * 6f, Mathf.SmoothStep(0f, 1f, launch)));
                    SetFruitCardFace(card, spin > 0f);
                    SetFruitPose(card.Root, offset, new Vector2(scale * Mathf.Max(0.07f, Mathf.Abs(spin)), scale),
                        angle, Mathf.Clamp01(launch * 18f));
                    float cardImpact = Mathf.Clamp01(arc * 1.6f);
                    card.Edge.SetImpact(cardImpact);
                    card.LaunchFlash.style.opacity = Mathf.SmoothStep(0f, 0.90f, Mathf.Clamp01(launch * 30f)) *
                        (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.09f, 0.44f, launch)));
                }

                if (progress >= 0.65f)
                    SetFruitCardFocus(FruitCardAtDepth(0).Edge.Accent, Mathf.InverseLerp(0.65f, 1f, progress));
                AnimateFruitSparks(sparks, sparkOrigin, Mathf.Clamp01(progress * 1.65f), 0.61f);
                yield return null;
            }

            fruitOfferSparks.Clear();
            fruitOfferRays.AddToClassList("hidden");
            fruitOfferRoutine = null;
            ShowFruitCards();
        }

        private void SetFruitChestHingePose(Rect art, float opening)
        {
            // The back corner of the lid sits on the chest at (121, 36) in the 128 x 88 art.
            Vector2 hinge = art.position + Vector2.Scale(art.size, new Vector2(121f / 128f, 36f / 88f));
            Vector2 pivot = 0.48f * fruitChest.contentRect.size;
            Vector2 lever = hinge - pivot;
            float angle = 8f * opening;
            float radians = angle * Mathf.Deg2Rad;
            float sin = Mathf.Sin(radians);
            float cos = Mathf.Cos(radians);
            Vector2 rotated = new(lever.x * cos - lever.y * sin, lever.x * sin + lever.y * cos);
            SetFruitPose(fruitChestLid, lever - rotated, Vector2.one, angle, 1f);
        }

        private void SetFruitChestLidFlight(Rect art, float progress, Vector2 initialOffset = default, float initialAngle = 0f)
        {
            const float stop = FruitLidTouchdown + 0.13f;
            float airTime = Mathf.InverseLerp(0f, FruitLidTouchdown, progress);
            float skid = Mathf.InverseLerp(FruitLidTouchdown, stop, progress);
            float lift = initialOffset.y / Mathf.Max(1f, art.height);

            // Interpolate vertical velocity through the apex to keep acceleration constant.
            float upSpeed = Mathf.Sqrt(Mathf.Max(0f, fruitLidLaunchHeight + lift));
            float downSpeed = Mathf.Sqrt(fruitLidLaunchHeight + FruitLidFloorOffset.y);
            float vertical = Mathf.Lerp(-upSpeed, downSpeed, airTime);
            float height = vertical * vertical - fruitLidLaunchHeight - 0.19f * skid * (1f - skid);
            float distance = 0.86f * airTime + 0.14f * skid * (2f - skid);
            float scale = Mathf.Lerp(1f, 0.72f, airTime);
            float bank = Mathf.Sin(airTime * Mathf.PI * 2f) * (1f - airTime * 0.28f);
            float tilt = Mathf.Lerp(initialAngle, 3f, airTime) - 31f * bank - 18f * skid * (1f - skid);
            float depthScale = 1f - 0.20f * Mathf.Abs(bank) - 0.04f * skid;
            fruitLidFloorContact = Mathf.InverseLerp(FruitLidFloorOffset.y - 0.22f, FruitLidFloorOffset.y, height);
            float x = Mathf.Lerp(initialOffset.x, art.width * FruitLidFloorOffset.x, distance);
            SetFruitPose(fruitChestLid, new Vector2(x, art.height * height),
                new Vector2(scale, scale * depthScale), tilt, 1f);
        }

        private VisualElement[] CreateFruitLidDust()
        {
            var puffs = new VisualElement[7];
            for (int i = 0; i < puffs.Length; i++)
            {
                var puff = new VisualElement { pickingMode = PickingMode.Ignore };
                puff.AddToClassList("fruit-lid-dust");
                fruitOfferSparks.Add(puff);
                puffs[i] = puff;
            }
            return puffs;
        }

        private static void AnimateFruitLidDust(VisualElement[] puffs, Vector2 origin, float chestWidth, float progress)
        {
            for (int i = 0; i < puffs.Length; i++)
            {
                float direction = (2f * i / (puffs.Length - 1)) - 1f;
                float t = Mathf.Clamp01((progress - Mathf.Abs(direction) * 0.06f) / 0.94f);
                float spread = EaseOut(t);
                float size = chestWidth * (0.11f + (i % 3) * 0.024f) * Mathf.Lerp(0.46f, 1.3f, spread);
                Vector2 center = origin + new Vector2(chestWidth * direction * (0.10f + 0.27f * spread),
                    -size * (0.35f + Mathf.Lerp(0.72f, 0.18f, Mathf.Abs(direction)) * spread));
                VisualElement puff = puffs[i];
                puff.style.width = size;
                puff.style.height = size * 0.68f;
                puff.style.left = PixelStep(center.x - size * 0.5f);
                puff.style.top = PixelStep(center.y - size * 0.34f);
                float fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.20f, 1f, t));
                puff.style.opacity = Mathf.SmoothStep(0f, 0.94f, Mathf.InverseLerp(0f, 0.15f, t)) * fade;
            }
        }

        private void UpdateFruitChestProgress(int required)
        {
            for (int i = 0; i < fruitChestProgress.childCount; i++)
                fruitChestProgress[i].EnableInClassList("is-filled", i < fruitChestTaps);
            tapFruitChest.tooltip = $"상자 두드리기 {fruitChestTaps} / {required}";
        }

        private static Rect FruitChestLayout(Vector2 cabinSize)
        {
            float width = Mathf.Min(cabinSize.x * (128f / 150f), cabinSize.y * (88f / 267f) * FruitChestAspect);
            float height = width / FruitChestAspect;
            return new Rect(Mathf.Round((cabinSize.x - width) * 0.5f),
                Mathf.Round(cabinSize.y * FruitChestFloor - height), width, height);
        }

        private void OnFruitOfferStageGeometryChanged(GeometryChangedEvent evt)
        {
            if (evt.newRect.width <= 0f || evt.newRect.height <= 0f) return;
            Vector2 cabinSize = fruitOffer.layout.size;
            Vector2 origin = fruitOffer.ChangeCoordinatesTo(fruitOfferStage, Vector2.zero);
            Rect chest = FruitChestLayout(cabinSize);
            fruitChest.style.left = chest.x;
            fruitChest.style.top = chest.y;
            fruitChest.style.width = chest.width;
            fruitChest.style.height = chest.height;
            tapFruitChest.style.left = Mathf.Round(origin.x + chest.x);
            tapFruitChest.style.top = Mathf.Round(origin.y + chest.y);
            tapFruitChest.style.width = chest.width;
            tapFruitChest.style.height = chest.height;
            if (fruitOfferPhase != FruitOfferPhase.Opening)
                SetFruitChestLidFlight(FruitChestArtRect(chest.size), 1f);
            fruitChestProgress.style.left = Mathf.Round(origin.x + chest.x);
            fruitChestProgress.style.top = Mathf.Round(origin.y + cabinSize.y * (FruitChestFloor + 12f / 267f));
            fruitChestProgress.style.width = chest.width;
            fruitChestProgress.style.height = 36f;
        }

        private IEnumerator AnimateFruitCardTurn()
        {
            FruitOfferCard incoming = FruitCardAtDepth(1);
            float duration = Mathf.Max(0.1f, fruitTurnSeconds);
            int lastDepth = fruitCards.Count - 1;
            bool incomingOnTop = false;
            const float outgoingLightEnd = 0.76f;
            const float incomingLightStart = 0.20f;
            PlayRevealSound(arrivalSound, 1.28f, 0.32f);

            // The rightmost card crosses behind the other two.
            if (lastDepth == 2) FruitCardAtDepth(2).Root.SendToBack();
            double start = Time.realtimeSinceStartupAsDouble;
            for (float elapsed = 0f; elapsed < duration; elapsed = (float)(Time.realtimeSinceStartupAsDouble - start))
            {
                float progress = elapsed / duration;
                float slide = Mathf.SmoothStep(0f, 1f, progress);
                float arc = Mathf.Sin(progress * Mathf.PI);
                if (!incomingOnTop && progress >= 0.38f)
                {
                    incoming.Root.BringToFront();
                    incomingOnTop = true;
                }
                float fadeOut = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, outgoingLightEnd, progress));
                float fadeIn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(incomingLightStart, 1f, progress));
                FruitCardHalo outgoingLight = default;
                FruitCardHalo incomingLight = default;
                for (int depth = 0; depth <= lastDepth; depth++)
                {
                    FruitOfferCard card = FruitCardAtDepth(depth);
                    int nextDepth = depth == 0 ? lastDepth : depth - 1;
                    Vector2 at = Vector2.Lerp(FruitCardOffset(depth), FruitCardOffset(nextDepth), slide);
                    at.y -= arc * (depth == 2 ? 125f : depth == 1 ? 26f : -24f);
                    float scale = Mathf.Lerp(FruitCardScale(depth), FruitCardScale(nextDepth), slide);
                    if (depth == 2) scale -= 0.12f * arc;
                    float angle = Mathf.Lerp(FruitCardTilt(depth), FruitCardTilt(nextDepth), slide);
                    ApplyFruitCardPose(card, at, scale, angle, 1f);
                    if (depth == 0)
                        outgoingLight = new FruitCardHalo(card.Edge.Accent, fadeOut, at, scale, angle);
                    else if (depth == 1)
                        incomingLight = new FruitCardHalo(card.Edge.Accent, fadeIn, at, scale, angle);
                }
                SetFruitCardHalos(outgoingLight, incomingLight);
                incoming.Edge.SetImpact(fadeIn * (1f - fadeIn) * 1.7f);
                yield return null;
            }

            frontFruitCard = (frontFruitCard + 1) % fruitCards.Count;
            fruitOfferRoutine = null;
            ShowFruitCards();
        }

        private IEnumerator ConfirmFruitCard()
        {
            FruitOfferCard winner = FruitCardAtDepth(0);
            soldSealShine = 0f;
            Color accent = winner.Edge.Accent;
            fruitOfferCaption.text = string.Empty;
            winner.Pick.style.visibility = Visibility.Hidden;
            Vector2 stampOffset = new(
                Random.Range(-1f, 1f) * fruitStampPositionJitter.x,
                Random.Range(-1f, 1f) * fruitStampPositionJitter.y);
            const float stampStart = 0.12f;
            const float stampImpact = 0.30f;
            const float fadeSeconds = 0.24f;
            float fadeStart = stampImpact + fruitStampRecoilSeconds;
            float duration = fadeStart + fadeSeconds;
            bool stamped = false;
            double start = Time.realtimeSinceStartupAsDouble;
            for (float elapsed = 0f; elapsed < duration; elapsed = (float)(Time.realtimeSinceStartupAsDouble - start))
            {
                if (elapsed >= stampStart)
                {
                    winner.SoldStamp.RemoveFromClassList("hidden");
                    float approach = Mathf.InverseLerp(stampStart, stampImpact, elapsed);
                    float press = approach * approach * approach;
                    float impactAge = Mathf.Max(0f, elapsed - stampImpact);
                    float recoil = Mathf.Clamp01(impactAge / fruitStampRecoilSeconds);
                    if (!stamped && elapsed >= stampImpact)
                    {
                        stamped = true;
                        PlayRevealSound(promotionSound, 0.72f, 0.95f);
                    }
                    float squash = stamped ? 1f - Mathf.SmoothStep(0f, 1f, impactAge / 0.15f) : 0f;
                    SetFruitPose(winner.SoldStamp, stampOffset + new Vector2(0f, -142f * (1f - press)),
                        new Vector2(Mathf.Lerp(1.59f, 1f, press) + squash * 0.09f,
                            Mathf.Lerp(1.59f, 1f, press) - squash * 0.16f), -9f,
                        Mathf.SmoothStep(0f, 0.85f, approach * 2f));
                    float zoom = stamped
                        ? 1f + fruitStampImpactZoom * (1f - Mathf.SmoothStep(0f, 1f, impactAge / 0.32f))
                        : 1f + fruitStampImpactZoom * 0.25f * press;
                    fruitOfferPanel.style.scale = new Scale(new Vector3(zoom, zoom, 1f));
                    if (stamped)
                    {
                        soldSealShine = 1f - Mathf.SmoothStep(0f, 1f, impactAge / fruitStampRecoilSeconds);
                        winner.SoldStamp.MarkDirtyRepaint();
                        float dim = Mathf.SmoothStep(0f, 0.26f, impactAge / 0.16f);
                        for (int depth = 1; depth < fruitCards.Count; depth++)
                            FruitCardAtDepth(depth).ConfirmShade.style.opacity = dim;
                        float phase = impactAge * 13f * Mathf.PI * 2f;
                        float tail = Mathf.Exp(-impactAge * 9f) * (1f - Mathf.SmoothStep(0.65f, 1f, recoil));
                        float amplitude = fruitStampShakePixels * tail;
                        fruitOfferPanel.style.translate = new Translate(Mathf.Sin(phase * 0.68f) * amplitude * 0.25f,
                            Mathf.Cos(phase) * amplitude, 0f);
                        winner.Edge.SetImpact(squash * 0.98f);
                    }
                }

                // The press lights the card first. The stamp lands after the light has spread.
                float flash = Mathf.Exp(-elapsed * 19f);
                float bloom = EaseOut(Mathf.InverseLerp(0f, 0.15f, elapsed)) *
                    (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 0.46f, elapsed)));
                SetFruitCardHalos(new FruitCardHalo(accent, 1f, Vector2.zero, 1f, 0f, flash, bloom));
                float fade = Mathf.InverseLerp(fadeStart, duration, elapsed);
                fruitOffer.style.opacity = 1f - Mathf.SmoothStep(0f, 1f, fade);
                yield return null;
            }

            fruitOfferRoutine = null;
            ResetFruitOffer();
            SetResultOpen(false);
        }

        private static readonly string[] SoldFruitEmblem =
        {
            "..........xxxxx....",
            ".........x....xx...",
            ".........x..xxx....",
            ".........xx........",
            ".....xxxxx.xxxx....",
            "...xx..........xx..",
            "..xx..xxxx......xx.",
            ".xx..xx..xx......xx",
            ".x...x.xx.x.......x",
            ".x...xx...x..xxx..x",
            ".x....xxxx..xx.xx.x",
            ".x.........xx..x.xx",
            ".xx...xxx...xxxx.xx",
            "..xx.xx.xx......xx.",
            "...xxx...x....xxx..",
            ".....xxxxxxxxxx...."
        };

        private static readonly string[] SoldSealWord =
        {
            ".xxxx..xxx..xx....xxxx.",
            "xx....xx.xx.xx....xx.xx",
            "xx....xx.xx.xx....xx.xx",
            ".xxx..xx.xx.xx....xx.xx",
            "...xx.xx.xx.xx....xx.xx",
            "...xx.xx.xx.xx....xx.xx",
            "xxxx...xxx..xxxxx.xxxx."
        };

        private float soldSealShine;

        private void DrawFruitSoldSeal(MeshGenerationContext context)
        {
            const int grid = 56;
            Rect area = context.visualElement.contentRect;
            float unit = Mathf.Min(area.width, area.height) / grid;
            if (unit < 0.5f) return;

            Vector2 origin = area.center - Vector2.one * (grid * unit * 0.5f);
            var painter = context.painter2D;
            Color ink = Color.Lerp(new Color32(176, 53, 45, 255),
                new Color32(255, 219, 157, 255), soldSealShine * 0.92f);
            var darkInk = new Color32(76, 24, 25, 255);
            if (soldSealShine > 0f)
            {
                Color glow = new(1f, 0.62f, 0.29f, soldSealShine * 0.28f);
                float spread = unit * 1.4f;
                foreach (Vector2 direction in new[] { Vector2.up, Vector2.down, Vector2.left, Vector2.right })
                    PaintSealRings(painter, origin + direction * spread, unit, grid, glow);
            }
            PaintSealRings(painter, origin + Vector2.one * unit * 0.6f, unit, grid, darkInk);
            PaintSealRings(painter, origin, unit, grid, ink);
            PaintSealBorderOrnaments(painter, origin, unit, grid, ink);

            float emblemUnit = 1.54f * unit;
            Vector2 emblemOrigin = origin + new Vector2((grid * unit - SoldFruitEmblem[0].Length * emblemUnit) * 0.5f, 8f * unit);
            PaintFruitPixelGlyph(painter, SoldFruitEmblem, emblemOrigin + Vector2.one * unit * 0.40f, emblemUnit, darkInk);
            PaintFruitPixelGlyph(painter, SoldFruitEmblem, emblemOrigin, emblemUnit, ink);

            float letterUnit = unit * 1.35f;
            Vector2 wordOrigin = origin + new Vector2((grid * unit - SoldSealWord[0].Length * letterUnit) * 0.5f, 36f * unit);
            PaintFruitPixelGlyph(painter, SoldSealWord, wordOrigin + Vector2.up * letterUnit * 0.45f, letterUnit, darkInk);
            PaintFruitPixelGlyph(painter, SoldSealWord, wordOrigin, letterUnit, ink);
        }

        private static void PaintFruitPixelGlyph(Painter2D painter, string[] rows, Vector2 origin, float unit, Color ink)
        {
            for (int y = 0; y < rows.Length; y++)
                for (int x = 0; x < rows[y].Length; x++)
                    if (rows[y][x] == 'x')
                        PaintSealPixels(painter, origin + new Vector2(x, y) * unit, Vector2.one * unit, ink);
        }

        private static void PaintSealBorderOrnaments(Painter2D painter, Vector2 origin, float unit, int grid, Color ink)
        {
            Vector2 center = origin + Vector2.one * (grid * unit * 0.5f);
            for (int i = 0; i < 12; i++)
            {
                float angle = i * Mathf.PI / 6f;
                Vector2 axis = new(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 point = center + axis * (23f * unit);
                if (i % 3 == 0)
                {
                    PaintSealPixels(painter, point - new Vector2(0.5f, 2.5f) * unit, new Vector2(1f, 5f) * unit, ink);
                    PaintSealPixels(painter, point - new Vector2(2.5f, 0.5f) * unit, new Vector2(5f, 1f) * unit, ink);
                    PaintSealPixels(painter, point - Vector2.one * (1.5f * unit), Vector2.one * (3f * unit), ink);
                }
                else
                {
                    PaintSealPixels(painter, point - Vector2.one * unit, Vector2.one * (2f * unit), ink);
                }
            }
        }

        private static void PaintSealRings(Painter2D painter, Vector2 origin, float unit, int grid, Color color)
        {
            float center = (grid - 1) * 0.5f;
            for (int y = 0; y < grid; y++)
            {
                int start = -1;
                for (int x = 0; x <= grid; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float distance = dx * dx + dy * dy;
                    bool outer = distance >= 24.15f * 24.15f && distance <= 26f * 26f;
                    bool inner = distance >= 20.5f * 20.5f && distance <= 21.7f * 21.7f &&
                        (y < 32 || Mathf.Abs(dx) > 16f);
                    bool worn = (x * 13 + y * 7) % 37 == 0 ||
                        (dx > 0f && dy < -11f && dy > -14f) || (dx < 0f && dy > 15f && dy < 17f);
                    bool filled = x < grid && (outer || inner) && !worn;

                    if (filled && start < 0) start = x;
                    if (filled || start < 0) continue;
                    PaintSealPixels(painter, origin + new Vector2(start, y) * unit, new Vector2(x - start, 1f) * unit, color);
                    start = -1;
                }
            }
        }

        private static void PaintSealPixels(Painter2D painter, Vector2 point, Vector2 size, Color color)
        {
            painter.fillColor = color;
            painter.BeginPath();
            painter.MoveTo(point);
            painter.LineTo(point + new Vector2(size.x, 0f));
            painter.LineTo(point + size);
            painter.LineTo(point + new Vector2(0f, size.y));
            painter.ClosePath();
            painter.Fill();
        }

        private Vector2 FruitCardOffset(int depth)
        {
            if (depth == 0) return Vector2.zero;
            Vector2 size = FruitDeckSize;
            return new Vector2(size.x * (depth == 1 ? -0.48f : 0.48f), -size.y * 0.032f);
        }

        private Vector2 FruitDeckSize => fruitOfferCards.layout.width > 0f && fruitOfferCards.layout.height > 0f
            ? fruitOfferCards.layout.size : new Vector2(600f, 960f);

        private static float FruitCardScale(int depth) => depth == 0 ? 1f : 0.76f;
        private static float FruitCardTilt(int depth) => depth == 0 ? 0f : depth == 1 ? -2.5f : 2.5f;
        private static float EaseOut(float t) => 1f - (1f - t) * (1f - t) * (1f - t);

        private void SetFruitCardFocus(Color accent, float strength)
        {
            SetFruitCardHalos(new FruitCardHalo(accent, strength, Vector2.zero, 1f, 0f));
        }

        private void SetFruitCardHalos(FruitCardHalo current, FruitCardHalo arriving = default)
        {
            fruitOffer.AddToClassList("fruit-offer-focused");
            fruitHalo = current;
            arrivingFruitHalo = arriving;
            fruitOfferHalo.EnableInClassList("hidden", current.Strength <= 0f && arriving.Strength <= 0f);
            fruitOfferHalo.MarkDirtyRepaint();
        }

        private void AnimateFruitCardArt()
        {
            fruitCabinLantern.MarkDirtyRepaint();
            float time = Time.unscaledTime;
            for (int i = 0; i < fruitCards.Count; i++)
            {
                FruitOfferCard card = fruitCards[i];
                if (card.Face.ClassListContains("hidden")) continue;

                float phase = time * 2.2f + i * 1.4f;
                float sway = Mathf.Sin(phase);
                float rise = Mathf.Cos(phase);
                card.Art.style.translate = new Translate(Mathf.Round(sway * 5f), Mathf.Round(rise * 11f), 0f);
                card.Backdrop.style.translate = new Translate(-sway * 7f, -rise * 5f, 0f);
                if (card.Fruit.OfferCardEffect != null)
                {
                    card.Effect.style.opacity = 0.84f + rise * 0.16f;
                    card.Effect.style.translate = new Translate(rise * 10f, -sway * 9f, 0f);
                }
            }
            if (fruitHalo.Strength > 0f || arrivingFruitHalo.Strength > 0f)
                fruitOfferHalo.MarkDirtyRepaint();
        }

        private void DrawFruitOfferHalo(MeshGenerationContext context)
        {
            Rect bounds = context.visualElement.contentRect;
            if (bounds.width <= 0f || bounds.height <= 0f) return;
            DrawFruitCardHalo(context, bounds, fruitHalo);
            DrawFruitCardHalo(context, bounds, arrivingFruitHalo);
        }

        private void DrawFruitCardHalo(MeshGenerationContext context, Rect bounds, FruitCardHalo halo)
        {
            if (halo.Strength <= 0f) return;
            float time = Time.unscaledTime;
            float pulse = (0.94f + 0.06f * Mathf.Sin(time * 2.2f)) * halo.Strength;
            Vector2 center = bounds.center + halo.Offset;
            Vector2 cardHalf = FruitDeckSize * (0.5f * halo.Scale);
            float baseSpread = Mathf.Min(bounds.width * 0.19f, bounds.height * 0.26f) * halo.Scale;
            float spread = baseSpread * (1f + halo.Bloom * 0.48f);
            Color baseColor = Color.Lerp(halo.Color, new Color32(158, 113, 68, 255), 0.20f);
            Quaternion rotation = Quaternion.Euler(0f, 0f, halo.Angle);
            DrawCardEdgeLight(context, center, cardHalf, spread, baseColor, pulse + halo.Bloom * 0.55f,
                rotation, time);
            if (halo.Flash > 0.015f)
            {
                Color flashColor = Color.Lerp(halo.Color, Color.white, 0.88f);
                DrawCardEdgeLight(context, center, cardHalf, baseSpread * 0.95f,
                    flashColor, halo.Flash * 2.75f, rotation);
            }

            var painter = context.painter2D;
            for (int i = 0; i < 12; i++)
            {
                float drift = Mathf.Repeat(time * (0.19f + i % 4 * 0.025f) + i * 0.143f, 1f);
                float side = i % 2 == 0 ? -1f : 1f;
                Vector2 sparkOffset = new(side * (cardHalf.x + spread * (0.10f + i % 5 * 0.08f)),
                    cardHalf.y * (0.92f - drift * 1.92f));
                Vector2 at = center + (Vector2)(rotation * sparkOffset);
                float alpha = Mathf.Sin(drift * Mathf.PI) * pulse * 0.54f;
                Color sparkColor = Color.Lerp(halo.Color, Color.white, 0.25f + i % 3 * 0.10f);
                sparkColor.a = Mathf.Clamp01(alpha);
                painter.fillColor = sparkColor;
                float size = i % 4 == 0 ? 7f : 3f;
                painter.BeginPath();
                painter.MoveTo(at + Vector2.up * size);
                painter.LineTo(at + Vector2.right * (size * 0.62f));
                painter.LineTo(at + Vector2.down * size);
                painter.LineTo(at + Vector2.left * (size * 0.62f));
                painter.ClosePath();
                painter.Fill();
            }
        }

        private static void DrawCardEdgeLight(MeshGenerationContext context, Vector2 center, Vector2 cardHalf,
            float spread, Color outerColor, float pulse, Quaternion rotation, float flowTime = -1f)
        {
            const int rings = 12;
            const int overlapRings = 2;
            const int totalRings = rings + overlapRings;
            const int cornerSteps = 8;
            const int perimeter = 4 * (cornerSteps + 1);
            float overlap = Mathf.Min(cardHalf.x, cardHalf.y) * 0.12f;
            float innerCorner = Mathf.Min(cardHalf.x * 0.20f, cardHalf.y * 0.12f);
            int centerIndex = (totalRings + 1) * perimeter;
            MeshWriteData mesh = context.Allocate(centerIndex + 1, totalRings * perimeter * 6 + perimeter * 3);
            for (int ring = 0; ring <= totalRings; ring++)
            {
                float progress = (ring - overlapRings) / (float)rings;
                float t = Mathf.Max(0f, progress);
                float distance = ring < overlapRings ? overlap * (ring / (float)overlapRings - 1f) : spread * t;
                float falloff = 1f - t;
                float alpha = pulse * (0.35f * Mathf.Pow(falloff, 4f) + 0.08f * falloff * falloff);
                Color baseTint = Color.Lerp(Color.Lerp(outerColor, Color.white, 0.42f), outerColor, Mathf.Sqrt(t));
                for (int corner = 0; corner < 4; corner++)
                {
                    float side = corner < 2 ? 1f : -1f;
                    float vertical = corner == 0 || corner == 3 ? -1f : 1f;
                    Vector2 cornerCenter = new Vector2(side * (cardHalf.x - innerCorner),
                        vertical * (cardHalf.y - innerCorner));
                    for (int step = 0; step <= cornerSteps; step++)
                    {
                        float angle = (corner - 1f + step / (float)cornerSteps) * Mathf.PI * 0.5f;
                        float flow = 0f;
                        if (flowTime >= 0f)
                        {
                            float phase = angle * 2f - flowTime * 1.7f;
                            float crest = 0.5f + 0.5f * Mathf.Cos(phase);
                            flow = crest * crest;
                        }
                        Color tint = Color.Lerp(baseTint, Color.white, flow * falloff * 0.22f);
                        tint.a = Mathf.Clamp01(alpha * (flowTime < 0f ? 1f : 0.71f + flow * 0.78f));
                        float flowingDistance = distance + Mathf.Max(0f, distance) * flow * 0.38f;
                        Vector2 localPoint = cornerCenter + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) *
                            (innerCorner + flowingDistance);
                        Vector2 point = center + (Vector2)(rotation * localPoint);
                        mesh.SetNextVertex(new Vertex { position = new Vector3(point.x, point.y, Vertex.nearZ), tint = tint });
                    }
                }
            }

            // The frame is inset from the rounded glow outline. Fill behind its cut-in corners.
            Color centerTint = Color.Lerp(outerColor, Color.white, 0.42f);
            centerTint.a = Mathf.Clamp01(pulse * 0.43f);
            mesh.SetNextVertex(new Vertex { position = new Vector3(center.x, center.y, Vertex.nearZ), tint = centerTint });
            for (int i = 0; i < perimeter; i++)
            {
                mesh.SetNextIndex((ushort)centerIndex);
                mesh.SetNextIndex((ushort)i);
                mesh.SetNextIndex((ushort)((i + 1) % perimeter));
            }

            for (int ring = 0; ring < totalRings; ring++)
            {
                int inner = ring * perimeter;
                int outer = inner + perimeter;
                for (int i = 0; i < perimeter; i++)
                {
                    int next = (i + 1) % perimeter;
                    mesh.SetNextIndex((ushort)(inner + i));
                    mesh.SetNextIndex((ushort)(outer + i));
                    mesh.SetNextIndex((ushort)(outer + next));
                    mesh.SetNextIndex((ushort)(inner + i));
                    mesh.SetNextIndex((ushort)(outer + next));
                    mesh.SetNextIndex((ushort)(inner + next));
                }
            }
        }

        private static void ApplyFruitCardPose(FruitOfferCard card, Vector2 offset, float scale, float angle,
            float opacity) => SetFruitPose(card.Root, offset, Vector2.one * scale, angle, opacity);

        private static void SetFruitPose(VisualElement element, Vector2 offset, Vector2 scale, float angle, float opacity)
        {
            element.style.translate = new Translate(offset.x, offset.y, 0f);
            element.style.scale = new Scale(new Vector3(scale.x, scale.y, 1f));
            element.style.rotate = new Rotate(new Angle(angle, AngleUnit.Degree));
            element.style.opacity = opacity;
        }

        private VisualElement[] CreateFruitSparks(int count, Color accent)
        {
            var particles = new VisualElement[count];
            for (int i = 0; i < count; i++)
            {
                var spark = new VisualElement { pickingMode = PickingMode.Ignore };
                spark.AddToClassList("fruit-offer-spark");
                spark.style.width = i % 4 == 0 ? 12 : 6;
                spark.style.height = i % 4 == 0 ? 5 : 6;
                spark.style.backgroundColor = Color.Lerp(accent, Color.white, i % 3 * 0.31f);
                spark.style.opacity = 0f;
                fruitOfferSparks.Add(spark);
                particles[i] = spark;
            }

            return particles;
        }

        private void AnimateFruitSparks(VisualElement[] sparks, Vector2 origin, float progress, float intensity)
        {
            Rect area = fruitOfferSparks.contentRect;
            Vector2 center = Vector2.Scale(area.size, origin);
            for (int i = 0; i < sparks.Length; i++)
            {
                float t = Mathf.Clamp01((progress - i % 4 * 0.032f) / 0.87f);
                float distance = EaseOut(t) * area.width * intensity * (0.16f + i % 6 * 0.027f);
                float angle = i * 2.4f;
                Vector2 offset = new Vector2(Mathf.Cos(angle) * distance, Mathf.Sin(angle) * distance * 0.68f -
                    t * area.height * 0.12f * intensity);
                var spark = sparks[i];
                spark.style.left = PixelStep(center.x + offset.x);
                spark.style.top = PixelStep(center.y + offset.y);
                spark.style.opacity = Mathf.Clamp01(t * 18f) * (1f - t) * Mathf.Min(1f, intensity + 0.18f);
            }
        }

        private static Rect FruitChestArtRect(Vector2 size)
        {
            float width = Mathf.Min(size.x, size.y * FruitChestAspect);
            float height = width / FruitChestAspect;
            return new Rect((size.x - width) * 0.5f, (size.y - height) * 0.5f, width, height);
        }

        private static float FruitChestIdleOpening(float elapsed)
        {
            float phase = Mathf.Repeat(elapsed, 1.65f);
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.22f, 0.55f, phase)) *
                (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.65f, 1.02f, phase)));
        }

        private void DrawFruitChestLight(MeshGenerationContext context)
        {
            Rect art = FruitChestArtRect(context.visualElement.contentRect.size);
            if (art.width < 1f || fruitLidOpen < 0.005f) return;

            Vector2 seam = new(art.center.x, art.y + art.height * FruitChestSeam);
            float opening = Mathf.Clamp01(fruitLidOpen);
            // The front and lid sprites leave an opening between them when the lid lifts.
            var painter = context.painter2D;
            float rise = art.height * (0.025f + 0.07f * opening);
            painter.fillColor = new Color32(24, 22, 20, 255);
            painter.BeginPath();
            painter.MoveTo(new Vector2(art.x + art.width * 0.055f, seam.y + art.height * 0.04f));
            painter.LineTo(new Vector2(art.x + art.width * 0.065f, seam.y - rise * 0.50f));
            painter.LineTo(new Vector2(art.x + art.width * 0.23f, seam.y - rise));
            painter.LineTo(new Vector2(art.x + art.width * 0.92f, seam.y - rise));
            painter.LineTo(new Vector2(art.x + art.width * 0.965f, seam.y - rise * 0.72f));
            painter.LineTo(new Vector2(art.x + art.width * 0.965f, seam.y - art.height * 0.02f));
            painter.LineTo(new Vector2(art.x + art.width * 0.79f, seam.y + art.height * 0.042f));
            painter.ClosePath();
            painter.Fill();

            Vector2 lidShadow = new(art.center.x + art.width * FruitLidFloorOffset.x,
                seam.y + art.height * (FruitLidFloorOffset.y + 0.025f));
            DrawSoftFruitLight(context, lidShadow, new Vector2(art.width * 0.37f, art.height * 0.065f),
                new Color32(9, 9, 8, 255), fruitLidFloorContact * 0.88f, 0.08f);

            var amber = new Color(1f, 0.55f, 0.24f);
            var cream = new Color(1f, 0.90f, 0.64f);
            DrawSoftFruitLight(context, seam, new Vector2(art.width * 0.46f, art.height * (0.09f + opening * 0.29f)),
                amber, fruitChestGlow * 0.52f);
            DrawSoftFruitLight(context, seam - Vector2.up * (art.height * 0.035f * opening),
                new Vector2(art.width * 0.33f, art.height * (0.016f + opening * 0.067f)), cream,
                fruitChestGlow * 0.82f);
        }

        private void SetFruitRays(Vector2 center, Color color, float progress, float strength)
        {
            fruitRayCenter = center;
            fruitRayColor = color;
            fruitRayProgress = progress;
            fruitRayStrength = strength;
            fruitOfferRays.MarkDirtyRepaint();
        }

        private void DrawFruitRevealRays(MeshGenerationContext context)
        {
            if (fruitRayStrength <= 0.01f) return;

            float width = context.visualElement.contentRect.width;
            float spread = EaseOut(Mathf.InverseLerp(0f, 0.57f, fruitRayProgress));
            float flash = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.035f, 0.32f, fruitRayProgress));
            Color light = Color.Lerp(fruitRayColor, Color.white, 0.63f);
            DrawSoftFruitLight(context, fruitRayCenter + Vector2.up * (width * spread * 0.052f),
                new Vector2(0.30f + 0.13f * spread, 0.16f + 0.16f * spread) * width,
                fruitRayColor, fruitRayStrength * (0.38f + 0.15f * flash));
            DrawSoftFruitLight(context, fruitRayCenter, new Vector2(0.16f, 0.072f) * width,
                light, fruitRayStrength * flash * 0.88f);
            for (int i = 0; i < 3; i++)
            {
                float angle = Mathf.Lerp(-2.50f, -0.64f, i / 2f);
                Vector2 direction = new(Mathf.Cos(angle), Mathf.Sin(angle));
                float length = width * (0.13f + spread * 0.24f);
                DrawSoftFruitLight(context, fruitRayCenter + direction * (length * 0.42f),
                    new Vector2(length * 0.57f, width * 0.031f),
                    light, fruitRayStrength * flash * 0.25f, angle);
            }
        }

        private static void DrawFruitCardLaunchFlash(MeshGenerationContext context)
        {
            Rect area = context.visualElement.contentRect;
            if (area.width < 1f || area.height < 1f) return;

            Color light = new(1f, 0.82f, 0.48f);
            DrawSoftFruitLight(context, area.position + Vector2.Scale(area.size, new Vector2(0.31f, 0.18f)),
                new Vector2(area.width * 0.46f, area.height * 0.12f), light, 0.46f, -0.24f);
            DrawSoftFruitLight(context, area.position + Vector2.Scale(area.size, new Vector2(0.76f, 0.84f)),
                new Vector2(area.width * 0.24f, area.height * 0.08f), light, 0.33f, -0.14f);
        }

        private static void DrawSoftFruitLight(MeshGenerationContext context, Vector2 center, Vector2 radius,
            Color color, float alpha, float angle = 0f)
        {
            if (alpha <= 0.005f || radius.x <= 0f || radius.y <= 0f) return;

            const int segments = 32;
            const int rings = 5;
            MeshWriteData mesh = context.Allocate(1 + rings * segments, segments * (3 + (rings - 1) * 6));
            mesh.SetNextVertex(new Vertex
            {
                position = new Vector3(center.x, center.y, Vertex.nearZ),
                tint = new Color(color.r, color.g, color.b, Mathf.Clamp01(alpha))
            });

            float cos = Mathf.Cos(angle);
            float sin = Mathf.Sin(angle);
            for (int ring = 1; ring <= rings; ring++)
            {
                float distance = (float)ring / rings;
                float falloff = 1f - Mathf.SmoothStep(0f, 1f, distance);
                Color32 tint = new Color(color.r, color.g, color.b, Mathf.Clamp01(alpha * falloff * falloff));
                for (int segment = 0; segment < segments; segment++)
                {
                    float radians = segment * Mathf.PI * 2f / segments;
                    float x = Mathf.Cos(radians) * radius.x * distance;
                    float y = Mathf.Sin(radians) * radius.y * distance;
                    mesh.SetNextVertex(new Vertex
                    {
                        position = new Vector3(center.x + x * cos - y * sin, center.y + x * sin + y * cos, Vertex.nearZ),
                        tint = tint
                    });
                }
            }

            for (int segment = 0; segment < segments; segment++)
            {
                int next = (segment + 1) % segments;
                mesh.SetNextIndex(0);
                mesh.SetNextIndex((ushort)(1 + segment));
                mesh.SetNextIndex((ushort)(1 + next));
                for (int ring = 1; ring < rings; ring++)
                {
                    int inner = 1 + (ring - 1) * segments;
                    int outer = inner + segments;
                    mesh.SetNextIndex((ushort)(inner + segment));
                    mesh.SetNextIndex((ushort)(outer + segment));
                    mesh.SetNextIndex((ushort)(outer + next));
                    mesh.SetNextIndex((ushort)(inner + segment));
                    mesh.SetNextIndex((ushort)(outer + next));
                    mesh.SetNextIndex((ushort)(inner + next));
                }
            }
        }
    }
}
