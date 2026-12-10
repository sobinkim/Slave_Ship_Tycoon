using System.Collections.Generic;
using UnityEngine;

namespace SB.Scripts.Projectiles
{
    internal static class PlayerProjectileVisuals
    {
        private static readonly HashSet<Renderer[]> active = new();

        internal static IReadOnlyCollection<Renderer[]> Active => active;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => active.Clear();

        internal static void SetSource(Component projectile, Ship source, ref Renderer[] renderers)
        {
            if (source != null && source.myShipData.ShipType is ShipType.MainShip or ShipType.EscortShip)
            {
                renderers ??= projectile.GetComponentsInChildren<Renderer>(true);
                active.Add(renderers);
                return;
            }

            Unregister(renderers);
        }

        internal static void Unregister(Renderer[] renderers)
        {
            if (renderers != null)
                active.Remove(renderers);
        }
    }
}
