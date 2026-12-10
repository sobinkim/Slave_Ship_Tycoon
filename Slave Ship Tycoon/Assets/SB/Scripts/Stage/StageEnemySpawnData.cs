using System;
using System.Collections.Generic;
using UnityEngine;

namespace SB.Scripts
{
    public readonly struct StageEnemySpawnData
    {
        private readonly Enemy[] enemies;
        private readonly IReadOnlyList<Transform> formationSlots;

        public IReadOnlyList<Enemy> Enemies => enemies ?? Array.Empty<Enemy>();
        public IReadOnlyList<Transform> FormationSlots => formationSlots ?? Array.Empty<Transform>();
        public int SpawnedEnemyCount => enemies?.Length ?? 0;

        public StageEnemySpawnData(IReadOnlyList<Enemy> spawnedEnemies, IReadOnlyList<Transform> formationSlots = null)
        {
            this.formationSlots = formationSlots;
            enemies = new Enemy[spawnedEnemies?.Count ?? 0];

            for (int i = 0; i < enemies.Length; i++)
                enemies[i] = spawnedEnemies[i];
        }
    }
}
