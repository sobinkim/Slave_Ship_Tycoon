using UnityEngine;

namespace SB.Scripts
{
    /// <summary>Explicitly driven creature rig and water contact. Does not move the gameplay root.</summary>
    [DisallowMultipleComponent]
    public sealed class SeaCreatureSurfacePresentation : MonoBehaviour
    {
        [Header("Explicit body references")]
        [SerializeField] private Transform visualRoot;
        [SerializeField] private SpriteRenderer bodyRenderer;
        [SerializeField, Tooltip("Optional articulated parts, with their pivots placed at the joint.")]
        private Transform tailPivot;
        [SerializeField] private Transform finPivot;
        [SerializeField] private Transform jawPivot;
        [SerializeField, Tooltip("Folded puffer pose, on the same canvas as the inflated body.")]
        private Sprite pufferFoldedSprite;
        [SerializeField, Tooltip("Optional additional body renderers to fade and submerge with the body.")]
        private SpriteRenderer[] bodyParts = new SpriteRenderer[0];
        [System.Serializable]
        private struct BlinkFrames
        {
            public Sprite open;
            public Sprite halfClosed;
            public Sprite closed;
        }

        [SerializeField] private BlinkFrames[] blinkFrames = new BlinkFrames[0];
        private Sprite bodySprite;
        private BlinkFrames activeBlinkFrames;
        private BlinkFrames foldedBlinkFrames;
        private Sprite foldedEyeSprite;

        [Header("Explicit water references")]
        [SerializeField, Tooltip("Keep surface renderers beside Visual, so the surface does not bob with the body.")]
        private SpriteRenderer waterlineRenderer;
        [SerializeField] private SpriteRenderer contactShadow;
        [SerializeField] private SpriteRenderer bowFoam;
        [SerializeField] private SpriteRenderer[] trailingFoam = new SpriteRenderer[0];
        [SerializeField] private SpriteRenderer rippleRenderer;

        [Header("Swimming")]
        [SerializeField, Min(0.1f)] private float emergenceSeconds = 0.8f;
        [SerializeField, Min(0f)] private float emergenceDepth = 0.65f;
        [SerializeField, Min(0f)] private float emergenceForwardDistance = 0.45f;
        [SerializeField] private SpriteRenderer[] emergenceHealthRenderers = new SpriteRenderer[0];
        [SerializeField, Range(0f, 35f)] private float emergencePitchDegrees = 12f;
        private float emergenceElapsed;
        private bool emerging;
        private bool emergenceHeld;
        public bool IsEmerging => emerging;
        public float EmergenceSeconds => emergenceSeconds;
        public float EmergenceProgress => EmergenceCurve(emergenceElapsed / emergenceSeconds);
        public float EmergenceForwardDistance => emergenceForwardDistance;

        internal SpriteRenderer SurfaceRipple => rippleRenderer;
        internal SpriteRenderer SurfaceFoam => bowFoam;
        internal float GetEmergencePitch(float emergence, float facingX) =>
            Mathf.Sign(facingX) * emergencePitchDegrees * Mathf.Sin(emergence * Mathf.PI);

        internal static float EmergenceCurve(float t)
        {
            t = Mathf.Clamp01(t);
            // Keep the water crossing readable instead of spending most of the rise at the start.
            return Mathf.Lerp(t, Mathf.SmoothStep(0f, 1f, t), 0.8f);
        }
        public void BeginEmergence(bool hold = false)
        {
            emergenceElapsed = 0f;
            emerging = true;
            emergenceHeld = hold;
            SetEmergenceHealthVisibility(false);
        }

        private void SetEmergenceHealthVisibility(bool visible)
        {
            foreach (SpriteRenderer renderer in emergenceHealthRenderers)
                if (renderer != null) renderer.forceRenderingOff = !visible;
        }

        [SerializeField] private bool artFacesRight;
        [SerializeField, Min(0.01f)] private float idleCyclesPerSecond = 0.75f;
        [SerializeField, Min(0.01f)] private float swimCyclesPerSecond = 2.2f;
        [SerializeField, Min(0.01f)] private float fullStrokeSpeed = 1.1f;
        [SerializeField, Min(0f)] private float bobAmplitude = 0.018f;
        [SerializeField, Range(0f, 0.1f)] private float breathingScale = 0.018f;
        [SerializeField, Range(0f, 20f)] private float bodyPitchDegrees = 3.5f;
        [SerializeField, Range(0f, 50f)] private float tailSwingDegrees = 18f;
        [SerializeField, Range(0f, 40f)] private float finSwingDegrees = 8f;
        [SerializeField, Min(0.01f)] private float turnSeconds = 0.14f;
        [SerializeField, Range(0f, 0.05f)] private float idleBendStrength = 0.003f;
        [SerializeField, Range(0f, 0.05f)] private float swimBendStrength = 0.012f;
        [SerializeField, Range(0f, 0.05f)] private float chargeBendStrength = 0.022f;

        [Header("Attack and recoil")]
        [SerializeField, Min(0f)] private float biteLungeDistance = 0.11f;
        [SerializeField, Min(0f)] private float windupPullbackDistance = 0.06f;
        [SerializeField, Range(0f, 45f)] private float jawOpenDegrees = 18f;
        [SerializeField, Min(0f)] private float hitRecoilDistance = 0.05f;
        [SerializeField, Min(0.01f)] private float hitRecoilSeconds = 0.14f;

