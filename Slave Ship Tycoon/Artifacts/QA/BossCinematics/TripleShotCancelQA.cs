var p=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.Visual.BossBattlePresentation>();
var flow=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.GameFlowManager>();var cam=UnityEngine.Camera.main;
var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
object F(string name)=>p.GetType().GetField(name,flags).GetValue(p);
UnityEngine.Time.timeScale=1;UnityEditor.EditorApplication.isPaused=false;flow.StartBossBattle();
var d=p.GetComponent<UnityEngine.Playables.PlayableDirector>();
UnityEditor.EditorApplication.CallbackFunction watch=null;watch=()=>{
 if(!UnityEditor.EditorApplication.isPlaying||p==null){UnityEditor.EditorApplication.update-=watch;return;}
 if(!p.IsPlaying||d.time<3.05)return;
 UnityEditor.EditorApplication.update-=watch;
 var cameraOrigin=(UnityEngine.Vector3)F("cameraOrigin");var playerOrigin=(UnityEngine.Vector3)F("playerOrigin");var enemyOrigin=(UnityEngine.Vector3)F("enemyOrigin");
 var animator=((SB.Core.EntityAnimator)F("threatAnimator")).RuntimeAnimator;
 var muzzle=(SB.Scripts.Projectiles.ShipMuzzleEffect)F("threatMuzzle");bool muzzleWasActive=muzzle!=null&&muzzle.isActiveAndEnabled;bool poseWasActive=(bool)F("threatPoseActive");
 float savedSpeed=(float)F("savedThreatAttackSpeed");float normalSize=(float)F("cameraSize");
 int shots=(int)F("threatShotsFired");p.Cancel();
 bool cameraRestored=UnityEngine.Vector3.Distance(cam.transform.position,cameraOrigin)<.0001f;
 bool playerRestored=UnityEngine.Vector3.Distance(((UnityEngine.Transform)F("playerFleetRoot")).position,playerOrigin)<.0001f;
 bool enemyRestored=UnityEngine.Vector3.Distance(((UnityEngine.Transform)F("enemyFleetRoot")).position,enemyOrigin)<.0001f;
 bool backgroundRestored=UnityEngine.Vector3.Distance(((SB.Scripts.ParallaxLayerManager)F("parallaxLayers")).transform.position,(UnityEngine.Vector3)F("backgroundOrigin"))<.0001f;
 System.IO.File.WriteAllText("Artifacts/QA/BossCinematics/TripleShotCancelResult.txt","shotsBeforeCancel="+shots+";activeMuzzlesAfter="+UnityEngine.Object.FindObjectsByType<SB.Scripts.Projectiles.ShipMuzzleEffect>(UnityEngine.FindObjectsSortMode.None).Count(x=>x.isActiveAndEnabled)+";muzzleWasActive="+muzzleWasActive+";poseWasActive="+poseWasActive+";muzzleStopped="+(muzzle==null||!muzzle.isActiveAndEnabled)+";attackCleared="+(!animator.GetBool("ATTACK"))+";attackSpeedRestored="+(animator.GetFloat("AttackSpeedMultiplier")==savedSpeed)+";sizeRestored="+(cam.orthographicSize==normalSize)+";cameraRestored="+cameraRestored+";playerRestored="+playerRestored+";enemyRestored="+enemyRestored+";backgroundRestored="+backgroundRestored+";playing="+p.IsPlaying+";timeScale="+UnityEngine.Time.timeScale);
 flow.StartStage();
};UnityEditor.EditorApplication.update+=watch;
return p.IsPlaying;

