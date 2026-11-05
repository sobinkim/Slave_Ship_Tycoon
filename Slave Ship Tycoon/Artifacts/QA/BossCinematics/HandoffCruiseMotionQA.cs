var p=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.Visual.BossBattlePresentation>();
var flow=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.GameFlowManager>();
var d=p.GetComponent<UnityEngine.Playables.PlayableDirector>();var cam=UnityEngine.Camera.main;
var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
object F(string name)=>p.GetType().GetField(name,flags).GetValue(p);
string dir="Artifacts/QA/BossCinematics/HandoffCruiseFrames";System.IO.Directory.CreateDirectory(dir);
var frames=new System.Collections.Generic.List<string>();int count=0,starts=0,maxShots=0,maxProjectiles=0;float next=0,end=0,minSize=cam.orthographicSize,originalSize=cam.orthographicSize;float minFocusX=float.PositiveInfinity,maxFocusX=float.NegativeInfinity,minFocusY=float.PositiveInfinity,maxFocusY=float.NegativeInfinity,minFocusSize=float.PositiveInfinity,maxFocusSize=float.NegativeInfinity;int maxOpeningWind=0;bool openingHeld=true;float minHandoffSpeed=float.PositiveInfinity,maxHandoffSpeed=0,minHandoffWind=float.PositiveInfinity,minHandoffSea=float.PositiveInfinity,maxHandoffSea=0;float minOpeningSpeed=float.PositiveInfinity;float prePanStart=float.NaN,prePanEnd=float.NaN,minRevealSpeed=float.PositiveInfinity,previousPlayerX=0,previousPlayerTime=0;bool completed=false,muzzleSeen=false,poseSeen=false,healthUnchanged=true;
System.Action<SB.Core.EventBus.BattleStartEvent> started=null;started=evt=>{starts++;SB.Core.EventBus.Bus<SB.Core.EventBus.BattleStartEvent>.OnEvent-=started;};SB.Core.EventBus.Bus<SB.Core.EventBus.BattleStartEvent>.OnEvent+=started;
UnityEngine.Time.timeScale=1;UnityEditor.EditorApplication.isPaused=false;flow.StartBossBattle();
var ships=UnityEngine.Object.FindObjectsByType<SB.Scripts.Ship>(UnityEngine.FindObjectsSortMode.None).Where(x=>x.isActiveAndEnabled&&!x.IsDead).ToArray();
var hp=ships.Select(s=>s.GetCompo<SB.Core.EntityHealth>().CurrentHealth).ToArray();
UnityEditor.EditorApplication.CallbackFunction watch=null;watch=()=>{
 if(!UnityEditor.EditorApplication.isPlaying||p==null){UnityEditor.EditorApplication.update-=watch;return;}
 float time=(float)d.time;
 if(p.IsPlaying&&!p.IsVictoryPlaying){
  var player=(UnityEngine.Transform)F("playerFleetRoot");if(time>=3f&&time<=4.5f&&previousPlayerTime>0&&time>previousPlayerTime){float v=(player.position.x-previousPlayerX)/(time-previousPlayerTime);minHandoffSpeed=UnityEngine.Mathf.Min(minHandoffSpeed,v);maxHandoffSpeed=UnityEngine.Mathf.Max(maxHandoffSpeed,v);minHandoffWind=UnityEngine.Mathf.Min(minHandoffWind,p.IntroWindStrength);float sea=((SB.Scripts.ParallaxLayerManager)F("parallaxLayers")).SeaTravelSpeed;minHandoffSea=UnityEngine.Mathf.Min(minHandoffSea,sea);maxHandoffSea=UnityEngine.Mathf.Max(maxHandoffSea,sea);}if(time>=.1f&&time<3f){maxOpeningWind=System.Math.Max(maxOpeningWind,UnityEngine.Object.FindFirstObjectByType<SB.Scripts.Bounty.PursuitRushWindEffect>().VisibleStreakCount);openingHeld&=((UnityEngine.AnimationCurve)F("playerFocusWeight")).Evaluate(time)>.999f;if(previousPlayerTime>0&&time>previousPlayerTime)minOpeningSpeed=UnityEngine.Mathf.Min(minOpeningSpeed,(player.position.x-previousPlayerX)/(time-previousPlayerTime));}if(time>=3.05f&&float.IsNaN(prePanStart))prePanStart=player.position.x;if(time<=3.45f)prePanEnd=player.position.x;if(time>=3.8f&&time<=5.3f&&previousPlayerTime>0&&time>previousPlayerTime)minRevealSpeed=UnityEngine.Mathf.Min(minRevealSpeed,(player.position.x-previousPlayerX)/(time-previousPlayerTime));previousPlayerX=player.position.x;previousPlayerTime=time;maxShots=System.Math.Max(maxShots,(int)F("threatShotsFired"));minSize=UnityEngine.Mathf.Min(minSize,cam.orthographicSize); if(time>=1.65f&&time<=3.3f){minFocusX=UnityEngine.Mathf.Min(minFocusX,cam.transform.position.x);maxFocusX=UnityEngine.Mathf.Max(maxFocusX,cam.transform.position.x);minFocusY=UnityEngine.Mathf.Min(minFocusY,cam.transform.position.y);maxFocusY=UnityEngine.Mathf.Max(maxFocusY,cam.transform.position.y);minFocusSize=UnityEngine.Mathf.Min(minFocusSize,cam.orthographicSize);maxFocusSize=UnityEngine.Mathf.Max(maxFocusSize,cam.orthographicSize);}
  maxProjectiles=System.Math.Max(maxProjectiles,UnityEngine.Object.FindObjectsByType<SB.Scripts.Projectiles.BaseProjectile>(UnityEngine.FindObjectsSortMode.None).Count(x=>x.isActiveAndEnabled));
  muzzleSeen|=(UnityEngine.Object)F("threatMuzzle")!=null;
  poseSeen|=(bool)F("threatPoseActive");
  for(int i=0;i<ships.Length;i++)if(ships[i]!=null)healthUnchanged&=UnityEngine.Mathf.Approximately(ships[i].GetCompo<SB.Core.EntityHealth>().CurrentHealth,hp[i]);
 }
 if(!p.IsPlaying&&!completed){completed=true;end=UnityEngine.Time.time;}
 if(completed)time=9.75f+(UnityEngine.Time.time-end);
 if(time>=next){string path=dir+"/frame-"+count.ToString("D3")+".png";UnityEngine.ScreenCapture.CaptureScreenshot(path);frames.Add(time.ToString("R",System.Globalization.CultureInfo.InvariantCulture)+","+path);next=time+.06f;count++;}
 if(completed&&time>=10.1f){
  UnityEditor.EditorApplication.update-=watch;
  System.IO.File.WriteAllLines("Artifacts/QA/BossCinematics/BossHandoffCruiseFrames.csv",frames);
  System.IO.File.WriteAllText("Artifacts/QA/BossCinematics/HandoffCruiseMotionResult.txt","handoffSpeedMin="+minHandoffSpeed+";handoffSpeedMax="+maxHandoffSpeed+";handoffWindMin="+minHandoffWind+";handoffSeaMin="+minHandoffSea+";handoffSeaMax="+maxHandoffSea+";maxOpeningWind="+maxOpeningWind+";openingHeld="+openingHeld+";minOpeningSpeed="+minOpeningSpeed+";prePanMovement="+(prePanEnd-prePanStart)+";minimumRevealSpeed="+minRevealSpeed+";shots="+maxShots+";focusHorizontalTravel="+(maxFocusX-minFocusX)+";focusVerticalTravel="+(maxFocusY-minFocusY)+";focusSizeTravel="+(maxFocusSize-minFocusSize)+";starts="+starts+";frames="+count+";muzzleSeen="+muzzleSeen+";poseSeen="+poseSeen+";maxIntroProjectiles="+maxProjectiles+";healthUnchanged="+healthUnchanged+";minimumCameraSize="+minSize+";sizeRestored="+(cam.orthographicSize==originalSize)+";cameraRestored="+(UnityEngine.Vector3.Distance(cam.transform.position,(UnityEngine.Vector3)F("cameraOrigin"))<.0001f)+";backgroundRestored="+(UnityEngine.Vector3.Distance(((SB.Scripts.ParallaxLayerManager)F("parallaxLayers")).transform.position,(UnityEngine.Vector3)F("backgroundOrigin"))<.0001f));
 }
};UnityEditor.EditorApplication.update+=watch;
return new{p.IsConfigured,p.IsPlaying};





