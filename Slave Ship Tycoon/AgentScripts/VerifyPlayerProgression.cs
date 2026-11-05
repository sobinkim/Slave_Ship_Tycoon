if (UnityEditor.EditorApplication.isPlaying) throw new System.Exception("Run progression checks in Edit Mode.");
var checks = new System.Collections.Generic.List<string>();
var objects = new System.Collections.Generic.List<UnityEngine.GameObject>();
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
string key = "SB.PlayerProgression.QA";
void Check(bool condition, string message)
{
    if (!condition) throw new System.Exception("FAILED: " + message);
    checks.Add("PASS " + message);
}
void Set(object target, string name, object value) => target.GetType().GetField(name, flags).SetValue(target, value);
void Call(object target, string name, params object[] args) => target.GetType().GetMethod(name, flags).Invoke(target, args);
UnityEngine.GameObject Create(string name)
{
    var go = new UnityEngine.GameObject(name);
    objects.Add(go);
    return go;
}
SB.Scripts.Reward.RewardManager reward = null;
try
{
    UnityEngine.PlayerPrefs.DeleteKey(key);
    var progression = Create("Progression QA").AddComponent<SB.Scripts.Progression.PlayerProgressionManager>();
    Set(progression, "saveKey", key);
    Call(progression, "Awake");
    Check(progression.GetRequiredExperience(1) == 100 && progression.GetRequiredExperience(2) == 120, "100 / 120 experience thresholds");
    progression.AddExperience(-1);
    progression.AddExperience(0);
    progression.AddExperience(99);
    Check(progression.Level == 1 && progression.Experience == 99 && progression.AvailablePoints == 0, "No level or point before threshold");
    progression.AddExperience(1);
    Check(progression.Level == 2 && progression.Experience == 0 && progression.AvailablePoints == 1, "Exact threshold grants one point");

    var currency = Create("Currency QA").AddComponent<SB.Scripts.Currency.CurrencyManager>();
    currency.AddCurrency(SB.Scripts.Currency.CurrencyType.Gold, 500);
    var sourceUpgrade = UnityEngine.Object.FindFirstObjectByType<SB.Scripts.Upgrade.ShipUpgradeManager>();
    string baseline = UnityEngine.JsonUtility.ToJson(sourceUpgrade);
    var upgrade = Create("Upgrade QA").AddComponent<SB.Scripts.Upgrade.ShipUpgradeManager>();
    UnityEngine.JsonUtility.FromJsonOverwrite(baseline, upgrade);
    Set(upgrade, "currencyManager", currency);
    Set(upgrade, "playerProgression", progression);
    Call(upgrade, "Start");
    float speed = upgrade.MainShipUpgradeData.pursuitMaxSpeed;
    float acceleration = upgrade.MainShipUpgradeData.pursuitAcceleration;
    float speedStep = upgrade.GetTargetUpdateData(SB.Scripts.Upgrade.MainShipUpgradeType.PursuitMaxSpeed).IncreaseValue;
    float accelerationStep = upgrade.GetTargetUpdateData(SB.Scripts.Upgrade.MainShipUpgradeType.PursuitAcceleration).IncreaseValue;
    Check(upgrade.TryUpgrade(SB.Scripts.Upgrade.MainShipUpgradeType.PursuitMaxSpeed), "Content upgrade succeeds with one point");
    Check(progression.AvailablePoints == 0 && UnityEngine.Mathf.Approximately(upgrade.MainShipUpgradeData.pursuitMaxSpeed, speed + speedStep) && currency.GetCurrency(SB.Scripts.Currency.CurrencyType.Gold) == 500, "Point consumed, speed increased, gold untouched");
    Check(!upgrade.TryUpgrade(SB.Scripts.Upgrade.MainShipUpgradeType.PursuitAcceleration) && UnityEngine.Mathf.Approximately(upgrade.MainShipUpgradeData.pursuitAcceleration, acceleration), "No-point purchase cannot alter stats");
    Check(upgrade.TryUpgrade(SB.Scripts.Upgrade.MainShipUpgradeType.AttackPowerPercent) && currency.GetCurrency(SB.Scripts.Currency.CurrencyType.Gold) == 380, "Common upgrade still spends its gold cost");
    progression.AddExperience(120 + 144 + 7);
    Check(progression.Level == 4 && progression.Experience == 7 && progression.AvailablePoints == 2, "One reward supports multiple levels and carries remaining experience");
    Check(!progression.TryAllocatePoint(SB.Scripts.Upgrade.MainShipUpgradeType.Health) && progression.AvailablePoints == 2, "Points cannot purchase common stats");
    Check(upgrade.TryUpgrade(SB.Scripts.Upgrade.MainShipUpgradeType.PursuitAcceleration) && progression.AvailablePoints == 1, "Second content stat consumes one point");

    var restored = Create("Restored progression QA").AddComponent<SB.Scripts.Progression.PlayerProgressionManager>();
    Set(restored, "saveKey", key);
    Call(restored, "Awake");
    Check(restored.Level == 4 && restored.Experience == 7 && restored.AvailablePoints == 1 && restored.GetAllocatedPoints(SB.Scripts.Upgrade.MainShipUpgradeType.PursuitMaxSpeed) == 1 && restored.GetAllocatedPoints(SB.Scripts.Upgrade.MainShipUpgradeType.PursuitAcceleration) == 1, "Level, experience, unspent and allocated points reload together");
    var restoredUpgrade = Create("Restored upgrade QA").AddComponent<SB.Scripts.Upgrade.ShipUpgradeManager>();
    UnityEngine.JsonUtility.FromJsonOverwrite(baseline, restoredUpgrade);
    Set(restoredUpgrade, "currencyManager", currency);
    Set(restoredUpgrade, "playerProgression", restored);
    Call(restoredUpgrade, "Start");
    Call(restoredUpgrade, "Start");
    Check(UnityEngine.Mathf.Approximately(restoredUpgrade.MainShipUpgradeData.pursuitMaxSpeed, speed + speedStep) && UnityEngine.Mathf.Approximately(restoredUpgrade.MainShipUpgradeData.pursuitAcceleration, acceleration + accelerationStep), "Allocated stats restore once without double application");

    reward = Create("Reward QA").AddComponent<SB.Scripts.Reward.RewardManager>();
    var table = UnityEditor.AssetDatabase.LoadAssetAtPath<SB.Scripts.Reward.ChapterRewardTable>("Assets/SB/SO/Reward/Chapter01_Obtain_RewardTable.asset");
    Set(reward, "rewardTables", new[] { table });
    Set(reward, "playerProgression", progression);
    Set(reward, "currencyManager", currency);
    Call(reward, "HandleStageStarted", new SB.Core.EventBus.StageStartedEvent(1, 1));
    Call(reward, "OnEnable");
    var drop = Create("Drop QA").AddComponent<SB.Scripts.Reward.EnemyRewardDropCompo>();
    Set(drop, "dropCurrency", false);
    long xp = progression.Experience;
    long gold = currency.GetCurrency(SB.Scripts.Currency.CurrencyType.Gold);
    Call(drop, "OnEnable");
    drop.DropReward();
    drop.DropReward();
    Check(progression.Experience == xp + 10 && currency.GetCurrency(SB.Scripts.Currency.CurrencyType.Gold) == gold, "Enemy pays XP once and XP-only drop does not add currency");
    Call(drop, "OnEnable");
    drop.DropReward();
    Check(progression.Experience == xp + 20, "Pooled enemy can pay XP after respawn");
    SB.Core.EventBus.Bus<SB.Core.EventBus.EnemyRewardDropRequestedEvent>.Raise(new SB.Core.EventBus.EnemyRewardDropRequestedEvent(SB.Scripts.Reward.EnemyRewardType.Special, UnityEngine.Vector3.zero, false));
    SB.Core.EventBus.Bus<SB.Core.EventBus.EnemyRewardDropRequestedEvent>.Raise(new SB.Core.EventBus.EnemyRewardDropRequestedEvent(SB.Scripts.Reward.EnemyRewardType.Boss, UnityEngine.Vector3.zero, false));
    Check(progression.Experience == xp + 20 + 25 + 100, "Special and boss rewards use their configured XP");
    var entries = UnityEditor.AssetDatabase.FindAssets("t:ChapterRewardTable").Select(g => UnityEditor.AssetDatabase.LoadAssetAtPath<SB.Scripts.Reward.ChapterRewardTable>(UnityEditor.AssetDatabase.GUIDToAssetPath(g))).ToArray();
    foreach (var entry in entries)
        foreach (SB.Scripts.Reward.EnemyRewardType type in System.Enum.GetValues(typeof(SB.Scripts.Reward.EnemyRewardType)))
            Check(entry.TryGetRewardData(type, out var data) && data.Experience > 0, entry.name + " / " + type + " has XP");
    System.IO.File.WriteAllLines("Artifacts/QA/PlayerProgression/Checks.txt", checks);
    UnityEngine.Debug.Log("PROGRESSION_CHECKS " + checks.Count + " passed");
}
finally
{
    if (reward != null) Call(reward, "OnDisable");
    foreach (var go in objects) UnityEngine.Object.DestroyImmediate(go);
    UnityEngine.PlayerPrefs.DeleteKey(key);
    UnityEngine.PlayerPrefs.Save();
}
