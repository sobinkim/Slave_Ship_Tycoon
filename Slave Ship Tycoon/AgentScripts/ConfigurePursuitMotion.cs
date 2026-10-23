using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using SB.Scripts;
using SB.Scripts.Bounty;

public static class ConfigurePursuitMotion
{
    public static object Run()
    {
        if(EditorApplication.isPlaying) throw new InvalidOperationException("Edit mode required.");
        var scene = EditorSceneManager.GetActiveScene();
        if(scene.path != "Assets/SB/Animations/Scenes/SampleScene.unity") throw new InvalidOperationException("Unexpected scene.");
        var paths = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/SB/Prefabs/PlayerShips", "Assets/SB/Content/Bounty/Prefabs" })
            .Select(AssetDatabase.GUIDToAssetPath).ToArray();
        var changed = new List<string>();
        foreach(string path in paths)
        {
            if(AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<ShipBuoyancy>() == null) continue;
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var component = root.GetComponent<ShipBuoyancy>();
                var presentation = root.transform.Find("Presentation");
                var worldUi = root.transform.Find("WorldUI");
                if(presentation == null || worldUi == null) throw new InvalidOperationException("Missing explicit visual roots: " + path);
                var data = new SerializedObject(component);
                if(path.EndsWith("/MainPirate.prefab", StringComparison.Ordinal))
                {
                    var label = root.transform.Find("MainPirateLabel");
                    if(label == null) label = worldUi.Find("MainPirateLabel");
                    if(label == null) throw new InvalidOperationException("Main pirate label missing.");
                    label.SetParent(worldUi, false);
                    label.localPosition = new Vector3(0f, -.84f, 0f);
                }
                var refs = data.FindProperty("sailingTranslationRoots");
                refs.arraySize = 2;
                refs.GetArrayElementAtIndex(0).objectReferenceValue = presentation;
                refs.GetArrayElementAtIndex(1).objectReferenceValue = worldUi;
                data.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, path);
                changed.Add(path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        var environment = UnityEngine.Object.FindFirstObjectByType<BountyNightEnvironment>(FindObjectsInactive.Include);
        var settings = new SerializedObject(environment);
        settings.FindProperty("wakeTint").colorValue = new Color(.72f, .84f, .9f, .9f);
        settings.FindProperty("wakeMotionMultiplier").floatValue = 1.7f;
        settings.FindProperty("enemyPresentationInset").floatValue = .35f;
        settings.FindProperty("catchupCycleSeconds").floatValue = 8f;
        settings.FindProperty("playerSurgeDistance").floatValue = .08f;
        settings.FindProperty("enemySurgeDistance").floatValue = .32f;
        settings.FindProperty("trailingFoamDistanceMultiplier").floatValue = 1.65f;
        settings.ApplyModifiedProperties();
        var wake = AssetDatabase.LoadAssetAtPath<Material>("Assets/SB/Content/Bounty/Materials/NightWake.mat");
        wake.SetFloat("_BowFoamStrength", .65f);
        EditorUtility.SetDirty(wake);
        AssetDatabase.SaveAssetIfDirty(wake);
        var seaArray = settings.FindProperty("seaRenderers");
        var sea = ((SpriteRenderer)seaArray.GetArrayElementAtIndex(0).objectReferenceValue).sharedMaterial;
        sea.SetFloat("_BandStrength", .014f);
        EditorUtility.SetDirty(sea);
        AssetDatabase.SaveAssetIfDirty(sea);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return new { prefabs = changed, seaSpeed = settings.FindProperty("seaFlowSpeed").floatValue,
            shaderErrors = ShaderUtil.GetShaderMessages(wake.shader).Select(x => x.message).ToArray() };
    }
}
