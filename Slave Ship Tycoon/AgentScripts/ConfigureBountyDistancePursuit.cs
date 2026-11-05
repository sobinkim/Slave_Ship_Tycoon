using System;
using System.IO;
using SB.Scripts;
using SB.Scripts.Bounty;
using SB.Scripts.Upgrade;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ConfigureBountyDistancePursuit
{
    public static object Run()
    {
        if(EditorApplication.isPlaying) throw new InvalidOperationException("Edit mode required.");
        var scene = EditorSceneManager.GetActiveScene();
        if(scene.path != "Assets/SB/Animations/Scenes/SampleScene.unity") throw new InvalidOperationException("Unexpected scene.");
        var controller = UnityEngine.Object.FindFirstObjectByType<BountyPursuitController>();
        var environment = controller.GetComponent<BountyNightEnvironment>();
        var encounter = UnityEngine.Object.FindFirstObjectByType<StageEncounterDirector>();
        var voyage = UnityEngine.Object.FindFirstObjectByType<SeaVoyageMotor>();
        var upgrades = UnityEngine.Object.FindFirstObjectByType<ShipUpgradeManager>();
        var introRoot = controller.transform.Find("PursuitIntroTimeline");
        if(introRoot == null) throw new InvalidOperationException("Run CreatePursuitIntroTimeline first.");
        var intro = introRoot.GetComponent<BountyPursuitIntro>();
        var motor = controller.GetComponent<BountyPursuitMotor>();
        if(motor == null) motor = Undo.AddComponent<BountyPursuitMotor>(controller.gameObject);
        var encounterData = new SerializedObject(encounter);
        var voyageData = new SerializedObject(voyage);
        var data = new SerializedObject(motor);
        data.FindProperty("upgradeManager").objectReferenceValue = upgrades;
        data.FindProperty("environment").objectReferenceValue = environment;
        data.FindProperty("playerFleetRoot").objectReferenceValue = voyageData.FindProperty("fleetSpawnRoot").objectReferenceValue;
        data.FindProperty("enemyFleetRoot").objectReferenceValue = encounterData.FindProperty("enemyFleetRoot").objectReferenceValue;
        data.FindProperty("enemyFleetDestination").objectReferenceValue = encounterData.FindProperty("enemyFleetRootDestination").objectReferenceValue;
        data.ApplyModifiedProperties();
        data = new SerializedObject(controller);
        data.FindProperty("pursuitMotor").objectReferenceValue = motor;
        data.FindProperty("introduction").objectReferenceValue = intro;
        data.ApplyModifiedProperties();
        bool basic = ConfigureDefinition("Assets/SB/Content/Bounty/Data/BasicPursuit.asset", 3.9f, 6.2f);
        bool smoke = ConfigureDefinition("Assets/SB/Content/Bounty/Data/SmokePursuit.asset", 4.1f, 6.7f);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return new { motor = motor.name, introduction = intro.name, basicAuthored = basic, smokeAuthored = smoke, saved = scene.path };
    }

    private static bool ConfigureDefinition(string path, float cruise, float burst)
    {
        // New movement fields are authored once; reruns preserve subsequent designer edits.
        if(File.ReadAllText(path).Contains("cruiseSpeed:")) return false;
        var definition = AssetDatabase.LoadAssetAtPath<BountyPursuitDefinition>(path);
        var data = new SerializedObject(definition);
        data.FindProperty("cruiseSpeed").floatValue = cruise;
        data.FindProperty("burstSpeed").floatValue = burst;
        data.FindProperty("burstDuration").floatValue = 2.2f;
        data.FindProperty("burstIntervalSeconds").vector2Value = new Vector2(9f, 13f);
        data.FindProperty("firstBurstDelay").floatValue = 6f;
        data.FindProperty("enemyAcceleration").floatValue = 8f;
        data.FindProperty("followDistance").floatValue = 3.6f;
        data.FindProperty("attackDistance").floatValue = 4.25f;
        data.FindProperty("initialGap").floatValue = 3.6f;
        data.ApplyModifiedProperties();
        EditorUtility.SetDirty(definition);
        AssetDatabase.SaveAssetIfDirty(definition);
        return true;
    }
}
