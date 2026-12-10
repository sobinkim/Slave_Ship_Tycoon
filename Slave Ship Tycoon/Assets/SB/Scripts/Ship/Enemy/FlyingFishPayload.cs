using SB.Scripts.Projectiles;
using UnityEngine;

namespace SB.Scripts
{
    [CreateAssetMenu(menuName = "SB/Sea Creatures/Flying Fish Payload")]
    public sealed class FlyingFishPayload : ScriptableObject
    {
        [SerializeField] private Sprite sprite;
        [SerializeField] private Vector2 mountOffset;
        [SerializeField, Min(.01f)] private float spriteScale = 1f;
        [SerializeField, Min(0f)] private float contactDamage = 16f;
        [SerializeField] private SmokeCloudEffect smokeCloudPrefab;

        public Sprite Sprite => sprite;
        public Vector2 MountOffset => mountOffset;
        public float SpriteScale => spriteScale;
        public float ContactDamage => contactDamage;

        internal void ApplyImpact(Ship target, Vector3 point)
        {
            SmokeCloudEffect.ApplyTo(target, smokeCloudPrefab, point);
        }
    }
}
