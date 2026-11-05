var p=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.Visual.BossBattlePresentation>();var flow=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.GameFlowManager>();var cam=UnityEngine.Camera.main;var d=p.GetComponent<UnityEngine.Playables.PlayableDirector>();
var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;object F(string name)=>p.GetType().GetField(name,flags).GetValue(p);
System.IO.Directory.CreateDirectory("Artifacts/QA/BossCinematics/LootWaterIntro");System.IO.Directory.CreateDirectory("Artifacts/QA/BossCinematics/LootWaterLanding");
var introFrames=new System.Collections.Generic.List<string>();var lootFrames=new System.Collections.Generic.List<string>();var report=new System.Collections.Generic.List<string>();
int starts=0,clears=0,maxShots=0;float nextIntro=0,nextLoot=0,previousTime=0,previousX=0,minOpening=100,maxOpening=0,minLate=100,maxLate=0,minSea=100,maxSea=0,lastLanding=0;bool ended=false,killed=false,geometry=false;float endedAt=0;float normalSize=cam.orthographicSize;
string Format(float time)=>time.ToString("R",System.Globalization.CultureInfo.InvariantCulture);
System.Action<SB.Core.EventBus.BattleStartEvent> start=null;start=evt=>{starts++;};SB.Core.EventBus.Bus<SB.Core.EventBus.BattleStartEvent>.OnEvent+=start;
System.Action<SB.Core.EventBus.StageClearedEvent> clear=null;clear=evt=>{clears++;report.Add("victoryCompleted="+p.VictoryCompleted+";allLanded="+((float)F("lootElapsed")>=lastLanding)+";lootElapsed="+F("lootElapsed"));};SB.Core.EventBus.Bus<SB.Core.EventBus.StageClearedEvent>.OnEvent+=clear;
UnityEngine.Time.timeScale=1;UnityEditor.EditorApplication.isPaused=false;flow.StartBossBattle();
UnityEditor.EditorApplication.CallbackFunction watch=null;watch=()=>{
 if(!UnityEditor.EditorApplication.isPlaying||p==null){UnityEditor.EditorApplication.update-=watch;SB.Core.EventBus.Bus<SB.Core.EventBus.BattleStartEvent>.OnEvent-=start;SB.Core.EventBus.Bus<SB.Core.EventBus.StageClearedEvent>.OnEvent-=clear;return;}
 float time=(float)d.time;
 if(p.IsIntroductionPlaying){
  var player=(UnityEngine.Transform)F("playerFleetRoot");if(previousTime>0&&time>previousTime){float speed=(player.position.x-previousX)/(time-previousTime);if(time>=.25f&&time<=4.5f){minOpening=UnityEngine.Mathf.Min(minOpening,speed);maxOpening=UnityEngine.Mathf.Max(maxOpening,speed);}if(time>=6.3f&&time<=8.6f){minLate=UnityEngine.Mathf.Min(minLate,speed);maxLate=UnityEngine.Mathf.Max(maxLate,speed);float sea=((SB.Scripts.ParallaxLayerManager)F("parallaxLayers")).SeaTravelSpeed;minSea=UnityEngine.Mathf.Min(minSea,sea);maxSea=UnityEngine.Mathf.Max(maxSea,sea);}}
  previousX=player.position.x;previousTime=time;maxShots=System.Math.Max(maxShots,(int)F("threatShotsFired"));
 }
 if(!p.IsPlaying&&!ended){ended=true;endedAt=UnityEngine.Time.time;}
 if(ended)time=9.75f+(UnityEngine.Time.time-endedAt);
 if(!killed&&time>=nextIntro){string path="Artifacts/QA/BossCinematics/LootWaterIntro/frame-"+introFrames.Count.ToString("D3")+".png";UnityEngine.ScreenCapture.CaptureScreenshot(path);introFrames.Add(Format(time)+","+path);nextIntro=time+.08f;}
 if(ended&&!killed&&time>=10.1f){killed=true;foreach(var e in UnityEngine.Object.FindObjectsByType<SB.Scripts.Enemy>(UnityEngine.FindObjectsSortMode.None))if(e.isActiveAndEnabled&&!e.IsDead)e.GetCompo<SB.Core.EntityHealth>().ApplyDamage(1000000000f,e.transform.position);}
 if(killed&&!geometry&&p.VisualCrateCount>0){
  geometry=true;float minX=100,maxX=-100,minY=100,maxY=-100,minDuration=100,maxDuration=0;
  foreach(var crate in (System.Collections.IEnumerable)F("crates")){var type=crate.GetType();var landing=(UnityEngine.Vector3)type.GetField("Landing").GetValue(crate);float duration=(float)type.GetField("Duration").GetValue(crate),delay=(float)type.GetField("Delay").GetValue(crate);minX=UnityEngine.Mathf.Min(minX,landing.x);maxX=UnityEngine.Mathf.Max(maxX,landing.x);minY=UnityEngine.Mathf.Min(minY,landing.y);maxY=UnityEngine.Mathf.Max(maxY,landing.y);minDuration=UnityEngine.Mathf.Min(minDuration,duration);maxDuration=UnityEngine.Mathf.Max(maxDuration,duration);lastLanding=UnityEngine.Mathf.Max(lastLanding,delay+duration);}
  report.Add("crates="+p.VisualCrateCount+";landingWidth="+(maxX-minX)+";landingDepth="+(maxY-minY)+";flightSecondsMin="+minDuration+";flightSecondsMax="+maxDuration+";lastLanding="+lastLanding);
 }
 if(geometry&&clears==0){float lootTime=(float)F("lootElapsed");if(lootTime>=nextLoot){string path="Artifacts/QA/BossCinematics/LootWaterLanding/frame-"+lootFrames.Count.ToString("D3")+".png";UnityEngine.ScreenCapture.CaptureScreenshot(path);lootFrames.Add(Format(lootTime)+","+path);nextLoot=lootTime+.05f;}}
 if(clears>0){UnityEditor.EditorApplication.update-=watch;SB.Core.EventBus.Bus<SB.Core.EventBus.BattleStartEvent>.OnEvent-=start;SB.Core.EventBus.Bus<SB.Core.EventBus.StageClearedEvent>.OnEvent-=clear;report.Add("starts="+starts+";clears="+clears+";shots="+maxShots+";openingSpeed="+minOpening+".."+maxOpening+";lateSpeed="+minLate+".."+maxLate+";lateSea="+minSea+".."+maxSea+";cameraRestored="+(UnityEngine.Vector3.Distance(cam.transform.position,(UnityEngine.Vector3)F("cameraOrigin"))<.0001f)+";sizeRestored="+(cam.orthographicSize==normalSize));System.IO.File.WriteAllLines("Artifacts/QA/BossCinematics/LootWaterResult.txt",report);System.IO.File.WriteAllLines("Artifacts/QA/BossCinematics/LootWaterIntroFrames.csv",introFrames);System.IO.File.WriteAllLines("Artifacts/QA/BossCinematics/LootWaterLandingFrames.csv",lootFrames);}
};UnityEditor.EditorApplication.update+=watch;return p.IsPlaying;
