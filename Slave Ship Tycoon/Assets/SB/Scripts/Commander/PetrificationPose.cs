using SB.Core;
using UnityEngine;

namespace SB.Scripts.Commander
{
    internal sealed class PetrificationPose
    {
        private static readonly int StoneId = Shader.PropertyToID("_PetrifyStone");
        private static readonly int BoundsId = Shader.PropertyToID("_PetrifyBounds");
        private readonly SpriteRenderer[] renderers;
        private readonly MaterialPropertyBlock properties = new();
        private readonly Animator animator;
        private readonly float originalAnimatorSpeed;
        private readonly Material plainSpriteStoneMaterial;
        private readonly SpriteRenderer body;
        private readonly SpriteRenderer heldFish;
        private Material originalBodyMaterial;
        private Material originalFishMaterial;
        private float motionTime = Time.time;

        internal PetrificationPose(Enemy enemy, SpriteRenderer body, Material plainSpriteStoneMaterial)
        {
            renderers = enemy.GetComponentsInChildren<SpriteRenderer>(true);
            animator = enemy.GetCompo<EntityAnimator>()?.RuntimeAnimator;
            originalAnimatorSpeed = animator != null ? animator.speed : 1f;
            this.body = body;
            heldFish = (enemy as SeaCreatureEnemy)?.HeldFishRenderer;
            this.plainSpriteStoneMaterial = plainSpriteStoneMaterial;
            originalBodyMaterial = ApplyPlainSpriteMaterial(body);
            originalFishMaterial = ApplyPlainSpriteMaterial(heldFish);
        }

        internal void Apply(Bounds bounds, float coverage, float motionSpeed, float release, float delta)
        {
            motionTime = Mathf.Min(Time.time, motionTime + delta * motionSpeed);
            if (animator != null)
                animator.speed = originalAnimatorSpeed * motionSpeed;
            Write(new Vector4(coverage, release, 1f, motionTime),
                new Vector4(bounds.center.x, bounds.min.y, Mathf.Max(0.05f, bounds.size.y), 0f));
        }

        internal void Clear()
        {
            if (animator != null)
                animator.speed = originalAnimatorSpeed;
            Write(Vector4.zero, Vector4.zero);
            RestoreMaterial(body, originalBodyMaterial);
            RestoreMaterial(heldFish, originalFishMaterial);
        }

        private Material ApplyPlainSpriteMaterial(SpriteRenderer renderer)
        {
            if (renderer == null || plainSpriteStoneMaterial == null) return null;
            Material material = renderer.sharedMaterial;
            if (material == null || material.shader.name != "Sprites/Default") return null;
            renderer.sharedMaterial = plainSpriteStoneMaterial;
            return material;
        }

        private void RestoreMaterial(SpriteRenderer renderer, Material material)
        {
            if (renderer != null && material != null && renderer.sharedMaterial == plainSpriteStoneMaterial)
                renderer.sharedMaterial = material;
        }

        private void Write(Vector4 stone, Vector4 bounds)
        {
            foreach (SpriteRenderer renderer in renderers)
            {
                if (renderer == null) continue;
                Material material = renderer.sharedMaterial;
                if (material == null || !material.HasProperty(StoneId)) continue;
                renderer.GetPropertyBlock(properties);
                properties.SetVector(StoneId, stone);
                properties.SetVector(BoundsId, bounds);
                renderer.SetPropertyBlock(properties);
            }
        }
    }
}
