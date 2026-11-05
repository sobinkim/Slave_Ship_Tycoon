var p=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.Visual.BossBattlePresentation>();
var flow=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.GameFlowManager>();
var d=p.GetComponent<UnityEngine.Playables.PlayableDirector>();
var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
object Field(string name)=>p.GetType().GetField(name,flags).GetValue(p);
UnityEngine.Time.timeScale=1;UnityEditor.EditorApplication.isPaused=false;
UnityEditor.EditorApplication.CallbackFunction watch=null;
watch=()=>{
 if(!UnityEditor.EditorApplication.isPlaying){UnityEditor.EditorApplication.update-=watch;return;}
 if(!p.IsPlaying || d.time<.85) return;
 UnityEditor.EditorApplication.update-=watch;
 var origin=(UnityEngine.Vector3)Field("cameraOrigin");
 var playerOrigin=(UnityEngine.Vector3)Field("playerOrigin");var enemyOrigin=(UnityEngine.Vector3)Field("enemyOrigin");
 var cam=(UnityEngine.Camera)Field("gameplayCamera");
 p.Cancel();
 var nav=UnityEngine.Object.FindObjectsByType<UnityEngine.UIElements.UIDocument>(UnityEngine.FindObjectsSortMode.None).Single(x=>x.name=="BottomNavigationScreen");
 System.IO.File.WriteAllText("Artifacts/QA/BossCinematics/CancelResult.txt","playing="+p.IsPlaying+"; crates="+p.VisualCrateCount+"; cameraRestored="+(UnityEngine.Vector3.Distance(origin,cam.transform.position)<.0001f)+"; playerRestored="+(UnityEngine.Vector3.Distance(playerOrigin,((UnityEngine.Transform)Field("playerFleetRoot")).position)<.0001f)+"; enemyRestored="+(UnityEngine.Vector3.Distance(enemyOrigin,((UnityEngine.Transform)Field("enemyFleetRoot")).position)<.0001f)+"; navigationDisplay="+nav.rootVisualElement.resolvedStyle.display+"; timeScale="+UnityEngine.Time.timeScale);
 flow.StartStage();
};
flow.StartBossBattle();UnityEditor.EditorApplication.update+=watch;
return "Cancel active introduction and verify restoration";
