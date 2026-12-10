using System.Collections.Generic;
using UnityEngine;

namespace SB.Scripts
{
    internal static class BattleTimePause
    {
        private static readonly HashSet<MonoBehaviour> owners = new();
        private static float resumeTimeScale;

        internal static void Pause(MonoBehaviour owner)
        {
            if (!Application.isPlaying || !owners.Add(owner)) return;
            if (owners.Count != 1) return;

            resumeTimeScale = Time.timeScale;
            Time.timeScale = 0f;
        }

        internal static void Resume(MonoBehaviour owner)
        {
            if (!owners.Remove(owner) || owners.Count != 0) return;
            Time.timeScale = resumeTimeScale;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            if (owners.Count > 0) Time.timeScale = resumeTimeScale;
            owners.Clear();
        }
    }
}
