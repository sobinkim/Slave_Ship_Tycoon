var p=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.Visual.BossBattlePresentation>();
var flow=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.GameFlowManager>();
var cam=UnityEngine.Camera.main;var d=p.GetComponent<UnityEngine.Playables.PlayableDirector>();
var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
object F(string name)=>p.GetType().GetField(name,flags).GetValue(p);
var report=new System.Collections.Generic.List<string>();int phase=0;bool killed=false;float killedAt=0;int clears=0;int starts=0;
float cameraSize=cam.orthographicSize;
string UI()=>string.Join(",",UnityEngine.Object.FindObjectsByType<UnityEngine.UIElements.UIDocument>(UnityEngine.FindObjectsSortMode.None).Select(x=>x.name+":"+x.rootVisualElement.resolvedStyle.display));
System.Action<SB.Core.EventBus.BattleStartEvent> started=null;started=evt=>{starts++;SB.Core.EventBus.Bus<SB.Core.EventBus.BattleStartEvent>.OnEvent-=started;};SB.Core.EventBus.Bus<SB.Core.EventBus.BattleStartEvent>.OnEvent+=started;
System.Action<SB.Core.EventBus.StageClearedEvent> clear=null;clear=evt=>{clears++;report.Add("complete="+p.VictoryCompleted+";starts="+starts+";clears="+clears+";deathSeconds="+(UnityEngine.Time.time-killedAt)+";cameraRestored="+(UnityEngine.Vector3.Distance(cam.transform.position,(UnityEngine.Vector3)F("cameraOrigin"))<.0001f)+";backgroundRestored="+(UnityEngine.Vector3.Distance(((SB.Scripts.ParallaxLayerManager)F("parallaxLayers")).transform.position,(UnityEngine.Vector3)F("backgroundOrigin"))<.0001f)+";sameSize="+(cam.orthographicSize==cameraSize));System.IO.File.WriteAllLines("Artifacts/QA/BossCinematics/VideoReferenceResult.txt",report);SB.Core.EventBus.Bus<SB.Core.EventBus.StageClearedEvent>.OnEvent-=clear;};SB.Core.EventBus.Bus<SB.Core.EventBus.StageClearedEvent>.OnEvent+=clear;
UnityEditor.EditorApplication.CallbackFunction watch=null;
watch=()=>{
 if(!UnityEditor.EditorApplication.isPlaying||p==null){UnityEditor.EditorApplication.update-=watch;return;}
 if(p.IsPlaying&&!p.IsVictoryPlaying && ((phase==0&&d.time>=.2)||(phase==1&&d.time>=1.4)||(phase==2&&d.time>=2.03)||(phase==3&&d.time>=2.85))){
  var boss=(SB.Scripts.Enemy)F("boss");var player=(UnityEngine.Transform)F("playerFleetRoot");
  report.Add("phase="+phase+";time="+d.time+";camera="+cam.transform.position+";boss="+boss.transform.position+";player="+player.position+";warning="+(UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.VisualElement>(UnityEngine.Object.FindObjectsByType<UnityEngine.UIElements.UIDocument>(UnityEngine.FindObjectsSortMode.None).Single(x=>x.name=="InGameScreen").rootVisualElement,"bossArrivalWarning").resolvedStyle.display)+";ui="+UI());
  phase++;UnityEngine.Time.timeScale=0;UnityEditor.EditorApplication.isPaused=true;return;
 }
 if(phase>=4&&!killed&&!p.IsPlaying){killed=true;killedAt=UnityEngine.Time.time;foreach(var e in UnityEngine.Object.FindObjectsByType<SB.Scripts.Enemy>(UnityEngine.FindObjectsSortMode.None))if(e.isActiveAndEnabled&&!e.IsDead)e.GetCompo<SB.Core.EntityHealth>().ApplyDamage(1000000000f,e.transform.position);}
 if(phase==4&&p.IsVictoryPlaying&&(float)F("lootElapsed")>=.65f){report.Add("crates="+p.VisualCrateCount+";particles="+p.transform.Find("LootPresentation").GetComponentsInChildren<UnityEngine.ParticleSystem>().Length+";warning="+(UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.VisualElement>(UnityEngine.Object.FindObjectsByType<UnityEngine.UIElements.UIDocument>(UnityEngine.FindObjectsSortMode.None).Single(x=>x.name=="InGameScreen").rootVisualElement,"bossArrivalWarning").resolvedStyle.display)+";ui="+UI());phase++;UnityEngine.Time.timeScale=0;UnityEditor.EditorApplication.isPaused=true;}
 if(clears>0)UnityEditor.EditorApplication.update-=watch;
};
UnityEngine.Time.timeScale=1;UnityEditor.EditorApplication.isPaused=false;flow.StartBossBattle();UnityEditor.EditorApplication.update+=watch;
return new{p.IsConfigured,p.IsPlaying};



