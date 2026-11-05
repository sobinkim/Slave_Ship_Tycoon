var p=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.Visual.BossBattlePresentation>();
var flow=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.GameFlowManager>();
var d=p.GetComponent<UnityEngine.Playables.PlayableDirector>();
var cam=UnityEngine.Camera.main;
var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
object F(string name)=>p.GetType().GetField(name,flags).GetValue(p);
string dir="Artifacts/QA/BossCinematics/SoftFrames";
System.IO.Directory.CreateDirectory(dir);
var frames=new System.Collections.Generic.List<string>();
int count=0;float next=0;bool completed=false;float end=0;int starts=0;
System.Action<SB.Core.EventBus.BattleStartEvent> started=null;
started=evt=>{starts++;SB.Core.EventBus.Bus<SB.Core.EventBus.BattleStartEvent>.OnEvent-=started;};
SB.Core.EventBus.Bus<SB.Core.EventBus.BattleStartEvent>.OnEvent+=started;
UnityEditor.EditorApplication.CallbackFunction watch=null;
watch=()=>{
 if(!UnityEditor.EditorApplication.isPlaying||p==null){UnityEditor.EditorApplication.update-=watch;return;}
 float time=(float)d.time;
 if(!p.IsPlaying&&!completed){completed=true;end=UnityEngine.Time.time;}
 if(completed)time=5.8f+(UnityEngine.Time.time-end);
 if(time>=next){
  string path=dir+"/frame-"+count.ToString("D3")+".png";
  UnityEngine.ScreenCapture.CaptureScreenshot(path);
  frames.Add(time.ToString("R",System.Globalization.CultureInfo.InvariantCulture)+","+path);
  next=time+.08f;count++;
 }
 if(completed&&time>=6.2f){
  UnityEditor.EditorApplication.update-=watch;
  System.IO.File.WriteAllLines("Artifacts/QA/BossCinematics/SoftIntroFrames.csv",frames);
  System.IO.File.WriteAllText("Artifacts/QA/BossCinematics/SoftIntroMotionResult.txt",
   "starts="+starts+";warningAbsent="+(!UnityEngine.Object.FindObjectsByType<UnityEngine.UIElements.UIDocument>(UnityEngine.FindObjectsSortMode.None).Any(x=>UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.VisualElement>(x.rootVisualElement,"bossArrivalWarning")!=null))+";frames="+count+";cameraRestored="+(UnityEngine.Vector3.Distance(cam.transform.position,(UnityEngine.Vector3)F("cameraOrigin"))<.0001f)+
   ";backgroundRestored="+(UnityEngine.Vector3.Distance(((SB.Scripts.ParallaxLayerManager)F("parallaxLayers")).transform.position,(UnityEngine.Vector3)F("backgroundOrigin"))<.0001f));
 }
};
UnityEngine.Time.timeScale=1;UnityEditor.EditorApplication.isPaused=false;flow.StartBossBattle();UnityEditor.EditorApplication.update+=watch;
return new{p.IsConfigured,p.IsPlaying};

