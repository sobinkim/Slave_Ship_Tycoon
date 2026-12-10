using SB.Core.EventBus;
using UnityEngine;

namespace SB.Scripts.Visual
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class CameraImpactShake : MonoBehaviour
    {
        [Header("Repeated Impacts")]
        [SerializeField, Min(0f), Tooltip("한 번 흔들린 뒤 다음 명중 흔들림까지 쉬는 시간(초)")]
        private float cooldownSeconds = 0.12f;

        private Camera shakeCamera;
        private Vector3 lastLocalOffset;
        private Vector3 pursuitOffset;
        private float remainingSeconds;
        private float durationSeconds;
        private float distanceUnits;
        private float nextAllowedShakeTime;
        private CameraShakeMotion motion;
        private readonly System.Random kickRandom = new();
        private int lastShakeFrame = -1;
        private int lastKickFrame = -1;
        private float lateralKick;
        private float reboundFrequency;

        public Vector2 PursuitOffset => pursuitOffset;
        internal Vector2 ImpactViewportOffset { get; private set; }
        internal event System.Action<Vector2> ImpactViewportOffsetChanged;

        private void Awake() => shakeCamera = GetComponent<Camera>();

        public void SetPursuitOffset(Vector2 offset)
        {
            Vector3 next = isActiveAndEnabled ? (Vector3)offset : Vector3.zero;
            if (pursuitOffset == next) return;
            transform.localPosition += next - pursuitOffset;
            pursuitOffset = next;
        }

        private void OnEnable()
        {
            Bus<CameraShakeRequestedEvent>.OnEvent += HandleShakeRequested;
        }

        private void OnDisable()
        {
            Bus<CameraShakeRequestedEvent>.OnEvent -= HandleShakeRequested;
            transform.localPosition -= lastLocalOffset + pursuitOffset;
            lastLocalOffset = Vector3.zero;
            pursuitOffset = Vector3.zero;
            remainingSeconds = 0f;
            nextAllowedShakeTime = 0f;
            lastShakeFrame = -1;
            lastKickFrame = -1;
            lateralKick = 0f;
            PublishImpactViewportOffset(Vector2.zero);
        }

        private void LateUpdate()
        {
            if (Time.deltaTime <= 0f) return;
            Vector3 baseLocalPosition = transform.localPosition - lastLocalOffset - pursuitOffset;
            lastLocalOffset = Vector3.zero;

            if (remainingSeconds > 0f)
            {
                float strength = remainingSeconds / durationSeconds;
                remainingSeconds = Mathf.Max(0f, remainingSeconds - Time.deltaTime);
                if (motion == CameraShakeMotion.Heartbeat)
                {
                    // Peak with the heart's expansion, then return to center before the next beat.
                    float pulse = Mathf.Sin((1f - strength) * Mathf.PI);
                    lastLocalOffset = Vector3.down * (distanceUnits * pulse * pulse * pulse);
                }
                else if (motion == CameraShakeMotion.VerticalKick)
                {
                    float progress = 1f - strength;
                    float verticalRecoil = -Mathf.Cos(progress * Mathf.PI * reboundFrequency);
                    float lateralRecoil = Mathf.Cos(progress * Mathf.PI * 2.4f) * lateralKick;
                    lastLocalOffset = new Vector3(lateralRecoil, verticalRecoil, 0f) *
                        (distanceUnits * strength * strength);
                }
                else if (motion == CameraShakeMotion.DownwardKick)
                {
                    lastLocalOffset = Vector3.down * (distanceUnits * strength * strength);
                }
                else
                {
                    Vector2 offset = Random.insideUnitCircle * (distanceUnits * remainingSeconds / durationSeconds);
                    lastLocalOffset = new Vector3(offset.x, offset.y, 0f);
                }
            }

            transform.localPosition = baseLocalPosition + lastLocalOffset + pursuitOffset;
            PublishImpactViewportOffset(ProjectImpactOffset());
        }

        private Vector2 ProjectImpactOffset()
        {
            if (lastLocalOffset == Vector3.zero || !shakeCamera.orthographic) return Vector2.zero;

            Transform parent = transform.parent;
            Vector3 worldOffset = parent != null ? parent.TransformVector(lastLocalOffset) : lastLocalOffset;
            Vector3 cameraOffset = transform.InverseTransformDirection(worldOffset);
            float viewHeight = 2f * shakeCamera.orthographicSize;
            return new Vector2(-cameraOffset.x / (viewHeight * shakeCamera.aspect), -cameraOffset.y / viewHeight);
        }

        private void PublishImpactViewportOffset(Vector2 offset)
        {
            if (ImpactViewportOffset == offset) return;
            ImpactViewportOffset = offset;
            ImpactViewportOffsetChanged?.Invoke(offset);
        }

        private void HandleShakeRequested(CameraShakeRequestedEvent evt)
        {
            if (evt.DistanceUnits <= 0f || evt.DurationSeconds <= 0f)
                return;

            if (!evt.Restart && (remainingSeconds > 0f || Time.time < nextAllowedShakeTime))
                return;

            // Concurrent hits share one camera kick. Keep the strongest request in the frame.
            if (lastShakeFrame == Time.frameCount &&
                (evt.DistanceUnits < distanceUnits ||
                 (evt.DistanceUnits == distanceUnits && evt.DurationSeconds <= durationSeconds)))
                return;

            lastShakeFrame = Time.frameCount;
            distanceUnits = evt.DistanceUnits;
            durationSeconds = evt.DurationSeconds;
            remainingSeconds = evt.DurationSeconds;
            motion = evt.Motion;
            nextAllowedShakeTime = Time.time + durationSeconds + cooldownSeconds;

            // A simultaneous volley shares one direction. A later hit kicks toward the opposite side.
            if (motion == CameraShakeMotion.VerticalKick && lastKickFrame != Time.frameCount)
            {
                lastKickFrame = Time.frameCount;
                float side = lateralKick > 0f ? -1f : 1f;
                lateralKick = side * Mathf.Lerp(0.24f, 0.52f, (float)kickRandom.NextDouble());
                reboundFrequency = Mathf.Lerp(1.45f, 1.8f, (float)kickRandom.NextDouble());
            }
        }
    }
}
