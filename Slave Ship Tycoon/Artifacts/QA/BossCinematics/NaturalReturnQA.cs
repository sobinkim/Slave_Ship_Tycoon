if(!UnityEditor.EditorApplication.isPlaying) throw new System.InvalidOperationException("Play mode required");
var p=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.Visual.BossBattlePresentation>();var flow=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.GameFlowManager>();var cam=UnityEngine.Camera.main;var d=p.GetComponent<UnityEngine.Playables.PlayableDirector>();
var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;object F(string n)=>p.GetType().GetField(n,flags).GetValue(p);
System.IO.Directory.CreateDirectory("Artifacts/QA/BossCinematics/NaturalReturn");
var lines=new System.Collections.Generic.List<string>();var frames=new System.Collections.Generic.List<string>();int count=0,starts=0;float next=6.1f;var origin=cam.transform.position;float size=cam.orthographicSize;
System.Action<SB.Core.EventBus.BattleStartEvent> onStart=e=>starts++;SB.Core.EventBus.Bus<SB.Core.EventBus.BattleStartEvent>.OnEvent+=onStart;
UnityEngine.Time.timeScale=1f;UnityEditor.EditorApplication.isPaused=false;flow.StartBossBattle();
if(!p.IsIntroductionPlaying){SB.Core.EventBus.Bus<SB.Core.EventBus.BattleStartEvent>.OnEvent-=onStart;return "Introduction did not start";}
UnityEditor.EditorApplication.CallbackFunction w=null;w=()=>{
 if(!UnityEditor.EditorApplication.isPlaying||p==null){UnityEditor.EditorApplication.update-=w;SB.Core.EventBus.Bus<SB.Core.EventBus.BattleStartEvent>.OnEvent-=onStart;return;}
 float t=(float)d.time;
 if(p.IsIntroductionPlaying&&t>=next){var player=(UnityEngine.Transform)F("playerFleetRoot");string path="Artifacts/QA/BossCinematics/NaturalReturn/"+count.ToString("D3")+".png";UnityEngine.ScreenCapture.CaptureScreenshot(path);frames.Add(path);lines.Add("t="+t+";camera="+cam.transform.position+";player="+player.position+";wind="+p.IntroWindStrength);count++;next=t+.12f;}
 if(!p.IsIntroductionPlaying){lines.Add("battleStarts="+starts+";cameraRestored="+(UnityEngine.Vector3.Distance(origin,cam.transform.position)<.001f)+";sizeRestored="+(UnityEngine.Mathf.Abs(size-cam.orthographicSize)<.001f));System.IO.File.WriteAllLines("Artifacts/QA/BossCinematics/NaturalReturnResult.txt",lines);System.IO.File.WriteAllLines("Artifacts/QA/BossCinematics/NaturalReturnFrames.txt",frames);UnityEditor.EditorApplication.update-=w;SB.Core.EventBus.Bus<SB.Core.EventBus.BattleStartEvent>.OnEvent-=onStart;}
};UnityEditor.EditorApplication.update+=w;return "Recording return shot";
