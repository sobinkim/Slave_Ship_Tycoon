var p=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.Visual.BossBattlePresentation>();var flow=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.GameFlowManager>();var wind=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.Bounty.PursuitRushWindEffect>();var cam=UnityEngine.Camera.main;
var origin=cam.transform.position;float size=cam.orthographicSize;bool cancelled=false,visible=false;double ended=0;
UnityEngine.Time.timeScale=1;UnityEditor.EditorApplication.isPaused=false;flow.StartBossBattle();
UnityEditor.EditorApplication.CallbackFunction watch=null;watch=()=>{
 if(!UnityEditor.EditorApplication.isPlaying||p==null){UnityEditor.EditorApplication.update-=watch;return;}
 if(!cancelled&&p.GetComponent<UnityEngine.Playables.PlayableDirector>().time>=2){visible=wind.VisibleStreakCount>0;p.Cancel();cancelled=true;ended=UnityEditor.EditorApplication.timeSinceStartup;}
 if(cancelled&&UnityEditor.EditorApplication.timeSinceStartup-ended>.15){UnityEditor.EditorApplication.update-=watch;System.IO.File.WriteAllText("Artifacts/QA/BossCinematics/OpeningWindCancelResult.txt","windWasVisible="+visible+";windCleared="+(wind.Strength==0&&wind.VisibleStreakCount==0)+";cameraRestored="+(UnityEngine.Vector3.Distance(cam.transform.position,origin)<.0001f)+";sizeRestored="+(cam.orthographicSize==size)+";introStopped="+(!p.IsPlaying));flow.StartStage();}
};UnityEditor.EditorApplication.update+=watch;return p.IsPlaying;
