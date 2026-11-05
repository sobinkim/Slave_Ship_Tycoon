var manager = UnityEngine.Object.FindFirstObjectByType<SB.Scripts.Visual.PannelManager>();
manager.ClickPanelButton(SB.Scripts.Visual.PanelType.Fleet);
var fleet = UnityEngine.Object.FindFirstObjectByType<SB.UI.Fleet.FleetToolkitScreen>();
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
var offset = typeof(SB.UI.Fleet.FleetToolkitScreen).GetField("panelOffsetPercent", flags);
var close = typeof(SB.UI.Fleet.FleetToolkitScreen).GetMethod("CloseToUpgrade", flags);
double closeAt = UnityEditor.EditorApplication.timeSinceStartup + .5d;
bool requested = false;
UnityEditor.EditorApplication.CallbackFunction tick = null;
tick = () =>
{
    if (!fleet) { UnityEditor.EditorApplication.update -= tick; return; }
    if (!requested && UnityEditor.EditorApplication.timeSinceStartup >= closeAt)
    {
        requested = true;
        close.Invoke(fleet, null);
    }
    if (requested && fleet.isActiveAndEnabled && (float)offset.GetValue(fleet) > 65f)
    {
        UnityEditor.EditorApplication.update -= tick;
        UnityEditor.EditorApplication.isPaused = true;
        System.IO.File.WriteAllText("Artifacts/QA/FleetExit/Mid-State.txt", "Offset=" + offset.GetValue(fleet) + "\nClosing=" + manager.IsFleetClosingToUpgrade + "\nTimeScale=" + UnityEngine.Time.timeScale);
    }
};
UnityEditor.EditorApplication.update += tick;
return new { scheduled = true, duration = typeof(SB.UI.Fleet.FleetToolkitScreen).GetField("exitDurationSeconds", flags).GetValue(fleet) };
