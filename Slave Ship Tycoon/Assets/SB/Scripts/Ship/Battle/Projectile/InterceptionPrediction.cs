using System;
using System.Collections.Generic;
using UnityEngine;

namespace SB.Scripts.Projectiles
{
    internal interface IInterceptableFlight
    {
        Ship IntendedTarget { get; }
        int FlightGeneration { get; }
        bool CanBeIntercepted { get; }
        bool IsFlying { get; }
        Vector3 FlightPosition { get; }
        float RemainingPredictionSeconds { get; }
        float LastStepImpactFraction { get; }
        event Action<IInterceptableFlight> FlightEnded;
        bool TryPredictPosition(float secondsFromNow, out Vector3 position);
        Vector3 EvaluateLastStepPosition(float fraction);
        bool TryReserveInterception(InterceptorProjectile interceptor);
        void ReleaseInterceptionReservation(InterceptorProjectile interceptor);
        bool TryIntercept(InterceptorProjectile interceptor, int generation, Vector3 targetPosition);
    }

    internal static class InterceptableCreatureFlights
    {
        private static readonly List<IInterceptableFlight> flights = new();

        internal static IReadOnlyList<IInterceptableFlight> Active => flights;

        internal static void Register(IInterceptableFlight flight) => flights.Add(flight);

        internal static void Unregister(IInterceptableFlight flight) => flights.Remove(flight);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => flights.Clear();
    }

    public static class InterceptionPrediction
    {
        private const int SearchSteps = 64;
        private const int RefinementSteps = 14;

        // Find the earliest meeting point on the actual committed curve, including acceleration.
        public static bool TrySolve(BaseProjectile target, Vector3 origin, float speed,
            float minimumFlightSeconds, float impactMarginSeconds, out Vector3 point, out float seconds)
            => TrySolve(target != null ? (IInterceptableFlight)target : null, origin, speed,
                minimumFlightSeconds, impactMarginSeconds, out point, out seconds);

        internal static bool TrySolve(IInterceptableFlight target, Vector3 origin, float speed,
            float minimumFlightSeconds, float impactMarginSeconds, out Vector3 point, out float seconds)
        {
            point = default;
            seconds = 0f;
            if (target == null || !target.CanBeIntercepted || speed <= 0f) return false;
            if (target is CormorantAirTarget)
            {
                point = target.FlightPosition;
                seconds = Vector3.Distance(origin, point) / speed;
                return seconds >= minimumFlightSeconds;
            }
            float end = target.RemainingPredictionSeconds - impactMarginSeconds;
            if (end < minimumFlightSeconds) return false;
            float previousTime = 0f;
            for (int i = 0; i <= SearchSteps; i++)
            {
                float time = Mathf.Lerp(minimumFlightSeconds, end, i / (float)SearchSteps);
                if (!target.TryPredictPosition(time, out Vector3 candidate)) return false;
                if (Vector3.Distance(origin, candidate) > speed * time)
                {
                    previousTime = time;
                    continue;
                }
                // Reaching before the minimum visible flight is not an eligible shot.
                if (i == 0) return false;
                float lower = previousTime;
                float upper = time;
                for (int step = 0; step < RefinementSteps; step++)
                {
                    float middle = (lower + upper) * .5f;
                    target.TryPredictPosition(middle, out candidate);
                    if (Vector3.Distance(origin, candidate) > speed * middle) lower = middle;
                    else upper = middle;
                }
                seconds = upper;
                return target.TryPredictPosition(seconds, out point);
            }
            return false;
        }

        public static bool SweptHit(Vector3 projectileStart, Vector3 projectileEnd,
            Vector3 targetStart, Vector3 targetEnd, float radius, out float fraction)
        {
            Vector3 start = projectileStart - targetStart;
            Vector3 delta = (projectileEnd - targetEnd) - start;
            fraction = delta.sqrMagnitude > Mathf.Epsilon
                ? Mathf.Clamp01(-Vector3.Dot(start, delta) / delta.sqrMagnitude) : 0f;
            return (start + delta * fraction).sqrMagnitude <= radius * radius;
        }
    }
}
