if (UnityEditor.EditorApplication.isPlaying) throw new System.InvalidOperationException("Stop Play Mode before authoring navigation.");
var controller = UnityEngine.Object.FindFirstObjectByType<SB.UI.InGame.InGameToolkitScreen>(UnityEngine.FindObjectsInactive.Include);
var controllerState = new UnityEditor.SerializedObject(controller);
var hudDocument = (UnityEngine.UIElements.UIDocument)controllerState.FindProperty("document").objectReferenceValue;
var navigationProperty = controllerState.FindProperty("navigationDocument");
var navigation = (UnityEngine.UIElements.UIDocument)navigationProperty.objectReferenceValue;
if (navigation == null)
{
    var host = new UnityEngine.GameObject("BottomNavigationScreen");
    UnityEditor.Undo.RegisterCreatedObjectUndo(host, "Separate shared bottom navigation");
    host.transform.SetParent(hudDocument.transform.parent, false);
    navigation = UnityEditor.Undo.AddComponent<UnityEngine.UIElements.UIDocument>(host);
}
navigation.panelSettings = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelSettings>("Assets/SB/UI/Shared/Settings/HarborPanelSettings.asset");
navigation.visualTreeAsset = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.VisualTreeAsset>("Assets/SB/UI/InGame/InGameNavigation.uxml");
if (navigation.panelSettings == null || navigation.visualTreeAsset == null) throw new System.InvalidOperationException("Navigation UI assets not imported.");
navigation.sortingOrder = 15;
navigationProperty.objectReferenceValue = navigation;
controllerState.ApplyModifiedProperties();
UnityEditor.EditorUtility.SetDirty(navigation);
var transition = UnityEngine.Object.FindFirstObjectByType<SB.UI.Shared.ScreenEntryTransition>(UnityEngine.FindObjectsInactive.Include);
var transitionState = new UnityEditor.SerializedObject(transition);
var documents = transitionState.FindProperty("hiddenDocuments");
bool alreadyLinked = false;
for (int i = 0; i < documents.arraySize; i++) if (documents.GetArrayElementAtIndex(i).objectReferenceValue == navigation) alreadyLinked = true;
if (!alreadyLinked) { int index = documents.arraySize; documents.arraySize++; documents.GetArrayElementAtIndex(index).objectReferenceValue = navigation; }
transitionState.ApplyModifiedProperties();
UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(controller.gameObject.scene);
UnityEditor.SceneManagement.EditorSceneManager.SaveScene(controller.gameObject.scene);
return new { document = navigation.name, order = navigation.sortingOrder, transitionDocuments = documents.arraySize, scene = controller.gameObject.scene.path };
