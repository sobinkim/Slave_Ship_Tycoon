using System.Collections.Generic;
using SB.Scripts;
using SB.Scripts.Fleet;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SB.Editor
{
    public static class ContentProductionValidator
    {
        public readonly struct Issue
        {
            public readonly Object Context;
            public readonly string Message;
            public Issue(Object context, string message) { Context = context; Message = message; }
        }

        public static List<Issue> Validate(EscortShipCatalog catalog, EscortGachaTable gacha, ChapterDatabase database)
        {
            var issues = new List<Issue>();
            var checkedPrefabs = new HashSet<GameObject>();
            if (catalog == null) issues.Add(new Issue(null, "카탈로그를 지정하세요."));
            else
            {
                if (!catalog.TryValidate(out string error)) issues.Add(new Issue(catalog, error));
                for (int i = 0; i < catalog.Count; i++)
                {
                    EscortShipData ship = catalog.GetAt(i);
                    if (ship == null) continue;
                    if (ship.Icon == null) issues.Add(new Issue(ship, "카드 아이콘 누락"));
                    if (ship.ShipPrefab == null) continue;
                    ValidatePrefab(ship.ShipPrefab.gameObject, false, checkedPrefabs, issues);
                    if (ship.Grade != EscortShipGrade.Legendary && !catalog.TryGetMergeResult(ship, out _))
                        issues.Add(new Issue(ship, "합성 결과가 없습니다. 다음 등급 제작 전에는 합성할 수 없습니다."));
                }
            }
            if (gacha == null) issues.Add(new Issue(null, "모집 테이블을 지정하세요."));
            else
            {
                if (!gacha.TryValidate(out string error)) issues.Add(new Issue(gacha, error));
                for (int i = 0; i < gacha.EntryCount; i++)
                {
                    EscortShipData ship = gacha.GetEntryAt(i).ShipData;
                    if (ship != null && (catalog == null || !catalog.Contains(ship)))
                        issues.Add(new Issue(gacha, $"모집 항목 {i + 1}: {ship.name}이 카탈로그에 없습니다."));
                }
            }
            if (database == null) issues.Add(new Issue(null, "챕터 데이터베이스를 지정하세요."));
            else
            {
                var numbers = new HashSet<int>();
                foreach (ChapterContainer chapter in database.Chapters)
                {
                    if (chapter == null) { issues.Add(new Issue(database, "빈 챕터 항목")); continue; }
                    if (!numbers.Add(chapter.Chapter)) issues.Add(new Issue(chapter, "중복된 챕터 번호"));
                    if (chapter.MaxStage == 0) issues.Add(new Issue(chapter, "일반 웨이브가 없습니다."));
                    if (chapter.EnvironmentProfile != null && chapter.EnvironmentProfile.SeaMaterial != null &&
                        !chapter.EnvironmentProfile.SeaMaterial.HasProperty("_TravelOffset"))
                        issues.Add(new Issue(chapter.EnvironmentProfile, "바다 재질에 항해 거리 속성 _TravelOffset이 없습니다."));
                    for (int i = 0; i < chapter.MaxStage; i++)
                    {
                        StageEnemyLayout layout = chapter.Stages[i];
                        if (layout == null) { issues.Add(new Issue(chapter, $"Stages[{i}]가 비었습니다.")); continue; }
                        if (!layout.Matches(chapter.Chapter, i + 1))
                            issues.Add(new Issue(layout, $"배열 위치와 내부 번호 불일치: {chapter.Chapter}-{i + 1}이어야 합니다."));
                        if (layout == chapter.BossLayout) issues.Add(new Issue(layout, "보스가 일반 웨이브에도 등록되어 있습니다."));
                        ValidateLayout(layout, checkedPrefabs, issues);
                    }
                    if (chapter.RouteType == ChapterRouteType.Obtain && chapter.BossLayout == null)
                        issues.Add(new Issue(chapter, "Obtain 챕터의 Boss Layout 누락"));
                    if (chapter.BossLayout != null)
                    {
                        if (chapter.BossLayout.Chapter != chapter.Chapter)
                            issues.Add(new Issue(chapter.BossLayout, "보스 레이아웃의 챕터 번호 불일치"));
                        ValidateLayout(chapter.BossLayout, checkedPrefabs, issues);
                    }
                }
            }
            return issues;
        }

        private static void ValidateLayout(StageEnemyLayout layout, HashSet<GameObject> checkedPrefabs, List<Issue> issues)
        {
            if (layout.EnemyCount == 0) issues.Add(new Issue(layout, "빈 적 편성"));
            if (layout.EncounterFocusSlot >= 0 && layout.GetEnemyAt(layout.EncounterFocusSlot) == null)
                issues.Add(new Issue(layout, "보스 포커스 슬롯에 적이 없습니다."));
            for (int i = 0; i < StageEnemyLayout.SlotCount; i++)
            {
                Enemy enemy = layout.GetEnemyAt(i);
                if (enemy != null) ValidatePrefab(enemy.gameObject, true, checkedPrefabs, issues);
            }
        }

        private static void ValidatePrefab(GameObject prefab, bool enemy, HashSet<GameObject> checkedPrefabs, List<Issue> issues)
        {
            if (!checkedPrefabs.Add(prefab)) return;
            if (!PrefabUtility.IsPartOfPrefabAsset(prefab)) issues.Add(new Issue(prefab, "씬 오브젝트 대신 프리팹 에셋을 연결하세요."));
            var ship = new SerializedObject(prefab.GetComponent<Ship>());
            SerializedProperty type = ship.FindProperty("_myShipType");
            if (type == null || type.intValue != (int)(enemy ? ShipType.Enemy : ShipType.EscortShip))
                issues.Add(new Issue(prefab, "Ship Type이 등록 용도와 다릅니다."));
            foreach (Transform child in prefab.GetComponentsInChildren<Transform>(true))
            {
                if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject) > 0)
                    issues.Add(new Issue(prefab, $"{child.name}: Missing Script"));
                foreach (MonoBehaviour component in child.GetComponents<MonoBehaviour>())
                {
                    if (component == null) continue;
                    var serialized = new SerializedObject(component);
                    SerializedProperty property = serialized.GetIterator();
                    while (property.NextVisible(true))
                        if (property.propertyType == SerializedPropertyType.ObjectReference &&
                            property.objectReferenceValue == null && property.objectReferenceInstanceIDValue != 0)
                            issues.Add(new Issue(prefab, $"{component.GetType().Name}.{property.propertyPath}: 끊어진 에셋 참조"));
                }
            }
        }
    }
}
