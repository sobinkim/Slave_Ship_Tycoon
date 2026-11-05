var p=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.Visual.BossBattlePresentation>();var flow=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.GameFlowManager>();var d=p.GetComponent<UnityEngine.Playables.PlayableDirector>();
var doc=UnityEngine.Object.FindObjectsByType<UnityEngine.UIElements.UIDocument>(UnityEngine.FindObjectsSortMode.None).Single(x=>x.name=="InGameScreen");
var hud=UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.VisualElement>(doc.rootVisualElement,"bossHealthHud");var fill=UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.VisualElement>(doc.rootVisualElement,"bossHealthFill");
int phase=0;float hitAt=0;var report=new System.Collections.Generic.List<string>();SB.Scripts.Enemy boss=null;SB.Core.EntityHealth health=null;
UnityEngine.Time.timeScale=1;UnityEditor.EditorApplication.isPaused=false;flow.StartBossBattle();
UnityEditor.EditorApplication.CallbackFunction watch=null;watch=()=>{
 if(!UnityEditor.EditorApplication.isPlaying||p==null){UnityEditor.EditorApplication.update-=watch;return;}
 if(phase==0&&d.time>=4.7){boss=p.CurrentBoss;health=boss.GetCompo<SB.Core.EntityHealth>();health.ApplyDamage(health.MaxHealth*.25f,boss.transform.position);hitAt=UnityEngine.Time.time;phase=1;}
 if(phase==1&&UnityEngine.Time.time-hitAt>.22f){
  var f=new UnityEditor.SerializedObject(boss.GetComponent<SB.Scripts.ShipHullFeedback>());var local=(UnityEngine.GameObject)f.FindProperty("healthBar").objectReferenceValue;
  report.Add("scale="+boss.transform.localScale+";slot="+boss.myShipData.SpawnSlot+";hud="+hud.resolvedStyle.display+";healthRatio="+health.NormalizedHealth+";fillPercent="+fill.style.width.value.value+";localBarHidden="+(!local.activeInHierarchy)+";hudBounds="+hud.worldBound+";fillContained="+(fill.worldBound.xMax<=fill.parent.worldBound.xMax+.1f));
  phase=2;UnityEngine.Time.timeScale=0;UnityEditor.EditorApplication.isPaused=true;return;
 }
 if(phase==2&&!UnityEditor.EditorApplication.isPaused&&UnityEngine.Time.timeScale>0){health.ApplyDamage(health.MaxHealth*100,boss.transform.position);hitAt=UnityEngine.Time.time;phase=3;}
 if(phase==3&&UnityEngine.Time.time-hitAt>.3f){report.Add("hudHiddenOnDeath="+(hud.resolvedStyle.display==UnityEngine.UIElements.DisplayStyle.None));p.Cancel();report.Add("hudHiddenOnCancel="+(hud.style.display.value==UnityEngine.UIElements.DisplayStyle.None));System.IO.File.WriteAllLines("Artifacts/QA/BossCinematics/BossHealthResult.txt",report);UnityEditor.EditorApplication.update-=watch;flow.StartStage();}
};UnityEditor.EditorApplication.update+=watch;return true;