        [Header("Charge anticipation")]
        [SerializeField, Tooltip("준비 동작에서 줄일 몸 길이와 늘릴 높이의 비율입니다.")]
        private Vector2 windupCompression = new Vector2(0.085f, 0.025f);
        [SerializeField, Min(0f)] private float windupSinkDepth = 0.025f;
        [SerializeField, Range(0f, 8f)] private float windupNoseDipDegrees = 2.5f;
        [SerializeField, ColorUsage(true, true)] private Color chargeEmissionColor = Color.white;
        [SerializeField, Range(0f, 2f)] private float chargeEmissionIntensity = 0.4f;
        [SerializeField, Range(0f, 0.95f), Tooltip("준비 동작 중 마지막 한 번의 발광이 시작되는 진행 비율입니다.")]
        private float chargeFlashStartProgress = 0.7f;
        [SerializeField, Min(0f), Tooltip("머리 앞 포말로 모여드는 물살의 추가 거리입니다.")]
        private float chargeGatherDistance = 0.45f;
        [SerializeField, Min(0f)] private float chargeGatherSpread = 0.22f;
        [SerializeField, Range(0f, 1f)] private float chargeGatherOpacity = 0.65f;

        [Header("Water surface")]
        [SerializeField, Tooltip("Water height in this creature root's local coordinates. Tune to the submerged edge of the art.")]
        private float waterlineLocalY = -0.13f;
        [SerializeField] private Color waterTint = new Color(0.15f, 0.56f, 0.6f, 0.65f);
        [SerializeField, Min(0.01f)] private float foamFadeSeconds = 0.12f;
        [SerializeField, Min(0.01f)] private float wakeCycleSeconds = 0.6f;
        [SerializeField, Min(0f)] private float wakeTravelDistance = 0.5f;
        [SerializeField, Min(0f)] private float wakeSpread = 0.07f;
        [SerializeField, Range(0f, 1f)] private float idleWaterlineOpacity = 0.8f;
        [SerializeField, Min(0.01f)] private float rippleSeconds = 0.42f;
        [SerializeField, Min(0f)] private float rippleExpansion = 0.45f;
        [SerializeField, Min(0.01f)] private float sinkDistance = 0.4f;

        private static readonly int SwimPhaseId = Shader.PropertyToID("_SwimPhase");
        private static readonly int SwimStrengthId = Shader.PropertyToID("_SwimStrength");
        private static readonly int SinkProgressId = Shader.PropertyToID("_SinkProgress");
        private static readonly int SinkDistanceId = Shader.PropertyToID("_SinkDistance");
        private static readonly int WaterlineId = Shader.PropertyToID("_Waterline");
        private Color? seaColor;

        public void SetSeaColor(Color? color) => seaColor = color;

        private static readonly int WaterTintId = Shader.PropertyToID("_WaterTint");
        private static readonly int ChargeEmissionColorId = Shader.PropertyToID("_ChargeEmissionColor");
        private static readonly int ChargeEmissionIntensityId = Shader.PropertyToID("_ChargeEmissionIntensity");
        private static readonly int ChargeEmissionFlashId = Shader.PropertyToID("_ChargeEmissionFlash");
        private static readonly int PufferFoldedTexId = Shader.PropertyToID("_PufferFoldedTex");
        private static readonly int PufferHasFoldedId = Shader.PropertyToID("_PufferHasFolded");
        private static readonly int PufferWarningId = Shader.PropertyToID("_PufferWarning");

        private PoseCache visualPose;
        private PoseCache tailPose;
        private PoseCache finPose;
        private PoseCache jawPose;
        private SurfaceCache waterline;
        private SurfaceCache shadow;
        private SurfaceCache bow;
        private SurfaceCache ripple;
        private SurfaceCache[] foam;
        private BodyCache body;
        private BodyCache[] parts;
        private MaterialPropertyBlock properties;
        private SeaCreatureState previousState;
        private Vector2 facing = Vector2.left;
        private float animationTime;
        private float strokePhase;
        private float heading;
        private float headingVelocity;
        private float foamVisibility;
        private float hitStrength;
        private float cannonRecoil;
        private const float CannonRecoilSeconds = 0.28f;
        private const float CannonSettleSeconds = 0.78f;
        private float cannonShotAge = CannonRecoilSeconds + CannonSettleSeconds;
        private static readonly int FinMotionId = Shader.PropertyToID("_FinMotion");
        private float eyeReaction;

        public void PlayCannonRecoil()
        {
            cannonRecoil = 1f;
            cannonShotAge = 0f;
        }
        private float rippleAge;
        private bool initialized;

        private readonly struct PoseCache
        {
            public readonly Transform Transform;
            public readonly Vector3 Position;
            public readonly Vector3 Scale;
            public readonly Quaternion Rotation;

            public PoseCache(Transform target)
            {
                Transform = target;
                Position = target != null ? target.localPosition : Vector3.zero;
                Scale = target != null ? target.localScale : Vector3.one;
                Rotation = target != null ? target.localRotation : Quaternion.identity;
            }

            public void Restore()
            {
                if (Transform == null) return;
                Transform.localPosition = Position;
                Transform.localScale = Scale;
                Transform.localRotation = Rotation;
            }
        }

        private readonly struct SurfaceCache
        {
            public readonly SpriteRenderer Renderer;
            public readonly PoseCache Pose;
            public readonly Color Tint;
            public readonly int SortingOrder;

            public SurfaceCache(SpriteRenderer renderer)
            {
                Renderer = renderer;
                Pose = new PoseCache(renderer != null ? renderer.transform : null);
                Tint = renderer != null ? renderer.color : Color.white;
                SortingOrder = renderer != null ? renderer.sortingOrder : 0;
            }

            public void SetHeightOffset(float offset)
            {
                if (Renderer != null)
                    Pose.Transform.localPosition = Pose.Position + Vector3.up * offset;
            }

            public void SetSortingOffset(int offset)
            {
                if (Renderer != null) Renderer.sortingOrder = SortingOrder + offset;
            }

            public void Restore(bool visible)
            {
                Pose.Restore();
                if (Renderer == null) return;
                Renderer.color = Tint;
                Renderer.enabled = visible;
            }

            public void SetOpacity(float opacity)
            {
                if (Renderer == null) return;
                Color tint = Tint;
                tint.a *= Mathf.Clamp01(opacity);
                Renderer.color = tint;
                Renderer.enabled = tint.a > 0.001f;
            }
        }

