using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using SB.Scripts;
using SB.Scripts.Fleet;
using SB.Scripts.Visual;
using UnityEngine;

namespace SB.Editor.Tests
{
    public sealed class ContentProductionTests
    {
        private readonly List<Object> objects = new();

        private static void Set(object target, string field, object value) => target.GetType()
            .GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

        private T Track<T>(T value) where T : Object { objects.Add(value); return value; }

        private EscortShipData Ship(string id, EscortShipGrade grade, Ship prefab)
        {
            var data = Track(ScriptableObject.CreateInstance<EscortShipData>());
            Set(data, "_stableId", id);
            Set(data, "_displayName", id);
            Set(data, "_grade", grade);
            Set(data, "_shipPrefab", prefab);
            return data;
        }

        private EscortShipCatalog Catalog(params EscortShipData[] ships)
        {
            var catalog = Track(ScriptableObject.CreateInstance<EscortShipCatalog>());
            Set(catalog, "_ships", ships);
            return catalog;
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = objects.Count - 1; i >= 0; i--) Object.DestroyImmediate(objects[i]);
            objects.Clear();
        }

        [Test]
        public void ExplicitResultOverridesCatalogOrderAndSelectedMixedMaterialsUseFirstSource()
        {
            var root = Track(new GameObject("Merge test"));
            root.SetActive(false);
            var prefab = root.AddComponent<Ship>();
            var gun = Ship("gun", EscortShipGrade.Common, prefab);
            var defender = Ship("defender", EscortShipGrade.Common, prefab);
            var upgradedGun = Ship("gun_2", EscortShipGrade.Uncommon, prefab);
            var upgradedDefender = Ship("defender_2", EscortShipGrade.Uncommon, prefab);
            Set(defender, "mergeResult", upgradedDefender);
            var catalog = Catalog(gun, defender, upgradedGun, upgradedDefender);
            Assert.That(catalog.TryValidate(out _), Is.True);
            Assert.That(catalog.TryGetMergeResult(gun, out var legacy), Is.True);
            Assert.That(legacy, Is.SameAs(upgradedGun));
            Assert.That(catalog.TryGetMergeResult(defender, out var explicitResult), Is.True);
            Assert.That(explicitResult, Is.SameAs(upgradedDefender));

            var manager = root.AddComponent<PlayerFleetManager>();
            Set(manager, "_catalog", catalog);
            manager.TryGrantEscort(gun, 2);
            manager.TryGrantEscort(defender, 1);
            Assert.That(manager.TryMergeSelected(new[] { defender, gun, gun }, out var reward), Is.True);
            Assert.That(reward, Is.SameAs(upgradedDefender));
            Assert.That(manager.GetOwnedCount(upgradedGun), Is.Zero);
            Assert.That(manager.GetOwnedCount(upgradedDefender), Is.EqualTo(1));
        }

        [Test]
        public void InvalidExplicitResultFailsWithoutFallingBack()
        {
            var root = Track(new GameObject("Invalid merge test"));
            root.SetActive(false);
            var prefab = root.AddComponent<Ship>();
            var source = Ship("source", EscortShipGrade.Common, prefab);
            var next = Ship("next", EscortShipGrade.Uncommon, prefab);
            var skipped = Ship("skipped", EscortShipGrade.Rare, prefab);
            var catalog = Catalog(source, next, skipped);
            Set(source, "mergeResult", skipped);
            Assert.That(catalog.TryValidate(out _), Is.False);
            Assert.That(catalog.TryGetMergeResult(source, out _), Is.False);
            Set(source, "mergeResult", Ship("unregistered", EscortShipGrade.Uncommon, prefab));
            Assert.That(catalog.TryValidate(out _), Is.False);
            Assert.That(catalog.TryGetMergeResult(source, out _), Is.False);
        }

        [Test]
        public void BackgroundSwitchRestoresDefaultRgbAndPreservesFadeAndTravelProperties()
        {
            var root = Track(new GameObject("Background test"));
            root.SetActive(false);
            var renderer = root.AddComponent<SpriteRenderer>();
            renderer.color = new Color(.4f, .6f, .8f, .7f);
            var controller = root.AddComponent<ChapterEnvironmentController>();
            Set(controller, "skyRenderers", new[] { renderer });
            var profile = Track(ScriptableObject.CreateInstance<ChapterEnvironmentProfile>());
            Set(profile, "skyTint", new Color(.5f, .5f, .5f, .1f));
            root.SetActive(true);
            var block = new MaterialPropertyBlock();
            block.SetFloat("_TravelOffset", 17f);
            renderer.SetPropertyBlock(block);
            controller.Apply(profile);
            Assert.That(renderer.color.r, Is.EqualTo(.2f).Within(.0001f));
            Assert.That(renderer.color.a, Is.EqualTo(.7f).Within(.0001f));
            renderer.color = new Color(renderer.color.r, renderer.color.g, renderer.color.b, .25f);
            controller.Apply(null);
            Assert.That(renderer.color.r, Is.EqualTo(.4f).Within(.0001f));
            Assert.That(renderer.color.a, Is.EqualTo(.25f).Within(.0001f));
            renderer.GetPropertyBlock(block);
            Assert.That(block.GetFloat("_TravelOffset"), Is.EqualTo(17f));
        }
    }
}
