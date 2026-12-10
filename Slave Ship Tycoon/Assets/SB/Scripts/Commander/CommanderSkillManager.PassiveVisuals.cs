using System.Collections;
using SB.Core;
using UnityEngine;

namespace SB.Scripts.Commander
{
    public partial class CommanderSkillManager
    {
        private Sprite passiveEmber;

        private Transform GetPassiveVisualRoot()
        {
            if (passiveVisualRoot == null)
            {
                passiveVisualRoot = new GameObject("Captain fruit passives").transform;
                passiveVisualRoot.SetParent(transform, false);
            }

            return passiveVisualRoot;
        }

        private SpriteRenderer CreatePassiveVisual(string name, Sprite sprite, int order = 4300)
        {
            var visual = new GameObject(name) { layer = gameObject.layer };
            visual.transform.SetParent(GetPassiveVisualRoot(), false);
            var renderer = visual.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingLayerName = "Projectile";
            renderer.sortingOrder = order;
            focusPresentation?.IncludeCombatantEffect(renderer);
            return renderer;
        }

        private IEnumerator PassiveLightning(Enemy enemy, LightningStrikeSkillData data, float damage)
        {
            EntityHealth health = enemy.GetCompo<EntityHealth>();
            if (health == null || damage <= 0f || !health.IsAlive) yield break;

            int generation = enemy.SpawnGeneration;
            int version = PassiveBattleVersion;
            LightningStrikeVisual visual = null;
            if (data.DescentFrames.Length > 0 && data.DescentFrames[0] != null)
            {
                visual = LightningStrikeVisual.Create(GetPassiveVisualRoot(), data, passiveLightningRandom);
                foreach (var renderer in visual.GetComponentsInChildren<SpriteRenderer>())
                    focusPresentation?.IncludeCombatantEffect(renderer);
            }

            float descent = Mathf.Max(0.01f, data.DescentDuration);
            for (float age = 0f; age < descent && version == PassiveBattleVersion &&
                 IsPassiveTarget(enemy, generation); age += Time.deltaTime)
            {
                if (visual != null)
                {
                    visual.SetPosition(PassiveHitPoint(enemy));
                    visual.Reveal(age / descent);
                }
                yield return null;
            }

            if (version != PassiveBattleVersion || !IsPassiveTarget(enemy, generation) || !health.IsAlive)
            {
                if (visual != null) Destroy(visual.gameObject);
                yield break;
            }

            Vector3 point = PassiveHitPoint(enemy);
            if (visual != null)
            {
                visual.SetPosition(point);
                visual.BeginFade();
                Destroy(visual.gameObject, data.AfterImpactDuration);
            }

            float before = health.CurrentHealth;
            health.ApplyDamage(damage, point);
            if (health.CurrentHealth >= before) yield break;
            if (visual != null && version == PassiveBattleVersion) visual.ShowImpact(enemy, generation);
            if (version == PassiveBattleVersion) NotifyPassiveTriggered(CommanderSkillType.LightningStrike);
        }

        private IEnumerator PassiveBurn(Enemy enemy, Vector3 impact, float damage, FireArrowRainSkillData data)
        {
            const float fall = 0.19f;
            const int ticks = 4;
            int generation = enemy.SpawnGeneration;
            int version = PassiveBattleVersion;
            EntityHealth health = enemy.GetCompo<EntityHealth>();
            Vector3 offset = impact - PassiveHitPoint(enemy);
            SpriteRenderer arrow = CreatePassiveVisual("Ember arrow", data.ArrowSprite);
            passiveEmber ??= CreatePassiveEmber();
            SpriteRenderer ember = CreatePassiveVisual("Ember", passiveEmber, 4301);
            ember.enabled = false;
            Vector3 above = new(-0.85f, 1.75f, 0f);
            float angle = Mathf.Atan2(-above.y, -above.x) * Mathf.Rad2Deg;
            int ticksApplied = 0;
            for (float age = 0f; version == PassiveBattleVersion && IsPassiveTarget(enemy, generation); age += Time.deltaTime)
            {
                Vector3 point = PassiveHitPoint(enemy) + offset;
                if (age < fall)
                    SetPassiveSprite(arrow, point + above * (1f - age * age / (fall * fall)) + above.normalized * 0.34f,
                        0.78f, angle);
                else
                {
                    float burnAge = age - fall;
                    SetPassiveSprite(arrow, point + above.normalized * 0.21f, 0.56f, angle);
                    ember.enabled = true;
                    SetPassiveSprite(ember, point + Vector3.up * 0.32f, 0.35f + 0.06f * Mathf.Sin(age * 23f), 0f);
                    ember.color = new Color(1f, 1f, 1f, 0.76f + 0.20f * Mathf.Sin(age * 19f));
                    if (ticksApplied == 0) NotifyPassiveTriggered(CommanderSkillType.FireArrowRain);
                    while (ticksApplied < ticks && burnAge >= ticksApplied * CaptainFruitPassive.BurnDuration / (ticks - 1) &&
                           IsPassiveTarget(enemy, generation) && version == PassiveBattleVersion)
                    {
                        ticksApplied++;
                        health?.ApplyDamage(damage / ticks, point);
                    }
                    if (ticksApplied == ticks) break;
                }
                yield return null;
            }
            if (arrow != null) Destroy(arrow.gameObject);
            if (ember != null) Destroy(ember.gameObject);
        }

