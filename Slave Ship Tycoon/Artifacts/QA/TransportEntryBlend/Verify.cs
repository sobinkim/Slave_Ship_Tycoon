if(!UnityEditor.EditorApplication.isPlaying)throw new System.InvalidOperationException("Play mode required");
var flow=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.GameFlowManager>();
if(!flow.CanStartBossBattle)throw new System.InvalidOperationException("Boss unavailable");
var boss=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.Visual.BossBattlePresentation>();
var fade=UnityEngine.Object.FindFirstObjectByType<SB.UI.InGame.EntryFadeToolkit>();
var entry=UnityEngine.Object.FindFirstObjectByType<SB.UI.Shared.ScreenEntryTransition>();
var encounter=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.StageEncounterDirector>();
var feedback=UnityEngine.Object.FindFirstObjectByType<SB.UI.InGame.InGameFeedbackToolkit>();
var d=feedback.GetComponent<UnityEngine.UIElements.UIDocument>();
var overlay=UnityEngine.UIElements.UQueryExtensions.Q(d.rootVisualElement,"bossEntryFade");
var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
float Elapsed()=> (float)encounter.GetType().GetField("elapsed",flags).GetValue(encounter);
var report=new System.Collections.Generic.List<string>();
bool sold=false,killed=false,seenFade=false,seenEntry=false,seenArrival=false;
float soldAt=0f,fadeEnd=-1f,entryStart=-1f,entryEnd=-1f,arrivalStart=-1f;
int overlap=0,earlyMovement=0,battles=0,hiddenBlendFrames=0;
float minCoverAlpha=1f,alphaAtSwitch=-1f; bool partialCover=false,partialReveal=false;
System.Action<SB.Core.EventBus.SellChapterStartedEvent> onSell=e=>{sold=true;soldAt=UnityEngine.Time.realtimeSinceStartup;alphaAtSwitch=overlay.style.opacity.value;};
System.Action<SB.Core.EventBus.BattleStartEvent> onBattle=e=>{if(sold)battles++;};
SB.Core.EventBus.Bus<SB.Core.EventBus.SellChapterStartedEvent>.OnEvent+=onSell;
SB.Core.EventBus.Bus<SB.Core.EventBus.BattleStartEvent>.OnEvent+=onBattle;
System.IO.Directory.CreateDirectory("Artifacts/QA/TransportEntryBlend");
UnityEngine.Time.timeScale=1f;UnityEditor.EditorApplication.isPaused=false;
float started=UnityEngine.Time.realtimeSinceStartup;
UnityEditor.EditorApplication.CallbackFunction watch=null;
void Cleanup(){UnityEditor.EditorApplication.update-=watch;SB.Core.EventBus.Bus<SB.Core.EventBus.SellChapterStartedEvent>.OnEvent-=onSell;SB.Core.EventBus.Bus<SB.Core.EventBus.BattleStartEvent>.OnEvent-=onBattle;}
flow.StartBossBattle();
watch=()=>{
 if(!UnityEditor.EditorApplication.isPlaying||boss==null){Cleanup();return;}
 float now=UnityEngine.Time.realtimeSinceStartup;
 if(!killed && !boss.IsIntroductionPlaying && boss.CurrentBoss!=null){
  killed=true;
  foreach(var enemy in UnityEngine.Object.FindObjectsByType<SB.Scripts.Enemy>(UnityEngine.FindObjectsSortMode.None).Where(e=>!e.IsDead).ToArray())enemy.GetCompo<SB.Core.EntityHealth>()?.ApplyDamage(10000000f,enemy.transform.position);
 }
 if(killed && !sold && fade.IsPlaying){float alpha=overlay.style.opacity.value;minCoverAlpha=UnityEngine.Mathf.Min(minCoverAlpha,alpha);if(!partialCover && alpha>.15f && alpha<.85f){partialCover=true;UnityEngine.ScreenCapture.CaptureScreenshot("Artifacts/QA/TransportEntryBlend/00-fade-out.png");}}
 if(sold){
  float alpha=overlay.style.opacity.value;
  if(fade.IsPlaying && !partialReveal && alpha>.15f && alpha<.85f){partialReveal=true;UnityEngine.ScreenCapture.CaptureScreenshot("Artifacts/QA/TransportEntryBlend/01-fade-in.png");}
  float time=now-soldAt;
  if(fade.IsPlaying && !seenFade){seenFade=true;report.Add("fadeStart="+time);UnityEngine.ScreenCapture.CaptureScreenshot("Artifacts/QA/TransportEntryBlend/01-black.png");}
  if(seenFade && !fade.IsPlaying && fadeEnd<0f){fadeEnd=time;report.Add("fadeEnd="+time);}
  if(entry.IsPlaying && !seenEntry){seenEntry=true;entryStart=time;report.Add("entryStart="+time);UnityEngine.ScreenCapture.CaptureScreenshot("Artifacts/QA/TransportEntryBlend/02-entry.png");}
  if(seenEntry && !entry.IsPlaying && entryEnd<0f){entryEnd=time;report.Add("entryEnd="+time);}
  if(fade.IsPlaying && entry.IsPlaying){overlap++;if(overlay.resolvedStyle.display==UnityEngine.UIElements.DisplayStyle.None)hiddenBlendFrames++;}
  if(encounter.IsPlaying && Elapsed()>.001f){
   if(fade.IsPlaying||entry.IsPlaying)earlyMovement++;
   if(!seenArrival){seenArrival=true;arrivalStart=time;report.Add("arrivalStart="+time);}
   if(Elapsed()>.4f && Elapsed()<.48f)UnityEngine.ScreenCapture.CaptureScreenshot("Artifacts/QA/TransportEntryBlend/03-arrival.png");
  }
 }
 if((sold&&battles>0)||now-started>30f){
  report.Add("minCoverAlpha="+minCoverAlpha);report.Add("alphaAtChapterSwitch="+alphaAtSwitch);report.Add("partialFadeOutObserved="+partialCover);report.Add("partialFadeInObserved="+partialReveal);
  report.Add("transportStarted="+sold);report.Add("fadeEntryOverlapFrames="+overlap);report.Add("earlyArrivalFrames="+earlyMovement);report.Add("transportBattleStarts="+battles);
  report.Add("sequenceOrdered="+(seenFade&&seenEntry&&seenArrival&&entryStart<fadeEnd&&arrivalStart>=entryEnd));
  report.Add("hiddenBlendFrames="+hiddenBlendFrames);
  report.Add("fadeHidden="+(!fade.IsPlaying&&overlay.resolvedStyle.display==UnityEngine.UIElements.DisplayStyle.None));
  report.Add("timeScale="+UnityEngine.Time.timeScale);
  System.IO.File.WriteAllLines("Artifacts/QA/TransportEntryBlend/Result.txt",report);Cleanup();
 }
};
UnityEditor.EditorApplication.update+=watch;
return "Observing boss defeat, full fade, transport entry and encounter";
