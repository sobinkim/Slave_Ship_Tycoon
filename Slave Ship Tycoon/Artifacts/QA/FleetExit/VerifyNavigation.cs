var manager = UnityEngine.Object.FindFirstObjectByType<SB.Scripts.Visual.PannelManager>();
var controller = UnityEngine.Object.FindFirstObjectByType<SB.UI.InGame.InGameToolkitScreen>();
var recruitment = UnityEngine.Object.FindFirstObjectByType<SB.UI.Recruitment.RecruitmentToolkitScreen>(UnityEngine.FindObjectsInactive.Include);
var state = new UnityEditor.SerializedObject(controller);
var navigation = (UnityEngine.UIElements.UIDocument)state.FindProperty("navigationDocument").objectReferenceValue;
var hud = (UnityEngine.UIElements.UIDocument)state.FindProperty("document").objectReferenceValue;
var root = navigation.rootVisualElement;
var originalPanel = manager.CurrentPanel;
bool shopWasOpen = recruitment.gameObject.activeInHierarchy;
var skills = UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.Button>(root, "skillsNav");
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
var simulate = System.Linq.Enumerable.First(typeof(UnityEngine.UIElements.Clickable).GetMethods(flags), m => m.Name == "SimulateSingleClick" && System.Linq.Enumerable.All(m.GetParameters(), p => typeof(UnityEngine.UIElements.EventBase).IsAssignableFrom(p.ParameterType) || p.ParameterType == typeof(int)));
using (var evt = UnityEngine.UIElements.NavigationSubmitEvent.GetPooled())
{
    evt.target = skills;
    var args = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(simulate.GetParameters(), p => p.ParameterType == typeof(int) ? (object)0 : evt));
    simulate.Invoke(skills.clickable, args);
}
bool switchedToSkills = manager.CurrentPanel == SB.Scripts.Visual.PanelType.CommanderSkills;
bool closedShop = !recruitment.gameObject.activeInHierarchy;
var setResult = typeof(SB.UI.Recruitment.RecruitmentToolkitScreen).GetMethod("SetResultOpen", flags);
setResult.Invoke(recruitment, new object[] { true });
bool hiddenForResult = root.style.display.value == UnityEngine.UIElements.DisplayStyle.None;
setResult.Invoke(recruitment, new object[] { false });
bool restoredAfterResult = root.style.display.value == UnityEngine.UIElements.DisplayStyle.Flex;
manager.ClickPanelButton(originalPanel);
if (shopWasOpen) recruitment.Open();
var report = new { switchedToSkills, closedShop, hiddenForResult, restoredAfterResult, noDuplicateNavigation = UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.Button>(hud.rootVisualElement, "skillsNav") == null, order = navigation.sortingOrder };
System.IO.Directory.CreateDirectory("Artifacts/QA/NavigationOverlay");
System.IO.File.WriteAllText("Artifacts/QA/NavigationOverlay/Checks.json", Newtonsoft.Json.JsonConvert.SerializeObject(report, Newtonsoft.Json.Formatting.Indented));
return report;