        private readonly struct BodyCache
        {
            public readonly SpriteRenderer Renderer;
            public readonly Color Tint;
            public readonly int SortingOrder;
            public readonly bool HasSwim;
            public readonly bool HasSink;
            public readonly bool HasWaterTint;
            public readonly bool HasChargeEmission;

            public BodyCache(SpriteRenderer renderer)
            {
                Renderer = renderer;
                Tint = renderer != null ? renderer.color : Color.white;
                SortingOrder = renderer != null ? renderer.sortingOrder : 0;
                Material material = renderer != null ? renderer.sharedMaterial : null;
                HasSwim = material != null && material.HasProperty(SwimPhaseId) && material.HasProperty(SwimStrengthId);
                HasSink = material != null && material.HasProperty(SinkProgressId) && material.HasProperty(SinkDistanceId)
                    && material.HasProperty(WaterlineId);
                HasWaterTint = material != null && material.HasProperty(WaterTintId);
                HasChargeEmission = material != null && material.HasProperty(ChargeEmissionColorId)
                    && material.HasProperty(ChargeEmissionIntensityId) && material.HasProperty(ChargeEmissionFlashId);
            }

            public void SetSortingOffset(int offset)
            {
                if (Renderer != null) Renderer.sortingOrder = SortingOrder + offset;
            }
        }

        private void Awake() => CacheReferences();
        private void OnEnable() => ResetPresentation(Vector2.left);

        public void SetSortingOffset(int offset)
        {
            if (!CacheReferences()) return;
            body.SetSortingOffset(offset);
            foreach (BodyCache part in parts) part.SetSortingOffset(offset);
            waterline.SetSortingOffset(offset);
            shadow.SetSortingOffset(offset);
            bow.SetSortingOffset(offset);
            ripple.SetSortingOffset(offset);
            foreach (SurfaceCache fleck in foam) fleck.SetSortingOffset(offset);
        }

        private float SurfaceHeightOffset => waterline.Renderer != null
            ? waterlineLocalY - waterline.Pose.Position.y : 0f;
        internal float WorldWaterY => transform.TransformPoint(new Vector3(0f, waterlineLocalY, 0f)).y;

        [Header("Flying fish at the surface")]
        [SerializeField, Min(0f)] private float flyingFishPeekDepth = .397f;
        [SerializeField, Range(0f, 65f)] private float flyingFishPeekPitch = 61f;
        internal float FlyingFishPeekDepth => flyingFishPeekDepth;
        internal float FlyingFishPeekPitch => flyingFishPeekPitch;

        internal void SetFlightPose(float surfaceY, float facingSign, float pitch, float waterOpacity,
            float tuck = 0f, float tailBend = 0f, float submerge = 0f, float chargeProgress = 0f,
            Vector2 tailFlutter = default)
        {
            if (!CacheReferences()) return;
            visualRoot.localPosition = visualPose.Position + new Vector3(.035f * facingSign, -.045f, 0f) * tuck
                + Vector3.down * submerge;
            visualRoot.localScale = Vector3.Scale(visualPose.Scale,
                new Vector3(facingSign * (1f - .09f * tuck), 1f + .05f * tuck, 1f));
            visualRoot.localRotation = visualPose.Rotation * Quaternion.Euler(0f, 0f, pitch * facingSign);
            Vector4 finMotion = new Vector4((float)SeaCreatureKind.FlyingFish, tailFlutter.x, tailFlutter.y, 0f);
            ApplyBodyMaterial(body, 8f, tailBend, 0f, false, finMotion: finMotion, fixedWaterY: surfaceY);
            foreach (BodyCache part in parts) ApplyBodyMaterial(part, 0f, 0f, 0f, false, fixedWaterY: surfaceY);
            if (waterOpacity > 0f)
            {
                float heightOffset = SurfaceHeightOffset + transform.InverseTransformVector(Vector3.up * (surfaceY - WorldWaterY)).y;
                waterline.SetHeightOffset(heightOffset);
                shadow.SetHeightOffset(heightOffset);
            }
            waterline.SetOpacity(waterOpacity);
            shadow.SetOpacity(waterOpacity);
            bow.SetOpacity(0f);
            ripple.SetOpacity(0f);
            for (int i = 0; i < foam.Length; i++)
            {
                if (chargeProgress > 0f && foam[i].Renderer != null)
                    GatherChargeWater(foam[i], i, Vector2.left * facingSign, chargeProgress, 1f);
                else
                    foam[i].SetOpacity(0f);
            }
            SetEmergenceHealthVisibility(false);
        }

        private bool CacheReferences()
        {
            if (initialized && parts != null && foam != null && properties != null) return true;
            if (visualRoot == null || bodyRenderer == null) return false;
            visualPose = new PoseCache(visualRoot);
            tailPose = new PoseCache(tailPivot);
            finPose = new PoseCache(finPivot);
            jawPose = new PoseCache(jawPivot);
            body = new BodyCache(bodyRenderer);
            parts = new BodyCache[bodyParts.Length];
            for (int i = 0; i < parts.Length; i++) parts[i] = new BodyCache(bodyParts[i]);
            waterline = new SurfaceCache(waterlineRenderer);
            shadow = new SurfaceCache(contactShadow);
            bow = new SurfaceCache(bowFoam);
            ripple = new SurfaceCache(rippleRenderer);
            foam = new SurfaceCache[trailingFoam.Length];
            for (int i = 0; i < foam.Length; i++) foam[i] = new SurfaceCache(trailingFoam[i]);
            properties = new MaterialPropertyBlock();
            initialized = true;
            SetBodySprite(bodyRenderer.sprite);
            return true;
        }

        public void SetBodySprite(Sprite sprite)
        {
            if (!CacheReferences() || bodySprite == sprite) return;
            bodySprite = sprite;
            bodyRenderer.sprite = sprite;
            activeBlinkFrames = default;
            foldedBlinkFrames = default;
            foreach (BlinkFrames frames in blinkFrames)
            {
                if (frames.open == sprite) activeBlinkFrames = frames;
                if (frames.open == pufferFoldedSprite) foldedBlinkFrames = frames;
            }
        }

