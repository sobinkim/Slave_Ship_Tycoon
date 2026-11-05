var p=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.Visual.BossBattlePresentation>();
var flow=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.GameFlowManager>();var cam=UnityEngine.Camera.main;
var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
object F(string name)=>p.GetType().GetField(name,flags).GetValue(p);
UnityEngine.Time.timeScale=1;UnityEditor.EditorApplication.isPaused=false;flow.StartBossBattle();
var d=p.GetComponent<UnityEngine.Playables.PlayableDirector>();
bool holding=false;double heldAt=0;UnityEngine.Vector3 heldPosition=default;float heldSize=0;
UnityEditor.EditorApplication.CallbackFunction watch=null;watch=()=>{
 if(!UnityEditor.EditorApplication.isPlaying||p==null){UnityEngine.Time.timeScale=1;UnityEditor.EditorApplication.update-=watch;return;}
 if(!p.IsPlaying||d.time<2.4)return;
 if(!holding){holding=true;heldAt=UnityEditor.EditorApplication.timeSinceStartup;heldPosition=cam.transform.position;heldSize=cam.orthographicSize;UnityEngine.Time.timeScale=0;return;}
 if(UnityEditor.EditorApplication.timeSinceStartup-heldAt<.35)return;
 UnityEditor.EditorApplication.update-=watch;
 bool pauseStable=UnityEngine.Vector3.Distance(cam.transform.position,heldPosition)<.0001f&&cam.orthographicSize==heldSize;
 bool finite=!float.IsNaN(((UnityEngine.Vector3)F("cameraFollowVelocity")).x)&&!float.IsNaN((float)F("cameraSizeVelocity"));
 var cameraOrigin=(UnityEngine.Vector3)F("cameraOrigin");var playerOrigin=(UnityEngine.Vector3)F("playerOrigin");var enemyOrigin=(UnityEngine.Vector3)F("enemyOrigin");
 var animator=((SB.Core.EntityAnimator)F("threatAnimator")).RuntimeAnimator;
 var muzzle=(SB.Scripts.Projectiles.ShipMuzzleEffect)F("threatMuzzle");bool muzzleWasActive=muzzle!=null&&muzzle.isActiveAndEnabled;
 float savedSpeed=(float)F("savedThreatAttackSpeed");float normalSize=(float)F("cameraSize");
 UnityEngine.Time.timeScale=1;p.Cancel();
 System.IO.File.WriteAllText("Artifacts/QA/BossCinematics/CameraFlowCancelResult.txt","pauseStable="+pauseStable+";finiteVelocity="+finite+";velocityCleared="+(((UnityEngine.Vector3)F("cameraFollowVelocity")).sqrMagnitude==0f&&(float)F("cameraSizeVelocity")==0f)+";muzzleWasActive="+muzzleWasActive+";muzzleStopped="+(muzzle==null||!muzzle.isActiveAndEnabled)+";attackCleared="+(!animator.GetBool("ATTACK"))+";attackSpeedRestored="+(animator.GetFloat("AttackSpeedMultiplier")==savedSpeed)+";sizeRestored="+(cam.orthographicSize==normalSize)+";cameraRestored="+(UnityEngine.Vector3.Distance(cam.transform.position,cameraOrigin)<.0001f)+";playerRestored="+(UnityEngine.Vector3.Distance(((UnityEngine.Transform)F("playerFleetRoot")).position,playerOrigin)<.0001f)+";enemyRestored="+(UnityEngine.Vector3.Distance(((UnityEngine.Transform)F("enemyFleetRoot")).position,enemyOrigin)<.0001f)+";backgroundRestored="+(UnityEngine.Vector3.Distance(((SB.Scripts.ParallaxLayerManager)F("parallaxLayers")).transform.position,(UnityEngine.Vector3)F("backgroundOrigin"))<.0001f)+";playing="+p.IsPlaying+";timeScale="+UnityEngine.Time.timeScale);
 flow.StartStage();
};UnityEditor.EditorApplication.update+=watch;
return p.IsPlaying;