        private static Sprite CreatePassiveEmber()
        {
            string[] rows =
            {
                "....r...",
                "...rr...",
                "...ro.r.",
                ".r.rror.",
                ".rrooor.",
                "rroyyorr",
                "roywwyor",
                ".royyor.",
                "..rrrr.."
            };
            const int width = 8;
            var pixels = new Color32[width * rows.Length];
            for (int y = 0; y < rows.Length; y++)
            for (int x = 0; x < width; x++)
                pixels[(rows.Length - 1 - y) * width + x] = rows[y][x] switch
                {
                    'r' => new Color32(216, 64, 27, 255),
                    'o' => new Color32(255, 123, 33, 255),
                    'y' => new Color32(255, 198, 62, 255),
                    'w' => new Color32(255, 240, 165, 255),
                    _ => default
                };
            var texture = new Texture2D(width, rows.Length, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "Passive ember pixels"
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0f, 0f, width, rows.Length), Vector2.one * 0.5f, width);
        }

        private IEnumerator PassiveMarkVisual(Enemy enemy, Sprite heart)
        {
            if (!passiveMarks.TryGetValue(enemy, out var original)) yield break;
            int version = PassiveBattleVersion;
            var visual = CreatePassiveVisual("Petrification mark", heart);
            while (version == PassiveBattleVersion && IsPassiveTarget(enemy, original.Generation) &&
                   HasLivingCaptain(CommanderSkillType.PetrifyingCharm) &&
                   passiveMarks.TryGetValue(enemy, out var current) && current.MarkExpiry == original.MarkExpiry &&
                   Time.time < original.MarkExpiry)
            {
                SetPassiveSprite(visual, PassiveHitPoint(enemy) + Vector3.up * 0.52f, 0.35f + 0.045f * Mathf.Sin(Time.time * 11f), 0f);
                yield return null;
            }
            if (visual != null) Destroy(visual.gameObject);
        }

        private IEnumerator PassivePetrification(Enemy enemy, PetrifyingCharmSkillData data)
        {
            int generation = enemy.SpawnGeneration;
            int version = PassiveBattleVersion;
            SpriteRenderer body = enemy is SeaCreatureEnemy creature
                ? creature.BodyRenderer : enemy.GetCompo<EntityAnimator>()?.RuntimeAnimator?.GetComponent<SpriteRenderer>();
            enemy.ApplyPassivePetrification(body, data.PlainSpriteStoneMaterial, CaptainFruitPassive.FreezeDuration);

            while (version == PassiveBattleVersion && IsPassiveTarget(enemy, generation) &&
                   Time.time < enemy.PassiveFreezeUntil)
                yield return null;

            if (version == PassiveBattleVersion && IsPassiveTarget(enemy, generation))
                enemy.ClearPassivePetrification();
        }

        private static void SetPassiveSprite(SpriteRenderer visual, Vector3 point, float width, float angle)
        {
            visual.transform.SetPositionAndRotation(point, Quaternion.Euler(0f, 0f, angle));
            if (visual.sprite != null)
                visual.transform.localScale = Vector3.one * (width / Mathf.Max(0.01f, visual.sprite.bounds.size.x));
        }
    }
}
