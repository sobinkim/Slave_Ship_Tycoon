using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace SB.Scripts.Fleet.Effects
{
    [DisallowMultipleComponent]
    public sealed class LanternLure : MonoBehaviour
    {
        [SerializeField] private Ship owner;
        [SerializeField] private Transform lamp;
        [SerializeField, Min(.1f), Tooltip("램프 중심에서 크리쳐 중심까지의 월드 XY 거리입니다.")]
        private float radius = 2f;

        [Header("Lantern effects")]
        [SerializeField] private SpriteRenderer rangeRing;
        [SerializeField, Min(0f), Tooltip("전투 종료 후 남은 파동과 배경 빛이 사라지는 시간입니다.")]
        private float rippleFadeOutSeconds = .85f;
        [SerializeField] private SpriteRenderer halo;
        [SerializeField] private SpriteRenderer rays;
        [SerializeField] private Light2D lampLight;
        [SerializeField] private Sprite creatureMarker;
        [SerializeField, Tooltip("지그재그가 그려지는 순서의 프레임입니다.")]
        private Sprite[] creatureMarkerFrames;

        private bool combatActive;
        private float rippleStartedAt;
        private float rippleStoppedAt = float.NegativeInfinity;
        private MaterialPropertyBlock rippleProperties;
        private static readonly int RippleAgeId = Shader.PropertyToID("_RippleAge");
        private static readonly int RippleShutdownId = Shader.PropertyToID("_RippleShutdown");

        internal Vector3 Center => lamp.position;
        internal Sprite CreatureMarker => creatureMarker;
        internal Sprite GetCreatureMarkerFrame(float progress)
        {
            int frameCount = creatureMarkerFrames?.Length ?? 0;
            if (frameCount == 0) return creatureMarker;
            int frame = Mathf.Min(frameCount - 1, Mathf.FloorToInt(Mathf.Clamp01(progress) * frameCount));
            return creatureMarkerFrames[frame];
        }
        internal float Radius => Mathf.Max(.1f, radius);

        internal float DistanceSquared(Vector2 point) => (point - (Vector2)Center).sqrMagnitude;

        internal bool Covers(Vector2 point) =>
            combatActive && IsLit && DistanceSquared(point) <= Radius * Radius;

        private bool IsLit =>
            isActiveAndEnabled && owner != null && owner.isActiveAndEnabled && !owner.IsDead && lamp != null;

        internal void SetCombatActive(bool active)
        {
            if (combatActive == active) return;
            if (active)
            {
                rippleStartedAt = Time.time;
                rippleStoppedAt = float.NegativeInfinity;
            }
            else
            {
                rippleStoppedAt = Time.time;
            }
            combatActive = active;
        }

        private void OnDisable()
        {
            combatActive = false;
            rippleStoppedAt = float.NegativeInfinity;
            if (rangeRing != null) rangeRing.enabled = false;
            if (halo != null) halo.enabled = false;
            if (rays != null) rays.enabled = false;
            if (lampLight != null) lampLight.enabled = false;
        }

        private void LateUpdate()
        {
            bool lit = IsLit;
            if (lampLight != null) lampLight.enabled = lit;
            if (rangeRing != null)
            {
                float time = Time.time;
                float fadeAge = time - rippleStoppedAt;
                rangeRing.enabled = lit && (combatActive || fadeAge < rippleFadeOutSeconds);
                if (rangeRing.enabled && rangeRing.sprite != null)
                {
                    Transform ring = rangeRing.transform;
                    ring.SetPositionAndRotation(Center, Quaternion.identity);
                    Vector3 parentScale = ring.parent.lossyScale;
                    Vector2 spriteSize = rangeRing.sprite.bounds.size;
                    float diameter = 2f * Radius;
                    ring.localScale = new Vector3(
                        diameter / (spriteSize.x * Mathf.Abs(parentScale.x)),
                        diameter / (spriteSize.y * Mathf.Abs(parentScale.y)), 1f);
                    rippleProperties ??= new MaterialPropertyBlock();
                    rangeRing.GetPropertyBlock(rippleProperties);
                    rippleProperties.SetFloat(RippleAgeId, time - rippleStartedAt);
                    float stopAge = combatActive ? -1f : rippleStoppedAt - rippleStartedAt;
                    float opacity = combatActive ? 1f :
                        1f - Mathf.SmoothStep(0f, 1f, fadeAge / rippleFadeOutSeconds);
                    rippleProperties.SetVector(RippleShutdownId, new Vector4(stopAge, opacity, 0f, 0f));
                    rangeRing.SetPropertyBlock(rippleProperties);
                }
            }

            float pulse = Mathf.Repeat(Time.time * 1.45f, 1f);
            if (halo != null)
            {
                halo.enabled = lit;
                halo.color = new Color(1f, .75f, .42f, combatActive ? .97f : .84f);
                halo.transform.localScale = Vector3.one * (1.62f + .09f * Mathf.Sin(pulse * 2f * Mathf.PI));
            }
            if (rays != null)
            {
                rays.enabled = lit;
                float flare = Mathf.Sin(pulse * Mathf.PI);
                rays.color = new Color(1f, .88f, .60f, Mathf.Lerp(.36f, combatActive ? .96f : .84f, flare));
                rays.transform.localScale = Vector3.one * Mathf.Lerp(1.05f, 1.43f, flare);
            }
        }
    }
}
