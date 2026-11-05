using System;
using SB.Scripts.Bounty;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class ConfigurePursuitRushWind
{
    public static object TuneSpeedAndOpacity()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Edit mode required.");
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != "Assets/SB/Animations/Scenes/SampleScene.unity")
            throw new InvalidOperationException("Open SampleScene before tuning pursuit wind.");
        const string path = "Assets/SB/Content/Bounty/Prefabs/PursuitRushWind.prefab";
        var prefab = PrefabUtility.LoadPrefabContents(path);
        try
        {
            Tune(prefab.GetComponent<PursuitRushWindEffect>());
            PrefabUtility.SaveAsPrefabAsset(prefab, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(prefab); }
        var wind = GameObject.Find("BountyPursuit/RushWindEffect").GetComponent<PursuitRushWindEffect>();
        Undo.RecordObject(wind, "Tune pursuit wind speed and opacity");
        Tune(wind);
        PrefabUtility.RecordPrefabInstancePropertyModifications(wind);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        return new { startSpeedProgress = .2f, fullSpeedProgress = .65f, fadeInSeconds = .6f, alpha = .48f };
    }

    private static void Tune(PursuitRushWindEffect wind)
    {
        var serialized = new SerializedObject(wind);
        serialized.FindProperty("windStartSpeedProgress").floatValue = .2f;
        serialized.FindProperty("windFullSpeedProgress").floatValue = .65f;
        serialized.FindProperty("fadeInSeconds").floatValue = .6f;
        Color tint = serialized.FindProperty("windTint").colorValue;
        tint.a = .48f;
        serialized.FindProperty("windTint").colorValue = tint;
        serialized.ApplyModifiedProperties();
    }

    public static object Run()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Edit mode required.");
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != "Assets/SB/Animations/Scenes/SampleScene.unity")
            throw new InvalidOperationException("Open SampleScene before connecting the pursuit wind.");
        var root = GameObject.Find("BountyPursuit");
        if (root == null) throw new InvalidOperationException("BountyPursuit is missing.");
        var controller = root.GetComponent<BountyPursuitController>();
        var intro = root.transform.Find("PursuitIntroTimeline").GetComponent<BountyPursuitIntro>();
        var camera = new SerializedObject(intro).FindProperty("gameplayCamera").objectReferenceValue as Camera;
        if (controller == null || camera == null) throw new InvalidOperationException("Pursuit references are incomplete.");

        const string materialPath = "Assets/SB/Content/Bounty/Materials/PursuitRushWind.mat";
        const string prefabPath = "Assets/SB/Content/Bounty/Prefabs/PursuitRushWind.prefab";
        var shader = Shader.Find("Fleet/Pursuit Rush Wind");
        if (shader == null || ShaderUtil.ShaderHasError(shader))
            throw new InvalidOperationException("Pursuit wind shader must compile before setup.");
        var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (material == null)
        {
            material = new Material(shader) { name = "PursuitRushWind" };
            AssetDatabase.CreateAsset(material, materialPath);
        }

        var child = root.transform.Find("RushWindEffect");
        GameObject go;
        bool created = child == null;
        if (created)
        {
            go = new GameObject("RushWindEffect");
            Undo.RegisterCreatedObjectUndo(go, "Add pursuit rush wind");
            go.transform.SetParent(root.transform, false);
        }
        else go = child.gameObject;
        var filter = go.GetComponent<MeshFilter>();
        if (filter == null) filter = Undo.AddComponent<MeshFilter>(go);
        var renderer = go.GetComponent<MeshRenderer>();
        if (renderer == null) renderer = Undo.AddComponent<MeshRenderer>(go);
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        renderer.sortingLayerName = "Projectile";
        renderer.sortingOrder = 1000;
        renderer.enabled = false;
        var wind = go.GetComponent<PursuitRushWindEffect>();
        if (wind == null) wind = Undo.AddComponent<PursuitRushWindEffect>(go);
        var serialized = new SerializedObject(wind);
        serialized.FindProperty("pursuit").objectReferenceValue = controller;
        serialized.FindProperty("gameplayCamera").objectReferenceValue = camera;
        serialized.FindProperty("windMeshFilter").objectReferenceValue = filter;
        serialized.FindProperty("windRenderer").objectReferenceValue = renderer;
        serialized.ApplyModifiedProperties();
        if (created) PrefabUtility.SaveAsPrefabAssetAndConnect(go, prefabPath, InteractionMode.AutomatedAction);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        return new { scene = scene.path, effect = go.name, material = materialPath, prefab = prefabPath,
            maximumStreaks = serialized.FindProperty("maximumStreaks").intValue,
            viewport = serialized.FindProperty("viewportArea").rectValue.ToString(), shaderErrors = false };
    }
}
