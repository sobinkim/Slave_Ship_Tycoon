using System;
using SB.Scripts.Bounty;
using SB.Scripts.Visual;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ConfigurePursuitCameraMotion
{
    public static object Run()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Edit Mode required.");
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != "Assets/SB/Animations/Scenes/SampleScene.unity")
            throw new InvalidOperationException("Expected SampleScene.");
        var root = GameObject.Find("BountyPursuit");
        var pursuit = root.GetComponent<BountyPursuitController>();
        var intro = root.transform.Find("PursuitIntroTimeline").GetComponent<BountyPursuitIntro>();
        var camera = new SerializedObject(intro).FindProperty("gameplayCamera").objectReferenceValue as Camera;
        var cameraEffects = camera.GetComponent<CameraImpactShake>();
        if (pursuit == null || cameraEffects == null) throw new InvalidOperationException("Missing pursuit camera references.");
        var child = root.transform.Find("CameraMotion");
        if (child == null)
        {
            var created = new GameObject("CameraMotion");
            Undo.RegisterCreatedObjectUndo(created, "Add pursuit camera motion");
            created.transform.SetParent(root.transform, false);
            child = created.transform;
        }
        var motion = child.GetComponent<PursuitCameraMotion>();
        if (motion == null) motion = Undo.AddComponent<PursuitCameraMotion>(child.gameObject);
        var fields = new SerializedObject(motion);
        fields.FindProperty("pursuit").objectReferenceValue = pursuit;
        fields.FindProperty("cameraEffects").objectReferenceValue = cameraEffects;
        fields.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return new { component = child.name, lagDistance = fields.FindProperty("highSpeedLagDistance").floatValue,
            maximumLag = fields.FindProperty("maximumLagDistance").floatValue,
            pulseDistance = fields.FindProperty("pulseDistance").floatValue, cameraSize = camera.orthographicSize };
    }
}
