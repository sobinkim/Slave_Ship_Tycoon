using SB.Scripts.Visual;
using UnityEngine;

namespace SB.Scripts.Bounty
{
    [DisallowMultipleComponent, DefaultExecutionOrder(-50)]
    public sealed class PursuitCameraMotion : MonoBehaviour
    {
        [Header("Scene references")]
        [SerializeField] private BountyPursuitController pursuit;
        [SerializeField] private SeaCreatureSurvivalDirector voyage;
        [SerializeField] private CameraImpactShake cameraEffects;

        [Header("Acceleration lag")]
        [SerializeField, Min(0f), Tooltip("고속 추격 중 카메라가 뒤처지는 기본 거리입니다. 월드 단위입니다.")]
        private float highSpeedLagDistance = .7f;
        [SerializeField, Min(0f), Tooltip("속도가 증가하는 순간에 추가하는 짧은 지연 거리입니다.")]
        private float accelerationLagDistance = .7f;
        [SerializeField, Min(0f), Tooltip("모든 추적 이동을 합친 카메라 후퇴 거리의 상한입니다.")]
        private float maximumLagDistance = .95f;
        [SerializeField, Range(.01f, 1f), Tooltip("순항→적 급가속 속도 구간 중 카메라 반응이 최대가 되는 비율입니다.")]
        private float fullSpeedProgress = .5f;
        [SerializeField, Min(.01f), Tooltip("최소 추종 거리에서 이만큼 벌어지면 고속 추격 구도를 유지합니다. 가까워지면 원래 구도로 돌아갑니다.")]
        private float additionalGapForFullLag = 1.5f;
        [SerializeField, Min(.01f)] private float lagResponseSeconds = .08f;
        [SerializeField, Min(.01f)] private float returnSeconds = .55f;
        [SerializeField, Range(0f, 1f), Tooltip("Camera lag and pulse strength during normal voyages.")]
        private float voyageMotionScale = .55f;
        [SerializeField, Min(.01f), Tooltip("Camera return response while a normal voyage slows down and ends.")]
        private float voyageReturnSeconds = .18f;
        [SerializeField, Min(.01f), Tooltip("추가 지연과 짧은 흔들림의 크기를 정하는 가속도 기준입니다.")]
        private float accelerationForFullEffect = 3.5f;

        [Header("Short acceleration pulse")]
        [SerializeField, Min(0f), Tooltip("가속 순간의 상하 흔들림 최대 거리입니다. 지속적인 고속 흔들림은 추가하지 않습니다.")]
        private float pulseDistance = .075f;
        [SerializeField, Min(.01f)] private float pulseSeconds = .35f;
        [SerializeField, Min(.01f)] private float pulseFrequency = 5f;
        [SerializeField, Min(.01f)] private float minimumPulseAcceleration = 1f;
        [SerializeField, Min(0f)] private float pulseCooldownSeconds = 1.1f;

        private float horizontalOffset;
        private float horizontalVelocity;
        private float previousSpeed;
        private float pulseElapsed;
        private float pulseAmplitude;
        private float nextPulseTime;
        private bool wasMoving;
        private bool wasAccelerating;

        public Vector2 Offset { get; private set; }

        private void Awake()
        {
            if ((pursuit != null || voyage != null) && cameraEffects != null) return;
            Debug.LogError("추적 카메라의 컨트롤러와 기존 카메라 효과를 연결하세요.", this);
            enabled = false;
        }

        private void OnEnable()
        {
            if (pursuit != null) pursuit.Changed += HandlePursuitChanged;
        }

