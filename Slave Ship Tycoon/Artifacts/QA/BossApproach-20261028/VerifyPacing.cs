if(!UnityEditor.EditorApplication.isPlaying)throw new System.InvalidOperationException("Play mode required");
var p=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.Visual.BossBattlePresentation>();
var flow=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.GameFlowManager>();
if(!flow.CanStartBossBattle)throw new System.InvalidOperationException("Boss unavailable");
var director=p.GetComponent<UnityEngine.Playables.PlayableDirector>();
var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
object Field(string n)=>p.GetType().GetField(n,flags).GetValue(p);
var player=(UnityEngine.Transform)Field("playerFleetRoot");
var camera=UnityEngine.Camera.main;
var samples=new System.Collections.Generic.List<string>();
int starts=0,maxShots=0,frames=0;float previousTime=-1f,previousX=0f,nextCapture=0f;
System.Action<SB.Core.EventBus.BattleStartEvent> onStart=e=>starts++;
SB.Core.EventBus.Bus<SB.Core.EventBus.BattleStartEvent>.OnEvent+=onStart;
var output="Artifacts/QA/BossApproach-20261028/After";
System.IO.Directory.CreateDirectory(output);
UnityEngine.Time.timeScale=1f;
UnityEditor.EditorApplication.isPaused=false;
flow.StartBossBattle();
if(!p.IsIntroductionPlaying){SB.Core.EventBus.Bus<SB.Core.EventBus.BattleStartEvent>.OnEvent-=onStart;throw new System.InvalidOperationException("Intro failed to start");}
var origin=(UnityEngine.Vector3)Field("cameraOrigin");
var size=(float)Field("cameraSize");
var playerOrigin=(UnityEngine.Vector3)Field("playerOrigin");
var startedAt=UnityEngine.Time.realtimeSinceStartup;
samples.Add("time,playerOffset,worldSpeed,cameraX,cameraSize,wind,seaStrength,shots");
UnityEditor.EditorApplication.CallbackFunction observer=null;
observer=()=>{
 if(!UnityEditor.EditorApplication.isPlaying||p==null){UnityEditor.EditorApplication.update-=observer;SB.Core.EventBus.Bus<SB.Core.EventBus.BattleStartEvent>.OnEvent-=onStart;return;}
 float time=(float)director.time;
 if(p.IsIntroductionPlaying){
  int shots=(int)Field("threatShotsFired");maxShots=System.Math.Max(maxShots,shots);
  float speed=previousTime>=0f&&time>previousTime?(player.position.x-previousX)/(time-previousTime):0f;
  var strength=(UnityEngine.AnimationCurve)Field("introTravelStrength");
  samples.Add(string.Join(",",new[]{time,player.position.x-playerOrigin.x,speed,camera.transform.position.x,camera.orthographicSize,p.IntroWindStrength,strength.Evaluate(time),(float)shots}.Select(v=>v.ToString("F4",System.Globalization.CultureInfo.InvariantCulture))));
  previousTime=time;previousX=player.position.x;
  if(time>=nextCapture){UnityEngine.ScreenCapture.CaptureScreenshot(output+"/frame-"+frames.ToString("D3")+".png");frames++;nextCapture=time+(time>=5.5f?.15f:.8f);}
 }
 if(!p.IsIntroductionPlaying || UnityEngine.Time.realtimeSinceStartup-startedAt>20f){
  samples.Add("battleStarts="+starts);
  samples.Add("maxThreatShots="+maxShots);
  samples.Add("cameraRestored="+(UnityEngine.Vector3.Distance(camera.transform.position,origin)<.001f));
  samples.Add("sizeRestored="+(UnityEngine.Mathf.Abs(camera.orthographicSize-size)<.001f));
  samples.Add("playerRestored="+(UnityEngine.Vector3.Distance(player.position,playerOrigin)<.001f));
  samples.Add("timelineDuration="+director.duration);
  System.IO.File.WriteAllLines("Artifacts/QA/BossApproach-20261028/Result.csv",samples);
  UnityEditor.EditorApplication.update-=observer;
  SB.Core.EventBus.Bus<SB.Core.EventBus.BattleStartEvent>.OnEvent-=onStart;
 }
};
UnityEditor.EditorApplication.update+=observer;
return "Recording actual boss entrance and battle handoff";
