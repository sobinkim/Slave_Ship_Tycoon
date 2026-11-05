using System;
using System.Collections.Generic;
using System.Linq;
using SB.Scripts.Currency;
using SB.Scripts.Upgrade;
using SB.UI.InGame;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ConfigurePursuitUpgrades
{
    private const string ScenePath = "Assets/SB/Animations/Scenes/SampleScene.unity";
    private const float InitialMaxSpeed = 4.8f;
    private const float InitialAcceleration = 1.8f;
    private const long MaxSpeedCost = 300;
    private const long AccelerationCost = 200;
    private const float MaxSpeedIncrease = 0.25f;
    private const float AccelerationIncrease = 0.3f;
    private const float CostGrowthRate = 1.18f;
    private const float IncreaseGrowthRate = 1f;

    public static object Run()
    {
        if (EditorApplication.isPlaying)
            throw new InvalidOperationException("Stop Play Mode before configuring pursuit upgrades.");

        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != ScenePath)
            throw new InvalidOperationException("Open SampleScene before configuring pursuit upgrades.");

        GameObject uiRoot = scene.GetRootGameObjects().Single(x => x.name == "InGameToolkitUI");
        Transform screen = uiRoot.transform.Find("InGameScreen");
        if (screen == null)
            throw new InvalidOperationException("InGameToolkitUI/InGameScreen is missing.");

        UpgradeToolkitPanel panel = screen.GetComponent<UpgradeToolkitPanel>();
        if (panel == null)
            throw new InvalidOperationException("UpgradeToolkitPanel is missing from InGameScreen.");

        var panelData = new SerializedObject(panel);
        ShipUpgradeManager manager = panelData.FindProperty("upgradeManager").objectReferenceValue as ShipUpgradeManager;
        if (manager == null)
            throw new InvalidOperationException("Assign UpgradeToolkitPanel.upgradeManager before configuring upgrades.");
        if (manager.gameObject.scene != scene)
            throw new InvalidOperationException("UpgradeToolkitPanel.upgradeManager must belong to SampleScene.");
        if (manager.MainShipUpgradeData == null)
            throw new InvalidOperationException("ShipUpgradeManager needs its existing main-ship upgrade data.");

        Undo.RecordObjects(new UnityEngine.Object[] { manager, panel }, "Configure pursuit upgrades");
        var managerData = new SerializedObject(manager);
        SerializedProperty growths = managerData.FindProperty("upgradeGrowthDatas");
        SerializedProperty stats = managerData.FindProperty("_mainShipUpgradeData");
        SerializedProperty definitions = panelData.FindProperty("upgradeRows");
        var addedGrowths = new List<string>();
        var addedRows = new List<string>();

        if (AppendGrowth(growths, MainShipUpgradeType.PursuitMaxSpeed, MaxSpeedCost, MaxSpeedIncrease))
        {
            stats.FindPropertyRelative("pursuitMaxSpeed").floatValue = InitialMaxSpeed;
            addedGrowths.Add(nameof(MainShipUpgradeType.PursuitMaxSpeed));
        }

        if (AppendGrowth(growths, MainShipUpgradeType.PursuitAcceleration, AccelerationCost, AccelerationIncrease))
        {
            stats.FindPropertyRelative("pursuitAcceleration").floatValue = InitialAcceleration;
            addedGrowths.Add(nameof(MainShipUpgradeType.PursuitAcceleration));
        }

        if (AppendRow(definitions, MainShipUpgradeType.PursuitMaxSpeed, "최대 추격 속도"))
            addedRows.Add(nameof(MainShipUpgradeType.PursuitMaxSpeed));
        if (AppendRow(definitions, MainShipUpgradeType.PursuitAcceleration, "가속력"))
            addedRows.Add(nameof(MainShipUpgradeType.PursuitAcceleration));

        bool managerChanged = managerData.ApplyModifiedProperties();
        bool panelChanged = panelData.ApplyModifiedProperties();
        if (managerChanged || panelChanged)
            EditorSceneManager.MarkSceneDirty(scene);

        return new
        {
            manager = manager.name,
            addedGrowths,
            addedRows,
            growthCount = growths.arraySize,
            rowCount = definitions.arraySize,
            maxSpeed = stats.FindPropertyRelative("pursuitMaxSpeed").floatValue,
            acceleration = stats.FindPropertyRelative("pursuitAcceleration").floatValue,
            sceneSaved = false
        };
    }

    private static bool AppendGrowth(SerializedProperty growths, MainShipUpgradeType type, long cost, float increase)
    {
        if (FindType(growths, type))
            return false;

        int index = growths.arraySize;
        growths.arraySize++;
        SerializedProperty growth = growths.GetArrayElementAtIndex(index);
        growth.FindPropertyRelative("upgradeType").intValue = (int)type;
        growth.FindPropertyRelative("currencyType").intValue = (int)CurrencyType.Gold;
        growth.FindPropertyRelative("level").intValue = 0;
        growth.FindPropertyRelative("_currentCost").longValue = cost;
        growth.FindPropertyRelative("costGrowthRate").floatValue = CostGrowthRate;
        growth.FindPropertyRelative("IncreaseValue").floatValue = increase;
        growth.FindPropertyRelative("increaseGrowthRate").floatValue = IncreaseGrowthRate;
        return true;
    }

    private static bool AppendRow(SerializedProperty definitions, MainShipUpgradeType type, string displayName)
    {
        if (FindType(definitions, type))
            return false;

        int index = definitions.arraySize;
        definitions.arraySize++;
        SerializedProperty definition = definitions.GetArrayElementAtIndex(index);
        definition.FindPropertyRelative("upgradeType").intValue = (int)type;
        definition.FindPropertyRelative("displayName").stringValue = displayName;
        return true;
    }

    private static bool FindType(SerializedProperty array, MainShipUpgradeType type)
    {
        for (int i = 0; i < array.arraySize; i++)
        {
            if (array.GetArrayElementAtIndex(i).FindPropertyRelative("upgradeType").intValue == (int)type)
                return true;
        }

        return false;
    }
}