        /// <summary>Call from the owner's pool spawn. Facing is explicit; the initial pose never defaults to the right.</summary>
        public void ResetPresentation(Vector2 facingDirection)
        {
            cannonRecoil = 0f;
            cannonShotAge = CannonRecoilSeconds + CannonSettleSeconds;
            eyeReaction = 0f;
            emerging = false;
            emergenceHeld = false;
            emergenceElapsed = emergenceSeconds;
            SetEmergenceHealthVisibility(true);
            if (!CacheReferences()) return;
            bodyRenderer.sprite = bodySprite;
            foldedEyeSprite = pufferFoldedSprite;
            RestoreTransforms();
            facing = facingDirection.sqrMagnitude > 0.001f ? facingDirection.normalized : Vector2.left;
            heading = FacingSign(facing);
            headingVelocity = 0f;
            animationTime = 0f;
            strokePhase = 0f;
            foamVisibility = 0f;
            hitStrength = 0f;
            rippleAge = rippleSeconds;
            previousState = SeaCreatureState.Cruising;
            Vector4 initialFinMotion = pufferFoldedSprite != null
                ? new Vector4((float)SeaCreatureKind.Puffer, 0f, 0f, 0f) : default;
            ApplyBodyMaterial(body, 0f, idleBendStrength, 0f, true, finMotion: initialFinMotion);
            foreach (BodyCache part in parts) ApplyBodyMaterial(part, 0f, idleBendStrength, 0f, true);
            visualRoot.localScale = Vector3.Scale(visualPose.Scale, new Vector3(heading, 1f, 1f));
            waterline.Restore(true);
            shadow.Restore(true);
            bow.Restore(false);
            ripple.Restore(false);
            foreach (SurfaceCache fleck in foam) fleck.Restore(false);
            waterline.SetHeightOffset(SurfaceHeightOffset);
            shadow.SetHeightOffset(SurfaceHeightOffset);
            ripple.SetHeightOffset(SurfaceHeightOffset);
        }

