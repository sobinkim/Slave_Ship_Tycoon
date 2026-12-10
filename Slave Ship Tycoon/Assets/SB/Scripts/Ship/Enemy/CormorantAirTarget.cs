using System;
using System.Collections.Generic;
using SB.Scripts.Projectiles;
using UnityEngine;

namespace SB.Scripts
{
    internal sealed class CormorantAirTarget : IInterceptableFlight
    {
        private static readonly List<IInterceptableFlight> targets = new();
        private readonly SeaCreatureEnemy owner;
        private InterceptorProjectile reservation;
        private bool active;

        internal static IReadOnlyList<IInterceptableFlight> Active => targets;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry() => targets.Clear();

        internal CormorantAirTarget(SeaCreatureEnemy owner) => this.owner = owner;

        public Ship IntendedTarget => null;
        public int FlightGeneration => owner.SpawnGeneration;
        public bool IsFlying => active && owner != null && owner.isActiveAndEnabled &&
                                owner.IsEngaged && !owner.IsDead;
        public bool CanBeIntercepted => IsFlying && reservation == null;
        public Vector3 FlightPosition => owner.transform.position;
        public float RemainingPredictionSeconds => float.PositiveInfinity;
        public float LastStepImpactFraction => 1f;
        public event Action<IInterceptableFlight> FlightEnded;

        internal void Activate()
        {
            if (active) return;
            active = true;
            targets.Add(this);
        }

        internal void Deactivate()
        {
            if (!active) return;
            active = false;
            targets.Remove(this);
            FlightEnded?.Invoke(this);
            reservation = null;
        }

        public bool TryPredictPosition(float secondsFromNow, out Vector3 position)
        {
            position = FlightPosition;
            return IsFlying;
        }

        public Vector3 EvaluateLastStepPosition(float fraction) => FlightPosition;

        public bool TryReserveInterception(InterceptorProjectile interceptor)
        {
            if (interceptor == null || !CanBeIntercepted) return false;
            reservation = interceptor;
            return true;
        }

        public void ReleaseInterceptionReservation(InterceptorProjectile interceptor)
        {
            if (reservation == interceptor) reservation = null;
        }

        public bool TryIntercept(InterceptorProjectile interceptor, int generation, Vector3 targetPosition)
        {
            if (!IsFlying || generation != FlightGeneration || reservation != interceptor || interceptor == null)
                return false;
            return owner.ApplyInterceptorDamage(interceptor.Damage, targetPosition);
        }
    }
}
