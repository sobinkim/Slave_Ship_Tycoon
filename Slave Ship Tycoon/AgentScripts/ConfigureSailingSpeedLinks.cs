using System;
using System.Linq;
using SB.Scripts;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class ConfigureSailingSpeedLinks
{
    public static object Run()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Edit mode required.");
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != "Assets/SB/Animations/Scenes/SampleScene.unity") throw new InvalidOperationException("Unexpected scene.");
        var root = scene.GetRootGameObjects().Single(item => item.name == "BackgroundRoot");
        var manager = root.GetComponent<ParallaxLayerManager>();
        var seaTransform = root.transform.Find("SeaLayerRoot");
        if (manager == null || seaTransform == null) throw new InvalidOperationException("Expected authored daytime background references.");
        var sea = seaTransform.GetComponent<ParallaxLayer>();
        if (sea == null) throw new InvalidOperationException("The sea layer is missing.");
        var data = new SerializedObject(manager);
        var reference = data.FindProperty("seaTravelLayer");
        if (reference.objectReferenceValue != null && reference.objectReferenceValue != sea)
            throw new InvalidOperationException("Keep the designer's different sea reference; inspect before changing.");
        reference.objectReferenceValue = sea;
        data.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return new { manager = manager.name, sea = sea.name, sea.CruiseScrollSpeed, scene = scene.path };
    }
}
