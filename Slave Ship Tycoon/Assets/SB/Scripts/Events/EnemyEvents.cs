namespace SB.Core.EventBus
{
    public readonly struct EnemyWillDespawnEvent : IEvent
    {
        public readonly SB.Scripts.Enemy Enemy;
        public EnemyWillDespawnEvent(SB.Scripts.Enemy enemy) => Enemy = enemy;
    }

    public static class EnemyEvents
    {
        public readonly struct EnemyDead : IEvent
        {
            public readonly Entity Entity;

            public EnemyDead(Entity entity)
            {
                Entity = entity;
            }
        }
    }
}
