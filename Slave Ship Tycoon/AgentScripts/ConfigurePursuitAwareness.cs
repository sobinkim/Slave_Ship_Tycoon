using System;
using System.Collections.Generic;
using SB.Scripts;
using SB.Scripts.Bounty;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ConfigurePursuitAwareness
{
    private const string Folder = "Assets/SB/Content/Bounty/";
    private const string EffectPath = Folder + "Prefabs/PursuitAwareness.prefab";
    public static object Run()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Edit mode required.");
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != "Assets/SB/Animations/Scenes/SampleScene.unity") throw new InvalidOperationException("Unexpected scene.");
        if (!AssetDatabase.IsValidFolder(Folder + "Effects")) AssetDatabase.CreateFolder(Folder.TrimEnd('/'), "Effects");
        var damage = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/SB/Prefabs/UI/FloatingText_Damage.prefab").GetComponentInChildren<TMP_Text>(true);
        if (!damage.font.HasCharacter('!')) throw new InvalidOperationException("Combat font must contain the exclamation glyph.");
        string materialPath = Folder + "Effects/PursuitAwarenessText.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (material == null) {
            material = new Material(damage.font.material) { name = "PursuitAwarenessText" };
            material.SetFloat(ShaderUtilities.ID_OutlineWidth, .13f);
            material.SetColor(ShaderUtilities.ID_OutlineColor, new Color(23f / 255f, 9f / 255f, 6f / 255f, 1f));
            material.SetColor(ShaderUtilities.ID_FaceColor, Color.white);
            material.EnableKeyword("OUTLINE_ON");
            AssetDatabase.CreateAsset(material, materialPath);
        }
        GameObject template = AssetDatabase.LoadAssetAtPath<GameObject>(EffectPath);
        if (template == null)
        {
            var root = new GameObject("PursuitAwareness");
            try {
                var effect = root.AddComponent<PursuitAwarenessEffect>();
                var textObject = new GameObject("Exclamation", typeof(RectTransform));
                textObject.transform.SetParent(root.transform, false);
                var label = textObject.AddComponent<TextMeshPro>();
                label.font = damage.font;
                label.fontSharedMaterial = material;
                label.text = "!";
                label.fontSize = 5.2f;
                label.enableAutoSizing = false;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.alignment = TextAlignmentOptions.Center;
                label.overflowMode = TextOverflowModes.Overflow;
                label.raycastTarget = false;
                label.margin = Vector4.zero;
                label.rectTransform.sizeDelta = new Vector2(.8f, .8f);
                label.color = new Color(1f, .78f, .25f, 1f);
                var renderer = label.GetComponent<MeshRenderer>();
                renderer.sortingLayerName = "Ship";
                renderer.sortingOrder = 5002;
                var effectData = new SerializedObject(effect);
                effectData.FindProperty("label").objectReferenceValue = label;
                effectData.ApplyModifiedPropertiesWithoutUndo();
                label.ForceMeshUpdate();
                label.enabled = false;
                effect.enabled = false;
                template = PrefabUtility.SaveAsPrefabAsset(root, EffectPath);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
        var anchors = new Dictionary<string, float> {
            { "MainPirate", 1f }, { "PursuitDefender", .92f }, { "PursuitInterceptor", .89f },
            { "PursuitRaider", .91f }, { "PursuitSmoke", .91f }
        };
        foreach (var pair in anchors)
        {
            string path = Folder + "Prefabs/" + pair.Key + ".prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try {
                var ui = root.transform.Find("WorldUI");
                if (ui == null) throw new InvalidOperationException(pair.Key + " needs its authored WorldUI.");
                var existing = ui.Find("PursuitAwareness");
                var child = existing != null ? existing.gameObject : (GameObject)PrefabUtility.InstantiatePrefab(template, ui);
                child.name = "PursuitAwareness";
                if (existing == null) child.transform.localPosition = new Vector3(0f, pair.Value, 0f);
                var effect = child.GetComponent<PursuitAwarenessEffect>();
                var data = new SerializedObject(effect);
                data.FindProperty("owner").objectReferenceValue = root.GetComponent<Enemy>();
                data.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.RecordPrefabInstancePropertyModifications(effect);
                PrefabUtility.RecordPrefabInstancePropertyModifications(child.transform);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return new { effect = EffectPath, combatFont = damage.font.name, ships = anchors.Count, scene = scene.path };
    }
}
