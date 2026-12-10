using SB.Core;
using SB.Scripts.Boss.Kraken;
using UnityEngine;

namespace SB.Scripts.Commander
{
    internal sealed class LightningStrikeVisual : MonoBehaviour
    {
        private const int BoltSortingOrder = 100;

        private LightningStrikeSkillData data;
        private SpriteRenderer bolt;
        private SpriteRenderer impact;
        private SpriteRenderer hitArcs;
        private SpriteRenderer targetBody;
        private Enemy struckTarget;
        private int struckGeneration;
        private float fadeElapsed;
        private bool impactStarted;

        public static LightningStrikeVisual Create(Transform parent, LightningStrikeSkillData data, System.Random random)
        {
            var root = new GameObject("Lightning Bolt");
            root.transform.SetParent(parent, false);
            var visual = root.AddComponent<LightningStrikeVisual>();
            visual.enabled = false;
            visual.data = data;
            bool mirror = random.Next(2) != 0;
            visual.bolt = visual.AddSprite("PixelFX Bolt", BoltSortingOrder, mirror);
            visual.impact = visual.AddSprite("PixelFX Impact", BoltSortingOrder + 1, !mirror);
            if (data.HitArcFrames.Length > 0)
                visual.hitArcs = visual.AddSprite("PixelFX Hit Arcs", BoltSortingOrder - 1, mirror);

            Sprite firstBolt = data.DescentFrames[0];
            float heightAbovePivot = (firstBolt.rect.height - firstBolt.pivot.y) / firstBolt.pixelsPerUnit;
            visual.bolt.transform.localScale = Vector3.one * (data.StrikeHeight / heightAbovePivot);
            if (data.ImpactFrames.Length > 0)
            {
                Sprite firstImpact = data.ImpactFrames[0];
                float canvasWidth = firstImpact.rect.width / firstImpact.pixelsPerUnit;
                visual.impact.transform.localScale = Vector3.one * (data.ImpactVisualWidth / canvasWidth);
            }

            return visual;
        }

        public void SetPosition(Vector3 position) => transform.position = position;

        public void Hide() => gameObject.SetActive(false);

        public void Reveal(float progress) => ShowFrame(bolt, data.DescentFrames, progress);

        public void BeginFade()
        {
            ShowFrame(bolt, data.BoltFadeFrames, 0f);
            enabled = true;
        }

        public void ShowImpact(Enemy target, int spawnGeneration)
        {
            impactStarted = true;
            ShowFrame(impact, data.ImpactFrames, 0f);
            if (hitArcs == null || target == null || target.SpawnGeneration != spawnGeneration)
                return;

            targetBody = target switch
            {
                SeaCreatureEnemy creature => creature.BodyRenderer,
                KrakenPartEnemy kraken => kraken.Presentation?.BodyRenderer,
                _ => target.GetCompo<EntityAnimator>()?.RuntimeAnimator?.GetComponent<SpriteRenderer>()
            };
            if (targetBody == null)
                return;

            struckTarget = target;
            struckGeneration = spawnGeneration;
            ShowFrame(hitArcs, data.HitArcFrames, 0f);
            PositionHitArcs();
        }

        private void Update()
        {
            fadeElapsed += Time.deltaTime;
            ShowFrame(bolt, data.BoltFadeFrames, fadeElapsed / data.BoltFadeDuration);
            if (impactStarted)
                ShowFrame(impact, data.ImpactFrames, fadeElapsed / data.ImpactVisualDuration);
            if (hitArcs != null && hitArcs.enabled)
                ShowFrame(hitArcs, data.HitArcFrames, fadeElapsed / data.HitArcDuration);
            if (!bolt.enabled && !impact.enabled && (hitArcs == null || !hitArcs.enabled))
                enabled = false;
        }

        private void LateUpdate()
        {
            if (hitArcs != null && hitArcs.enabled)
                PositionHitArcs();
        }

        private void PositionHitArcs()
        {
            if (struckTarget == null || !struckTarget.isActiveAndEnabled ||
                struckTarget.SpawnGeneration != struckGeneration || targetBody == null ||
                !targetBody.enabled || !targetBody.gameObject.activeInHierarchy || targetBody.forceRenderingOff)
            {
                hitArcs.enabled = false;
                return;
            }

            Bounds body = targetBody.bounds;
            Vector3 canvas = hitArcs.sprite.bounds.size;
            float bodyScale = data.HitArcBodyScale;
            hitArcs.transform.position = body.center;
            hitArcs.transform.localScale = new Vector3(
                body.size.x / canvas.x * bodyScale, body.size.y / canvas.y * bodyScale, 1f);
        }

        private SpriteRenderer AddSprite(string name, int order, bool mirror)
        {
            var child = new GameObject(name);
            child.transform.SetParent(transform, false);
            var renderer = child.AddComponent<SpriteRenderer>();
            renderer.sortingLayerName = "Projectile";
            renderer.sortingOrder = order;
            renderer.flipX = mirror;
            renderer.enabled = false;
            return renderer;
        }

        private static void ShowFrame(SpriteRenderer renderer, Sprite[] frames, float progress)
        {
            if (frames.Length == 0 || progress >= 1f)
            {
                renderer.enabled = false;
                return;
            }

            renderer.sprite = frames[Mathf.FloorToInt(progress * frames.Length)];
            renderer.enabled = true;
        }
    }
}
