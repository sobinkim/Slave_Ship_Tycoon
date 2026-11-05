var flow=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.GameFlowManager>();
var feedback=UnityEngine.Object.FindFirstObjectByType<SB.UI.InGame.InGameFeedbackToolkit>();
var fade=UnityEngine.Object.FindFirstObjectByType<SB.UI.InGame.EntryFadeToolkit>();
var entry=UnityEngine.Object.FindFirstObjectByType<SB.UI.Shared.ScreenEntryTransition>();
var encounter=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.StageEncounterDirector>();
var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
int departureResets=0,overlap=0,earlyMovement=0; bool resumed=false,seenEntry=false;
float start=UnityEngine.Time.realtimeSinceStartup;
System.Action<SB.Core.EventBus.SellChapterStartedEvent> onSell=e=>departureResets++;
SB.Core.EventBus.Bus<SB.Core.EventBus.SellChapterStartedEvent>.OnEvent+=onSell;
if(!flow.ReturnToFarming()) throw new System.Exception("Cannot suspend transport");
UnityEditor.EditorApplication.CallbackFunction watch=null;
void Cleanup(){UnityEditor.EditorApplication.update-=watch;SB.Core.EventBus.Bus<SB.Core.EventBus.SellChapterStartedEvent>.OnEvent-=onSell;}
watch=()=>{
 if(!UnityEditor.EditorApplication.isPlaying){Cleanup();return;}
 float t=UnityEngine.Time.realtimeSinceStartup-start;
 if(!resumed && t>2.5f && !feedback.IsEntryPresentationPlaying){resumed=flow.ResumeTransport();}
 if(resumed){
  if(entry.IsPlaying)seenEntry=true;
  if(entry.IsPlaying && fade.CanBlendEntry)overlap++;
  if(feedback.IsEntryPresentationPlaying && encounter.IsPlaying && (float)encounter.GetType().GetField("elapsed",flags).GetValue(encounter)>.001f)earlyMovement++;
 }
 if((resumed && seenEntry && !feedback.IsEntryPresentationPlaying)||t>12f){
  System.IO.File.WriteAllText("Artifacts/QA/TransportEntryBlend/ResumeResult.txt",$"resumed={resumed}\nentryPlayed={seenEntry}\nblendFrames={overlap}\nearlyMovement={earlyMovement}\ndepartureResets={departureResets}\ntimeScale={UnityEngine.Time.timeScale}");Cleanup();
 }
};
UnityEditor.EditorApplication.update+=watch;
return "Observing actual suspend and resume";
