var p=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.Visual.BossBattlePresentation>();var flow=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.GameFlowManager>();var d=p.GetComponent<UnityEngine.Playables.PlayableDirector>();var cam=UnityEngine.Camera.main;var origin=cam.transform.position;float size=cam.orthographicSize;
var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;object F(string name)=>p.GetType().GetField(name,flags).GetValue(p);
UnityEngine.Time.timeScale=1;UnityEditor.EditorApplication.isPaused=false;flow.StartBossBattle();d.time=d.duration;d.Evaluate();
bool killed=false,cancelled=false;double cancelledAt=0;int before=0;
UnityEditor.EditorApplication.CallbackFunction watch=null;watch=()=>{
 if(!UnityEditor.EditorApplication.isPlaying||p==null){UnityEditor.EditorApplication.update-=watch;return;}
 if(!p.IsPlaying&&!killed){killed=true;foreach(var e in UnityEngine.Object.FindObjectsByType<SB.Scripts.Enemy>(UnityEngine.FindObjectsSortMode.None))if(e.isActiveAndEnabled&&!e.IsDead)e.GetCompo<SB.Core.EntityHealth>().ApplyDamage(1000000000f,e.transform.position);}
 if(killed&&!cancelled&&p.IsVictoryPlaying&&(float)F("lootElapsed")>.3f){before=p.VisualCrateCount;p.Cancel();cancelled=true;cancelledAt=UnityEditor.EditorApplication.timeSinceStartup;}
 if(cancelled&&UnityEditor.EditorApplication.timeSinceStartup-cancelledAt>.15){UnityEditor.EditorApplication.update-=watch;var root=(UnityEngine.Transform)F("lootRoot");System.IO.File.WriteAllText("Artifacts/QA/BossCinematics/LootCancelResult.txt","cratesBefore="+before+";cratesAfter="+p.VisualCrateCount+";activeLootObjects="+root.GetComponentsInChildren<UnityEngine.SpriteRenderer>().Count(x=>x.gameObject.activeInHierarchy)+";cameraRestored="+(UnityEngine.Vector3.Distance(cam.transform.position,origin)<.0001f)+";sizeRestored="+(cam.orthographicSize==size)+";stopped="+(!p.IsPlaying));flow.StartStage();}
};UnityEditor.EditorApplication.update+=watch;return true;