        /// <summary>
        /// Owner calls once after movement. Water velocity is actual world velocity, stateProgress is 0..1,
        /// phaseRadians is a per-creature phase offset, and hitPulse is 1 only on a new hit.
        /// </summary>
        public void TickPresentation(SeaCreatureState state, float deltaTime, float phaseRadians,
            Vector2 waterVelocity, Vector2 facingDirection, float stateProgress, float hitPulse = 0f,
            SeaCreatureKind kind = SeaCreatureKind.Swarmer, float attackHitProgress = 0.55f,
            float pufferInflation = 0f, float pufferWarningProgress = 0f)
        {
            if (!CacheReferences()) return;
            float delta = Mathf.Max(0f, deltaTime);
            if (delta <= 0f) return;
            float progress = Mathf.Clamp01(stateProgress);
            if (facingDirection.sqrMagnitude > 0.001f) facing = facingDirection.normalized;
            bool dying = state == SeaCreatureState.Dying;
            if (emerging && !emergenceHeld)
            {
                emergenceElapsed = Mathf.Min(emergenceSeconds, emergenceElapsed + delta);
                emerging = !dying && emergenceElapsed < emergenceSeconds;
            }
            float emergence = dying ? 1f : EmergenceCurve(emergenceElapsed / emergenceSeconds);
            SetEmergenceHealthVisibility(kind != SeaCreatureKind.FlyingFish && emergence >= 0.65f);
            bool charging = state == SeaCreatureState.Charging;
            bool ramPose = kind == SeaCreatureKind.Marlin || kind == SeaCreatureKind.Hammerhead;
            bool marlinCharge = charging && ramPose;
            float launchKick = marlinCharge ? Mathf.Sin(progress * Mathf.PI) : 0f;
            bool cannonfish = kind == SeaCreatureKind.Cannonfish || kind == SeaCreatureKind.Anglerfish;
            bool windingUp = state == SeaCreatureState.WindingUp;
            float anticipation = windingUp ? Mathf.SmoothStep(0f, 1f, progress) : 0f;
            float marlinCoil = ramPose
                ? (marlinCharge ? 1f - Mathf.SmoothStep(0f, 1f, progress / 0.5f) : anticipation) : 0f;
            float stillness = 1f - anticipation * 0.9f;
            float pufferBrace = kind == SeaCreatureKind.Puffer
                ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(SeaCreatureEnemy.PufferThirdBeat, 0.9f, pufferWarningProgress)) : 0f;
            stillness *= 1f - pufferBrace;
            float speed = Mathf.Clamp01(waterVelocity.magnitude / fullStrokeSpeed);
            float activity = charging ? 1f : speed;
            float sink = dying ? Mathf.SmoothStep(0f, 1f, progress) : 0f;
            animationTime += delta;
            float frequency = Mathf.Lerp(idleCyclesPerSecond, swimCyclesPerSecond, activity);
            frequency *= Mathf.Lerp(1f, 0.35f, anticipation);
            if (charging) frequency *= 1.65f;
            float pufferTension = kind == SeaCreatureKind.Puffer && !dying
                ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1f, pufferInflation)) : 0f;
            frequency *= 1f + pufferTension * 1.2f;
            strokePhase += delta * frequency * Mathf.PI * 2f;
            float phase = strokePhase + phaseRadians;
            hitStrength = Mathf.Max(hitStrength, Mathf.Clamp01(hitPulse));
            float hit = hitStrength;
            hitStrength = Mathf.MoveTowards(hitStrength, 0f, delta / hitRecoilSeconds);

            if (state != previousState)
            {
                if (state == SeaCreatureState.Biting || charging || dying) rippleAge = 0f;
                previousState = state;
            }
            rippleAge += delta;
            heading = Mathf.SmoothDamp(heading, FacingSign(facing), ref headingVelocity, turnSeconds,
                Mathf.Infinity, delta);
            float mirror = Mathf.Sign(heading) * Mathf.Max(0.14f, Mathf.Abs(heading));
            float stroke = Mathf.Sin(phase);
            float breath = Mathf.Sin(animationTime * idleCyclesPerSecond * Mathf.PI * 2f + phaseRadians);
            Vector2 localFacing = transform.InverseTransformDirection(facing);
            Vector3 offset = Vector3.up * (breath * bobAmplitude * (1f - sink) * stillness);
            Vector2 scale = new Vector2(1f + breath * breathingScale * stillness, 1f - breath * breathingScale * 0.6f * stillness);
            float pitch = facing.y * Mathf.Sign(facing.x) * bodyPitchDegrees;
            pitch += stroke * bodyPitchDegrees * 0.35f * (1f - sink) * stillness;
            if (ramPose || cannonfish || kind == SeaCreatureKind.Sailfish)
            {
                float glide = Mathf.Sin(phase * 0.5f - 0.8f) * (1f - sink) * stillness;
                offset.y += glide * Mathf.Lerp(0.016f, 0.032f, activity);
                pitch += glide * Mathf.Sign(facing.x) * Mathf.Lerp(1.4f, 2.8f, activity);
            }
            if (kind == SeaCreatureKind.Urchin)
            {
                pitch += Mathf.Sin(phase * 0.65f) * 6f * (1f - sink);
                scale += new Vector2(0.035f, -0.045f) * breath * (1f - sink);
            }
            float jaw = 0f;
            float recoil = cannonRecoil * cannonRecoil;
            cannonRecoil = Mathf.MoveTowards(cannonRecoil, 0f, delta / CannonRecoilSeconds);
            float cannonLoad = 0f;
            if (cannonfish && !dying)
            {
                // Belly and gill motion fill the gap between shots without moving the combat root.
                float pump = (1f + Mathf.Sin(animationTime * 5.1f + phaseRadians)) * 0.5f;
                float idlePump = pump * (1f - recoil);
                offset.y += idlePump * 0.028f;
                scale += new Vector2(-0.026f, 0.065f) * idlePump;
                pitch += Mathf.Sign(facing.x) * 2.8f * idlePump;
            }

            if (windingUp)
            {
                offset -= (Vector3)localFacing * (windupPullbackDistance * anticipation);
                offset.y -= windupSinkDepth * anticipation;
                scale += new Vector2(-windupCompression.x, windupCompression.y) * anticipation;
                pitch -= Mathf.Sign(facing.x) * windupNoseDipDegrees * anticipation;
                jaw = anticipation * 0.2f;
            }
            else if (state == SeaCreatureState.Biting && cannonfish)
            {
                float load = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, attackHitProgress * 0.76f, progress));
                float release = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(attackHitProgress, attackHitProgress + 0.12f, progress));
                cannonLoad = load * (1f - release);
                offset -= (Vector3)localFacing * (0.17f * cannonLoad);
                offset.y -= 0.038f * cannonLoad;
                scale += new Vector2(-0.095f, 0.10f) * cannonLoad;
                pitch += Mathf.Sign(facing.x) * 8f * cannonLoad;
            }
            else if (state == SeaCreatureState.Biting)
            {
                float lunge = Mathf.Sin(Mathf.Clamp01((progress - 0.12f) / 0.88f) * Mathf.PI);
                float biteAnticipation = Mathf.Sin(Mathf.Clamp01(progress / 0.18f) * Mathf.PI);
                offset += (Vector3)localFacing * (lunge * biteLungeDistance - biteAnticipation * windupPullbackDistance * 0.4f);
                scale += new Vector2(lunge * 0.07f, -lunge * 0.06f);
                jaw = Mathf.Sin(Mathf.Clamp01(progress / 0.7f) * Mathf.PI);
                if (kind == SeaCreatureKind.Urchin)
                {
                    float launch = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(0.45f, 0.75f, progress));
                    scale += Vector2.one * (0.09f * launch - 0.05f * biteAnticipation);
                }
            }
            else if (charging)
            {
                scale += new Vector2(0.08f, -0.08f);
                offset += (Vector3)localFacing * (biteLungeDistance * 0.25f);
                jaw = 0.25f;
                if (marlinCharge)
                {
                    pitch = Mathf.Atan2(facing.y, Mathf.Abs(facing.x)) * Mathf.Rad2Deg * Mathf.Sign(facing.x);
                    pitch -= Mathf.Sign(facing.x) * windupNoseDipDegrees * marlinCoil;
                    offset = -(Vector3)localFacing * (windupPullbackDistance * marlinCoil + 0.105f * launchKick);
                    offset.y -= windupSinkDepth * marlinCoil;
                    scale = Vector2.one + new Vector2(-windupCompression.x, windupCompression.y) * marlinCoil
                        + new Vector2(0.11f, -0.085f) * launchKick;
                    mirror = FacingSign(facing);
                }
            }
            else if (state == SeaCreatureState.Recovering)
            {
                float settle = Mathf.Sin(progress * Mathf.PI * 2f) * (1f - progress);
                offset -= (Vector3)localFacing * (settle * windupPullbackDistance * 0.4f);
                scale += new Vector2(-0.04f, 0.03f) * settle;
            }
            if (dying)
            {
                // Materials with the ship waterline convention sink their own vertices; other art uses the rig fallback.
                if (!body.HasSink) offset.y -= sink * sinkDistance;
                pitch -= sink * 8f;
                scale *= 1f - sink * 0.04f;
            }
            float settleKick = 0f;
            if (cannonfish && !dying && cannonShotAge < CannonRecoilSeconds + CannonSettleSeconds)
            {
                float previousAge = cannonShotAge;
                cannonShotAge += delta;
                float settle = Mathf.InverseLerp(CannonRecoilSeconds, CannonRecoilSeconds + CannonSettleSeconds, cannonShotAge);
                float dip = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(0f, 0.64f, settle));
                settleKick = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(0.33f, 1f, settle));
                offset.y += -0.068f * dip + 0.038f * settleKick;
                offset += (Vector3)localFacing * (0.065f * settleKick);
                pitch += Mathf.Sign(facing.x) * (-5f * dip + 3f * settleKick);
                const float waterContactTime = CannonRecoilSeconds + 0.22f;
                if (previousAge < waterContactTime && cannonShotAge >= waterContactTime) rippleAge = 0f;
            }
            float pufferPulse = 0f;
            if (kind == SeaCreatureKind.BombJellyfish && !dying)
            {
                float pulse = Mathf.Sin(phase) * (1f - pufferInflation);
                float swell = Mathf.SmoothStep(0f, 1f, pufferWarningProgress);
                scale += new Vector2(0.09f, -0.1f) * pulse + Vector2.one * (swell * 0.13f);
                offset.y += pulse * 0.035f;
            }
            if (kind == SeaCreatureKind.Puffer && !dying)
            {
                float beat = 0.5f + 0.5f * Mathf.Sin(phase * 0.5f);
                float warningSwell = 1f - Mathf.Clamp01(Mathf.Abs(pufferWarningProgress - 0.53f) / 0.08f);
                pufferPulse = (beat * beat * beat * pufferTension + warningSwell * 2f) * (1f - pufferBrace);
                float tremor = Mathf.Sin(animationTime * 34f + phaseRadians) * pufferTension * pufferTension
                    * Mathf.Lerp(0.25f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.86f, 1f, pufferInflation)))
                    * (1f - pufferBrace);
                scale += new Vector2(0.035f, -0.035f) * pufferBrace;
                offset.y -= breath * bobAmplitude * stillness * 0.75f;
                offset.y -= pufferInflation * 0.024f;
                pitch += (stroke * 0.9f + tremor * 2.5f) * Mathf.Sign(facing.x);
                offset += (Vector3)localFacing * (tremor * 0.017f);
            }
            offset.y += marlinCoil * 0.02f;
            offset -= (Vector3)localFacing * (hitRecoilDistance * hit);
            offset -= (Vector3)localFacing * (0.19f * recoil);
            scale += new Vector2(-0.12f, 0.13f) * recoil;
            pitch -= Mathf.Sign(facing.x) * 6f * recoil;
            pitch += Mathf.Sin(hit * Mathf.PI) * bodyPitchDegrees * 1.5f;
            offset.y -= (1f - emergence) * emergenceDepth;
            // Reinforcements advance their gameplay root along the same emergence curve.
            if (state != SeaCreatureState.Entering)
                offset -= (Vector3)localFacing * ((1f - emergence) * emergenceForwardDistance);
            pitch += GetEmergencePitch(emergence, facing.x);
            if (kind == SeaCreatureKind.FlyingFish)
            {
                offset.y -= flyingFishPeekDepth;
                pitch -= Mathf.Sign(heading) * flyingFishPeekPitch;
            }
            visualRoot.localPosition = visualPose.Position + offset;
            visualRoot.localRotation = visualPose.Rotation * Quaternion.Euler(0f, 0f, pitch);
            visualRoot.localScale = Vector3.Scale(visualPose.Scale, new Vector3(scale.x * mirror, scale.y, 1f));
            AnimatePart(tailPose, stroke * tailSwingDegrees * Mathf.Lerp(0.35f, 1f, activity) * (1f - sink) * stillness);
            AnimatePart(finPose, Mathf.Sin(phase - 1.1f) * finSwingDegrees * (1f - sink) * stillness);
            AnimatePart(jawPose, jaw * jawOpenDegrees * (1f - sink));

            float bend = charging ? chargeBendStrength : Mathf.Lerp(idleBendStrength, swimBendStrength, activity);
            bend *= Mathf.Lerp(1f, 0.25f, anticipation);
            bool pirateFish = cannonfish || kind == SeaCreatureKind.Sailfish ||
                ramPose || kind == SeaCreatureKind.Puffer;
            float finStrength = pirateFish ? Mathf.Lerp(0.58f, 1f, activity) * stillness * (1f - sink) : 0f;
            finStrength += settleKick * 0.32f;
            if (marlinCharge) finStrength *= 0.65f;
            Vector4 finMotion = new Vector4((float)kind, finStrength, cannonfish ? cannonLoad : charging ? 1f : 0f,
                ramPose ? (marlinCharge ? progress : -marlinCoil) : recoil);
            if (kind == SeaCreatureKind.Puffer)
            {
                finMotion.z = pufferPulse;
                finMotion.w = pufferInflation;
            }
            if (pirateFish) bend = Mathf.Max(bend, Mathf.Lerp(0.013f, 0.037f, activity));
            bend *= 1f - pufferBrace;
            if (kind == SeaCreatureKind.Urchin) bend = 0f;
            float chargePulse = windingUp ? Mathf.Sin(Mathf.InverseLerp(chargeFlashStartProgress, 1f, progress) * Mathf.PI) : 0f;
            chargePulse *= chargePulse;
            float focus = charging ? 0.32f : anticipation * 0.38f;
            if (state == SeaCreatureState.Biting)
                focus = Mathf.Sin(progress * Mathf.PI) * 0.4f;
            UpdateEyeFrame(delta, phaseRadians, Mathf.Max(focus, Mathf.Max(hit * 0.52f, recoil * 0.6f)), dying);
            float beatStart = pufferWarningProgress >= SeaCreatureEnemy.PufferThirdBeat ? SeaCreatureEnemy.PufferThirdBeat
                : pufferWarningProgress >= SeaCreatureEnemy.PufferSecondBeat ? SeaCreatureEnemy.PufferSecondBeat : 0f;
            float pufferWarning = Mathf.Sin(Mathf.InverseLerp(beatStart, beatStart + 0.15f, pufferWarningProgress) * Mathf.PI);
            float warningStrength = beatStart >= SeaCreatureEnemy.PufferThirdBeat ? 1f : 0.75f;
            if (kind == SeaCreatureKind.BombJellyfish)
            {
                Color warningTint = new Color(1f, 0.69f, 0.62f);
                bodyRenderer.color = Color.Lerp(Color.white, warningTint, pufferWarning * warningStrength);
            }
            ApplyBodyMaterial(body, phase, bend * (1f - sink), sink, false, chargePulse, finMotion,
                pufferWarning * pufferWarning * warningStrength);
            foreach (BodyCache part in parts) ApplyBodyMaterial(part, phase, bend * (1f - sink), sink, false, chargePulse);
            UpdateSurface(state, delta, phase, speed, localFacing, sink, hit, progress);
        }

        private void UpdateEyeFrame(float delta, float phaseRadians, float reactionTarget, bool dying)
        {
            if (activeBlinkFrames.open == null && foldedBlinkFrames.open == null) return;
            const float blinkInterval = 4f;
            float seed = Mathf.Repeat(phaseRadians / (2f * Mathf.PI), 1f);
            float speed = Mathf.Lerp(0.9f, 1.1f, seed);
            float offset = Mathf.Repeat(seed * 1.618f, 1f) * blinkInterval;
            float blinkTime = Mathf.Repeat(animationTime * speed + offset, blinkInterval);
            eyeReaction = Mathf.Lerp(eyeReaction, reactionTarget, 1f - Mathf.Exp(-delta / 0.065f));

            bool closed = dying || (blinkTime >= 0.075f && blinkTime < 0.135f);
            bool halfClosed = blinkTime < 0.235f || eyeReaction > 0.24f;
            Sprite frame = (closed ? activeBlinkFrames.closed : halfClosed ? activeBlinkFrames.halfClosed : null) ?? bodySprite;
            foldedEyeSprite = (closed ? foldedBlinkFrames.closed : halfClosed ? foldedBlinkFrames.halfClosed : null)
                ?? pufferFoldedSprite;
            if (bodyRenderer.sprite != frame) bodyRenderer.sprite = frame;
        }

        private float FacingSign(Vector2 direction) => artFacesRight == (direction.x >= 0f) ? 1f : -1f;

        private static void AnimatePart(PoseCache pose, float degrees)
        {
            if (pose.Transform != null) pose.Transform.localRotation = pose.Rotation * Quaternion.Euler(0f, 0f, degrees);
        }

        private void ApplyBodyMaterial(BodyCache cached, float phase, float bend, float sink, bool reset,
            float chargePulse = 0f, Vector4 finMotion = default, float pufferWarning = 0f, float? fixedWaterY = null)
        {
            SpriteRenderer renderer = cached.Renderer;
            if (renderer == null) return;
            if (reset) renderer.color = cached.Tint;
            else if (sink > 0f)
            {
                Color tint = renderer.color;
                tint.a = cached.Tint.a * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.65f, 1f, sink)));
                renderer.color = tint;
            }
            if (!cached.HasSwim && !cached.HasSink && !cached.HasWaterTint && !cached.HasChargeEmission) return;
            // Preserve unrelated per-renderer overrides and the normal hit tint from ShipHullFeedback.
            renderer.GetPropertyBlock(properties);
            properties.SetFloat("_Emergence", reset || !emerging ? 1f :
                EmergenceCurve(emergenceElapsed / emergenceSeconds));
            if (cached.HasSwim)
            {
                properties.SetFloat(SwimPhaseId, phase);
                properties.SetFloat(SwimStrengthId, bend);
                properties.SetVector(FinMotionId, finMotion);
                if (renderer == bodyRenderer && (pufferFoldedSprite != null || finMotion.x == (float)SeaCreatureKind.Puffer))
                {
                    if (reset && pufferFoldedSprite != null)
                    {
                        properties.SetFloat(PufferHasFoldedId, 1f);
                    }
                    if (pufferFoldedSprite != null)
                        properties.SetTexture(PufferFoldedTexId, (foldedEyeSprite ?? pufferFoldedSprite).texture);
                    properties.SetFloat(PufferWarningId, pufferWarning);
                }
            }
            if (cached.HasSink)
            {
                properties.SetFloat(WaterlineId, fixedWaterY ?? WorldWaterY);
                properties.SetFloat(SinkProgressId, sink);
                properties.SetFloat(SinkDistanceId, sinkDistance);
            }
            if (cached.HasWaterTint)
            {
                Color tint = seaColor ?? waterTint;
                tint.a = waterTint.a;
                properties.SetColor(WaterTintId, tint);
            }
            if (cached.HasChargeEmission)
            {
                properties.SetColor(ChargeEmissionColorId, chargeEmissionColor);
                properties.SetFloat(ChargeEmissionIntensityId, chargeEmissionIntensity);
                properties.SetFloat(ChargeEmissionFlashId, chargePulse);
            }
            renderer.SetPropertyBlock(properties);
        }

        private void UpdateSurface(SeaCreatureState state, float delta, float phase, float speed,
            Vector2 direction, float sink, float hit, float progress)
        {
            bool windingUp = state == SeaCreatureState.WindingUp;
            float visible = 1f - sink;
            float agitation = state == SeaCreatureState.Charging ? 1f
                : state == SeaCreatureState.Biting ? 0.85f : state == SeaCreatureState.WindingUp ? 0.25f : speed;
            agitation = Mathf.Max(agitation, hit * 0.65f);
            foamVisibility = Mathf.MoveTowards(foamVisibility, agitation * visible, delta / foamFadeSeconds);
            float surfaceBreath = Mathf.Sin(phase * 0.65f);
            if (waterline.Renderer != null)
            {
                waterline.Pose.Transform.localScale = Vector3.Scale(waterline.Pose.Scale,
                    new Vector3(1f + surfaceBreath * 0.025f + sink * 0.12f, 1f + agitation * 0.12f, 1f));
                waterline.SetOpacity(Mathf.Lerp(idleWaterlineOpacity, 1f, agitation) * visible);
            }
            if (shadow.Renderer != null)
            {
                shadow.Pose.Transform.localScale = Vector3.Scale(shadow.Pose.Scale,
                    new Vector3(1f + surfaceBreath * 0.018f + sink * 0.16f, 1f + sink * 0.3f, 1f));
                shadow.SetOpacity(visible * visible);
            }
            DrawWake(windingUp, phase, direction, agitation, visible, progress, foamVisibility, animationTime, Vector2.one);
            if (ripple.Renderer != null)
            {
                float rippleProgress = Mathf.Clamp01(rippleAge / rippleSeconds);
                float scale = 1f + rippleProgress * rippleExpansion;
                ripple.Pose.Transform.localScale = Vector3.Scale(ripple.Pose.Scale, new Vector3(scale, scale, 1f));
                ripple.SetOpacity(Mathf.Sin(rippleProgress * Mathf.PI) * (1f - rippleProgress));
            }
        }

        internal void DrawUndertowEmergenceWake(float age, float opacity, Vector2 size, float facingX)
        {
            if (!CacheReferences()) return;
            Vector2 direction = transform.InverseTransformDirection(Vector3.right * facingX);
            DrawWake(false, age * 12f, direction, 0.76f, 1f, 0f, opacity, age, size);
        }

        private void DrawWake(bool windingUp, float phase, Vector2 direction, float agitation, float visible,
            float progress, float opacity, float wakeTime, Vector2 size)
        {
            if (bow.Renderer != null)
            {
                Vector3 position = bow.Pose.Position;
                position.y += SurfaceHeightOffset;
                position.x *= FacingSign(direction) * size.x;
                bow.Pose.Transform.localPosition = position;
                bow.Pose.Transform.localRotation = bow.Pose.Rotation;
                bow.Pose.Transform.localScale = Vector3.Scale(bow.Pose.Scale,
                    new Vector3((1f + agitation * 0.2f) * size.x, (1f + Mathf.Sin(phase * 1.4f) * 0.08f) * size.y, 1f));
                bow.SetOpacity(opacity * (0.7f + Mathf.Sin(phase) * 0.15f));
                if (windingUp)
                {
                    float load = Mathf.SmoothStep(0f, 1f, progress);
                    bow.Pose.Transform.localPosition = new Vector3(0f, waterlineLocalY, position.z)
                        + (Vector3)direction * Mathf.Abs(bow.Pose.Position.x);
                    bow.Pose.Transform.localRotation = bow.Pose.Rotation * Quaternion.Euler(0f, 0f,
                        Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
                    bow.Pose.Transform.localScale = Vector3.Scale(bow.Pose.Scale,
                        new Vector3(Mathf.Lerp(0.7f, 1.35f, load), 0.75f, 1f));
                    bow.SetOpacity(chargeGatherOpacity * load * visible);
                }
            }
            for (int i = 0; i < foam.Length; i++)
            {
                SurfaceCache fleck = foam[i];
                if (fleck.Renderer == null) continue;
                if (windingUp)
                {
                    GatherChargeWater(fleck, i, direction, progress, visible);
                    continue;
                }
                fleck.Pose.Transform.localRotation = fleck.Pose.Rotation;
                float age = Mathf.Repeat(wakeTime / wakeCycleSeconds + (float)i / foam.Length, 1f);
                Vector2 spread = new Vector2(-direction.y, direction.x) * ((i % 2 == 0 ? -1f : 1f) * wakeSpread * age);
                Vector3 origin = fleck.Pose.Position;
                origin.y += SurfaceHeightOffset;
                origin.x *= FacingSign(direction) * size.x;
                fleck.Pose.Transform.localPosition = origin - (Vector3)direction * (wakeTravelDistance * age * size.x) + (Vector3)spread;
                float scale = Mathf.Lerp(0.7f, 1.2f, age);
                fleck.Pose.Transform.localScale = Vector3.Scale(fleck.Pose.Scale, new Vector3(scale * size.x, (1f - age * 0.3f) * size.y, 1f));
                fleck.SetOpacity(opacity * Mathf.Sin(age * Mathf.PI) * 0.75f);
            }
        }

        private void GatherChargeWater(SurfaceCache fleck, int index, Vector2 direction, float progress, float visible)
        {
            float flow = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.05f + index * 0.06f, 0.94f, progress));
            float band = foam.Length > 1 ? 2f * index / (foam.Length - 1f) - 1f : 0f;
            float bowDistance = bow.Renderer != null ? Mathf.Abs(bow.Pose.Position.x) : 0f;
            float distance = Mathf.Lerp(bowDistance + chargeGatherDistance * (1f + index * 0.12f), bowDistance * 0.85f, flow);
            Vector2 perpendicular = new Vector2(-direction.y, direction.x);
            Vector3 surface = new Vector3(0f, waterlineLocalY, fleck.Pose.Position.z);
            fleck.Pose.Transform.localPosition = surface + (Vector3)direction * distance
                + (Vector3)perpendicular * (band * chargeGatherSpread * (1f - flow));
            fleck.Pose.Transform.localRotation = fleck.Pose.Rotation * Quaternion.Euler(0f, 0f,
                Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
            fleck.Pose.Transform.localScale = Vector3.Scale(fleck.Pose.Scale,
                new Vector3(Mathf.Lerp(1.6f, 0.75f, flow), Mathf.Lerp(0.7f, 0.4f, flow), 1f));
            fleck.SetOpacity(chargeGatherOpacity * Mathf.Sin(flow * Mathf.PI) * visible);
        }

        private void RestoreTransforms()
        {
            visualPose.Restore();
            tailPose.Restore();
            finPose.Restore();
            jawPose.Restore();
        }

        private void OnDisable()
        {
            SetEmergenceHealthVisibility(true);
            if (!initialized || parts == null || foam == null || properties == null) return;
            RestoreTransforms();
            ApplyBodyMaterial(body, 0f, idleBendStrength, 0f, true);
            foreach (BodyCache part in parts) ApplyBodyMaterial(part, 0f, idleBendStrength, 0f, true);
            waterline.Restore(false);
            shadow.Restore(false);
            bow.Restore(false);
            ripple.Restore(false);
            foreach (SurfaceCache fleck in foam) fleck.Restore(false);
        }
    }
}
