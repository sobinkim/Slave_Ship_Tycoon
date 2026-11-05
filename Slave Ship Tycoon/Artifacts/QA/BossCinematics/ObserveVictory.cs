var p=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.Visual.BossBattlePresentation>();
var flow=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.GameFlowManager>();
var d=p.GetComponent<UnityEngine.Playables.PlayableDirector>();
UnityEditor.EditorApplication.isPaused=false; UnityEngine.Time.timeScale=1;
flow.StartStage();
UnityEditor.EditorApplication.CallbackFunction watch=null;
bool killed=false;
watch=()=>{
 if(!UnityEditor.EditorApplication.isPlaying){UnityEditor.EditorApplication.update-=watch;return;}
 if(!killed && !p.IsPlaying) {killed=true; foreach(var e in UnityEngine.Object.FindObjectsByType<SB.Scripts.Enemy>(UnityEngine.FindObjectsSortMode.None)) if(e.isActiveAndEnabled && !e.IsDead) e.GetCompo<SB.Core.EntityHealth>().ApplyDamage(1000000000f,e.transform.position);}
 if(killed && p.IsVictoryPlaying && d.time>=.7){UnityEditor.EditorApplication.update-=watch;UnityEngine.Time.timeScale=0;UnityEditor.EditorApplication.isPaused=true;}
};
flow.StartBossBattle(); UnityEditor.EditorApplication.update+=watch;
return "Boss start -> await combat -> kill -> pause at loot scatter";
