using UnityEngine;

namespace SB.Scripts.Projectiles
{
    public sealed class HarpoonFlightTrail : MonoBehaviour
    {
        [SerializeField] private BaseProjectile projectile;
        [SerializeField] private SpriteRenderer projectileRenderer;
        [SerializeField] private TrailRenderer coreTrail;
        [SerializeField] private LineRenderer[] windLines = new LineRenderer[0];
        [SerializeField, Min(0.01f)] private float trailSeconds = 0.18f;
        [SerializeField, Min(0.01f)] private float maximumTrailLength = 1.05f;
        [SerializeField, Min(0.01f)] private float windInterval = 0.055f;
        [SerializeField, Min(0.01f)] private float windLifetime = 0.13f;
        [SerializeField] private Color ivory = new Color(1f, 0.94f, 0.78f, 0.85f);
        [SerializeField] private Color launchGold = new Color(1f, 0.76f, 0.3f, 0.9f);

        private struct Streak
        {
            public Vector3 Position;
            public Vector3 Direction;
            public float Age;
            public float Length;
        }

        private Streak[] streaks;
        private Vector3 previousPosition;
        private float flightAge;
        private float windRemaining;
        private int generation = -1;
        private int nextStreak;

        private void OnEnable()
        {
            if (streaks == null || streaks.Length != windLines.Length)
                streaks = new Streak[windLines.Length];
            ResetTrail();
        }

        private void ResetTrail()
        {
            generation = -1;
            flightAge = 0f;
            windRemaining = 0f;
            nextStreak = 0;
            previousPosition = transform.position;
            if (coreTrail != null)
            {
                coreTrail.emitting = false;
                coreTrail.Clear();
            }
            for (int i = 0; i < windLines.Length; i++)
            {
                if (windLines[i] != null) windLines[i].enabled = false;
                if (streaks != null) streaks[i].Age = windLifetime;
            }
        }

        private void LateUpdate()
        {
            if (projectile == null || projectileRenderer == null || coreTrail == null) return;
            if (generation != projectile.FlightGeneration)
            {
                ResetTrail();
                generation = projectile.FlightGeneration;
            }

            float delta = Time.deltaTime;
            if (delta <= 0f) return;
            Vector3 movement = transform.position - previousPosition;
            float speed = movement.magnitude / delta;
            Vector3 direction = movement.sqrMagnitude > 0.000001f ? movement.normalized : transform.right;
            previousPosition = transform.position;
            coreTrail.emitting = projectile.IsFlying;
            coreTrail.sortingLayerID = projectileRenderer.sortingLayerID;
            coreTrail.sortingOrder = projectileRenderer.sortingOrder - 1;

            if (projectile.IsFlying)
            {
                flightAge += delta;
                coreTrail.time = Mathf.Min(trailSeconds, maximumTrailLength / Mathf.Max(0.1f, speed));
                coreTrail.startColor = Color.Lerp(launchGold, ivory, Mathf.Clamp01(flightAge / 0.1f));
                windRemaining -= delta;
                if (windRemaining <= 0f && streaks.Length > 0)
                {
                    float side = nextStreak % 2 == 0 ? 1f : -1f;
                    streaks[nextStreak] = new Streak
                    {
                        Position = transform.TransformPoint(new Vector3(-0.2f, side * 0.095f, 0f)),
                        Direction = direction,
                        Age = 0f,
                        Length = Mathf.Clamp(speed * 0.025f, 0.12f, 0.32f)
                    };
                    nextStreak = (nextStreak + 1) % streaks.Length;
                    windRemaining = windInterval;
                }
            }

            for (int i = 0; i < windLines.Length; i++)
            {
                LineRenderer line = windLines[i];
                if (line == null) continue;
                Streak streak = streaks[i];
                streak.Age += delta;
                streaks[i] = streak;
                line.enabled = streak.Age < windLifetime;
                if (!line.enabled) continue;
                float remaining = 1f - streak.Age / windLifetime;
                Vector3 front = streak.Position - streak.Direction * (streak.Age * 0.35f);
                line.SetPosition(0, front);
                line.SetPosition(1, front - streak.Direction * (streak.Length * Mathf.Lerp(0.6f, 1f, remaining)));
                Color tint = ivory;
                tint.a *= remaining * remaining * 0.8f;
                line.startColor = tint;
                tint.a = 0f;
                line.endColor = tint;
                line.sortingLayerID = projectileRenderer.sortingLayerID;
                line.sortingOrder = projectileRenderer.sortingOrder - 2;
            }
        }

        private void OnDisable() => ResetTrail();
    }
}