        private void Update()
        {
            if (cameraEffects == null) return;
            bool pursuitRunning = pursuit != null && pursuit.isActiveAndEnabled &&
                pursuit.State != PursuitState.Inactive && pursuit.State != PursuitState.Entering;
            bool voyageRunning = voyage != null && voyage.IsRunning;
            if (!pursuitRunning && !voyageRunning)
            {
                ResetMotion();
                return;
            }
            float deltaTime = Time.deltaTime;
            if (deltaTime <= 0f) return;
            var motor = pursuitRunning ? pursuit.Motor : null;
            var definition = pursuitRunning ? pursuit.Definition : null;
            bool chasing = pursuitRunning && pursuit.State == PursuitState.Chasing && motor != null &&
                motor.IsRunning && definition != null;
            bool sailing = !pursuitRunning && voyageRunning && voyage.IsSailing;
            bool moving = chasing || sailing;
            float targetLag = 0f;
            if (moving)
            {
                float speed = chasing ? motor.PlayerSpeed : voyage.SailingSpeed;
                float acceleration = wasMoving ? Mathf.Max(0f, (speed - previousSpeed) / deltaTime) : 0f;
                previousSpeed = speed;
                float accelerationStrength = Mathf.Clamp01(acceleration / accelerationForFullEffect);
                float speedProgress = sailing ? Mathf.Clamp01(speed / voyage.CruiseSpeed) :
                    Mathf.InverseLerp(definition.CruiseSpeed,
                        Mathf.Lerp(definition.CruiseSpeed, definition.BurstSpeed, fullSpeedProgress), speed);
                float speedStrength = Mathf.SmoothStep(0f, 1f, speedProgress);
                float distanceStrength = sailing ? 1f : Mathf.SmoothStep(0f, 1f,
                    Mathf.InverseLerp(motor.FollowDistance, motor.FollowDistance + additionalGapForFullLag, motor.Gap));
                float motionScale = sailing ? voyageMotionScale : 1f;
                targetLag = motionScale * Mathf.Min(maximumLagDistance, speedStrength *
                    (highSpeedLagDistance * distanceStrength + accelerationLagDistance * accelerationStrength));
                bool accelerating = acceleration >= minimumPulseAcceleration;
                if (accelerating && !wasAccelerating && Time.time >= nextPulseTime)
                {
                    pulseElapsed = 0f;
                    pulseAmplitude = motionScale * pulseDistance * accelerationStrength;
                    nextPulseTime = Time.time + pulseCooldownSeconds;
                }
                wasAccelerating = accelerating;
            }
            else
            {
                if (wasMoving) horizontalVelocity = 0f;
                wasAccelerating = false;
                pulseAmplitude = 0f;
            }
            wasMoving = moving;
            float settleSeconds = pursuitRunning ? returnSeconds : voyageReturnSeconds;
            float response = targetLag > -horizontalOffset ? lagResponseSeconds : settleSeconds;
            horizontalOffset = Mathf.SmoothDamp(horizontalOffset, -targetLag,
                ref horizontalVelocity, Mathf.Max(.01f, response), Mathf.Infinity, deltaTime);
            if (Mathf.Abs(horizontalOffset) < .00001f && targetLag == 0f)
                horizontalOffset = horizontalVelocity = 0f;
            pulseElapsed += deltaTime;
            float envelope = Mathf.Clamp01(1f - pulseElapsed / Mathf.Max(.01f, pulseSeconds));
            float y = Mathf.Sin(pulseElapsed * pulseFrequency * Mathf.PI * 2f) * pulseAmplitude * envelope * envelope;
            Offset = new Vector2(horizontalOffset, y);
            cameraEffects.SetPursuitOffset(Offset);
        }

        private void HandlePursuitChanged()
        {
            if (pursuit.State == PursuitState.Inactive || pursuit.State == PursuitState.Entering) ResetMotion();
        }

        private void ResetMotion()
        {
            horizontalOffset = horizontalVelocity = previousSpeed = 0f;
            pulseElapsed = pulseAmplitude = nextPulseTime = 0f;
            wasMoving = wasAccelerating = false;
            Offset = Vector2.zero;
            if (cameraEffects != null) cameraEffects.SetPursuitOffset(Vector2.zero);
        }

        private void OnDisable()
        {
            if (pursuit != null) pursuit.Changed -= HandlePursuitChanged;
            ResetMotion();
        }
    }
}
