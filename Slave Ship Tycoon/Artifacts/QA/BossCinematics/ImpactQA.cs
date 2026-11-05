var p=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.Visual.BossBattlePresentation>();
var flow=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.GameFlowManager>();
var cam=UnityEngine.Camera.main;
var director=p.GetComponent<UnityEngine.Playables.PlayableDirector>();
var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
float LootTime()=>(float)p.GetType().GetField("lootElapsed",flags).GetValue(p);
var report=new System.Collections.Generic.List<string>();
int phase=1;bool killed=false;float killedAt=0;float maxCameraDelta=0;int clearCount=0;
UnityEngine.Time.timeScale=1;UnityEditor.EditorApplication.isPaused=false;
flow.StartBossBattle();var origin=cam.transform.position;float size=cam.orthographicSize;
string Ui()=>string.Join(",",UnityEngine.Object.FindObjectsByType<UnityEngine.UIElements.UIDocument>(UnityEngine.FindObjectsSortMode.None).Select(x=>x.name+":"+x.rootVisualElement.resolvedStyle.display));
System.Action<SB.Core.EventBus.StageClearedEvent> cleared=null;
cleared=evt=>{clearCount++;report.Add("completed="+p.VictoryCompleted+";clearCount="+clearCount+";deathPresentationSeconds="+(UnityEngine.Time.time-killedAt)+";cameraMaxDelta="+maxCameraDelta+";cameraSizeUnchanged="+(size==cam.orthographicSize));report.Add("visibleCratesAtEnd="+p.transform.Find("LootPresentation").GetComponentsInChildren<UnityEngine.SpriteRenderer>().Count(x=>x.name.StartsWith("BossLoot_")&&x.enabled));System.IO.File.WriteAllLines("Artifacts/QA/BossCinematics/Polished-ImpactResult.txt",report);SB.Core.EventBus.Bus<SB.Core.EventBus.StageClearedEvent>.OnEvent-=cleared;};
SB.Core.EventBus.Bus<SB.Core.EventBus.StageClearedEvent>.OnEvent+=cleared;
UnityEditor.EditorApplication.CallbackFunction watch=null;
watch=()=>{
 if(!UnityEditor.EditorApplication.isPlaying||p==null){UnityEditor.EditorApplication.update-=watch;return;}
 maxCameraDelta=UnityEngine.Mathf.Max(maxCameraDelta,UnityEngine.Vector3.Distance(cam.transform.position,origin));
 if(phase==0&&p.IsPlaying&&director.time>=2.2){report.Add("introUI="+Ui());phase=1;UnityEngine.Time.timeScale=0;UnityEditor.EditorApplication.isPaused=true;return;}
 if(phase>=1&&!killed&&!p.IsPlaying){killed=true;killedAt=UnityEngine.Time.time;foreach(var e in UnityEngine.Object.FindObjectsByType<SB.Scripts.Enemy>(UnityEngine.FindObjectsSortMode.None)) if(e.isActiveAndEnabled&&!e.IsDead) e.GetCompo<SB.Core.EntityHealth>().ApplyDamage(1000000000f,e.transform.position);}
 if(phase==1&&p.IsVictoryPlaying&&LootTime()>=.16f){report.Add("lootUI="+Ui()+";crates="+p.VisualCrateCount);phase=2;UnityEngine.Time.timeScale=0;UnityEditor.EditorApplication.isPaused=true;return;}
 if(p.VictoryCompleted||clearCount>0)UnityEditor.EditorApplication.update-=watch;
};
UnityEditor.EditorApplication.update+=watch;
return new{configured=p.IsConfigured,playing=p.IsPlaying};


