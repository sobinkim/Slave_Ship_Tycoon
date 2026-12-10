using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using SB.Core.EventBus;
using SB.Scripts;
using UnityEngine;

namespace SB.Editor.Tests
{
    public sealed class BossRouteProgressionTests
    {
        private readonly List<Object> objects = new List<Object>();
        private GameFlowManager flow;
        private ChapterDatabase database;
        private StageStartedEvent startedStage;

        [SetUp]
        public void SetUp()
        {
            database = CreateAsset<ChapterDatabase>();
            var root = new GameObject("Boss route progression test");
            root.SetActive(false);
            objects.Add(root);
            flow = root.AddComponent<GameFlowManager>();
            SetField(flow, "chapterDatabase", database);
            Bus<StageStartedEvent>.OnEvent += OnStageStarted;
        }

        [TearDown]
        public void TearDown()
        {
            Bus<StageStartedEvent>.OnEvent -= OnStageStarted;
            for (int i = objects.Count - 1; i >= 0; i--)
                Object.DestroyImmediate(objects[i]);
            objects.Clear();
        }

        [Test]
        public void BossChallengeStartsWithoutCargo()
        {
            SetField(database, "chapters", new[] { CreateChapter(1, ChapterRouteType.Obtain) });

            flow.StartBossBattle();

            Assert.That(startedStage.Chapter, Is.EqualTo(1));
            Assert.That(startedStage.IsBossBattle, Is.True);
            Assert.That(flow.CanStartBossBattle, Is.False);
        }

        [TestCase(true, 3)]
        [TestCase(false, 1)]
        public void BossVictorySkipsTransportAndKeepsFarmingAvailable(bool hasNextCombatChapter, int expectedChapter)
        {
            var chapters = new List<ChapterContainer>
            {
                CreateChapter(2, ChapterRouteType.Sell),
                CreateChapter(1, ChapterRouteType.Obtain)
            };

            if (hasNextCombatChapter)
                chapters.Add(CreateChapter(3, ChapterRouteType.Obtain));

            SetField(database, "chapters", chapters.ToArray());
            flow.StartBossBattle();
            typeof(GameFlowManager).GetMethod("HandleAfterStageClear", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(flow, new object[] { new AffterStageClearEvent(1, 0, ChapterRouteType.Obtain) });
            flow.StartStage();

            Assert.That(startedStage.Chapter, Is.EqualTo(expectedChapter));
            Assert.That(startedStage.RouteType, Is.EqualTo(ChapterRouteType.Obtain));
            Assert.That(startedStage.IsBossBattle, Is.False);
        }

        private ChapterContainer CreateChapter(int number, ChapterRouteType route)
        {
            var chapter = CreateAsset<ChapterContainer>();
            var stage = CreateAsset<StageEnemyLayout>();
            SetField(stage, "chapter", number);
            SetField(stage, "stage", 1);
            SetField(chapter, "chapter", number);
            SetField(chapter, "routeType", route);
            SetField(chapter, "stages", new[] { stage });
            if (route == ChapterRouteType.Obtain)
                SetField(chapter, "bossLayout", stage);
            return chapter;
        }

        private T CreateAsset<T>() where T : ScriptableObject
        {
            T asset = ScriptableObject.CreateInstance<T>();
            objects.Add(asset);
            return asset;
        }

        private static void SetField(object target, string name, object value) =>
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

        private void OnStageStarted(StageStartedEvent evt) => startedStage = evt;
    }
}
