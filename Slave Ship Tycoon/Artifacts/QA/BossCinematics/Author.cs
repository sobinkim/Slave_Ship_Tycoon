if (UnityEditor.EditorApplication.isPlaying) throw new System.InvalidOperationException("Edit mode required");
var scene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
T One<T>() where T : UnityEngine.Component => UnityEngine.Object.FindObjectsByType<T>(UnityEngine.FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None).Single(x => x.gameObject.scene == scene);
UnityEngine.Object Ref(UnityEngine.Object o, string name) => new UnityEditor.SerializedObject(o).FindProperty(name).objectReferenceValue;
void Set(UnityEngine.Object o, string name, UnityEngine.Object value) { var so = new UnityEditor.SerializedObject(o); var p = so.FindProperty(name); if(p == null) throw new System.Exception(name); p.objectReferenceValue = value; so.ApplyModifiedProperties(); }
string folder = "Assets/SB/Content/BossCinematics/Timeline";
System.IO.Directory.CreateDirectory(folder);
UnityEditor.AssetDatabase.Refresh();
var rig = scene.GetRootGameObjects().SingleOrDefault(x => x.name == "BossBattleCinematics");
if (rig == null) { rig = new UnityEngine.GameObject("BossBattleCinematics"); UnityEditor.Undo.RegisterCreatedObjectUndo(rig,"Create boss cinematics"); }
var presentation = rig.GetComponent<SB.Scripts.Visual.BossBattlePresentation>(); if (presentation == null) presentation = rig.AddComponent<SB.Scripts.Visual.BossBattlePresentation>();
var director = rig.GetComponent<UnityEngine.Playables.PlayableDirector>(); if (director == null) director = rig.AddComponent<UnityEngine.Playables.PlayableDirector>();
UnityEngine.Transform Child(string name) { var t = rig.transform.Find(name); if(t == null) { t = new UnityEngine.GameObject(name).transform; t.SetParent(rig.transform,false); } return t; }
var enemy = Child("EnemyOffset"); var player = Child("PlayerOffset"); var camera = Child("CameraFocus");
foreach(var t in new[]{enemy,player,camera}) if(t.GetComponent<UnityEngine.Animator>() == null) t.gameObject.AddComponent<UnityEngine.Animator>();
UnityEngine.Timeline.TimelineAsset Timeline(string name, float seconds, float[] enemyTimes, float[] enemyValues, float[] playerTimes, float[] playerValues, float[] cameraTimes, float[] cameraValues) {
 var path = folder + "/" + name + ".playable";
 var timeline = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Timeline.TimelineAsset>(path);
 if(timeline == null) {
 timeline = UnityEngine.ScriptableObject.CreateInstance<UnityEngine.Timeline.TimelineAsset>(); timeline.name = name; timeline.editorSettings.frameRate=60; timeline.durationMode=UnityEngine.Timeline.TimelineAsset.DurationMode.FixedLength; timeline.fixedDuration=seconds; UnityEditor.AssetDatabase.CreateAsset(timeline,path); }
 void Track(string label, UnityEngine.Transform proxy, float[] times, float[] values) {
  if (timeline.GetOutputTracks().Any(x => x.name == label)) return;
  var clip = new UnityEngine.AnimationClip {name=name+label,frameRate=60,wrapMode=UnityEngine.WrapMode.Once};
  var keys = new UnityEngine.Keyframe[times.Length]; for(int i=0;i<times.Length;i++) keys[i]=new UnityEngine.Keyframe(times[i],values[i]);
  var curve = new UnityEngine.AnimationCurve(keys);
  for(int i=0;i<keys.Length;i++) {UnityEditor.AnimationUtility.SetKeyLeftTangentMode(curve,i,UnityEditor.AnimationUtility.TangentMode.ClampedAuto); UnityEditor.AnimationUtility.SetKeyRightTangentMode(curve,i,UnityEditor.AnimationUtility.TangentMode.ClampedAuto);}
  UnityEditor.AnimationUtility.SetEditorCurve(clip,UnityEditor.EditorCurveBinding.FloatCurve("",typeof(UnityEngine.Transform),"m_LocalPosition.x"),curve);
  foreach(string axis in new[]{"y","z"}) UnityEditor.AnimationUtility.SetEditorCurve(clip,UnityEditor.EditorCurveBinding.FloatCurve("",typeof(UnityEngine.Transform),"m_LocalPosition."+axis),UnityEngine.AnimationCurve.Constant(0,seconds,0));
  UnityEditor.AssetDatabase.CreateAsset(clip,folder+"/"+clip.name+".anim");
  var track=timeline.CreateTrack<UnityEngine.Timeline.AnimationTrack>(null,label); track.trackOffset=UnityEngine.Timeline.TrackOffset.ApplyTransformOffsets; track.matchTargetFields=(UnityEngine.Timeline.MatchTargetFields)0;
  var tc=track.CreateClip<UnityEngine.Timeline.AnimationPlayableAsset>(); tc.duration=seconds; tc.displayName=clip.name;
  var asset=(UnityEngine.Timeline.AnimationPlayableAsset)tc.asset; asset.clip=clip; asset.removeStartOffset=false; asset.applyFootIK=false; asset.loop=UnityEngine.Timeline.AnimationPlayableAsset.LoopMode.Off; asset.matchTargetFields=(UnityEngine.Timeline.MatchTargetFields)0;
  director.SetGenericBinding(track,proxy.GetComponent<UnityEngine.Animator>()); UnityEditor.EditorUtility.SetDirty(track); UnityEditor.EditorUtility.SetDirty(asset);
 }
 Track("Enemy",enemy,enemyTimes,enemyValues); Track("Player",player,playerTimes,playerValues); Track("Camera",camera,cameraTimes,cameraValues);
 UnityEditor.EditorUtility.SetDirty(timeline); return timeline;
}
var intro=Timeline("BossIntroduction",3.6f,new[]{0f,.8f,2f,3.6f},new[]{4.5f,1.8f,0f,0f},new[]{0f,.5f,2.8f,3.6f},new[]{-2.5f,-2.5f,0f,0f},new[]{0f,.4f,1.15f,3.3f,3.6f},new[]{.65f,1f,1f,0f,0f});
var victory=Timeline("BossLootRecovery",3.3f,new[]{0f,3.3f},new[]{0f,0f},new[]{0f,3.3f},new[]{0f,0f},new[]{0f,.45f,1.45f,2.8f,3.3f},new[]{0f,1f,1f,0f,0f});
foreach(var tl in new[]{intro,victory}) foreach(var track in tl.GetOutputTracks()) director.SetGenericBinding(track,(track.name=="Enemy"?enemy:track.name=="Player"?player:camera).GetComponent<UnityEngine.Animator>());
var pursuit=One<SB.Scripts.Bounty.BountyPursuitIntro>(); var encounter=One<SB.Scripts.StageEncounterDirector>(); var feedback=One<SB.UI.InGame.InGameFeedbackToolkit>();
Set(presentation,"director",director); Set(presentation,"introduction",intro); Set(presentation,"victory",victory);
Set(presentation,"enemyOffsetProxy",enemy); Set(presentation,"playerOffsetProxy",player); Set(presentation,"cameraOffsetProxy",camera);
foreach(string field in new[]{"playerFleetRoot","enemyFleetRoot","gameplayCamera"}) Set(presentation,field,Ref(pursuit,field));
Set(presentation,"enemyFleetDestination",Ref(encounter,"enemyFleetRootDestination")); Set(presentation,"parallaxLayers",Ref(encounter,"parallaxLayers"));
Set(presentation,"cinematicDocument",Ref(feedback,"document")); Set(presentation,"uiVisibility",One<SB.UI.Shared.ScreenEntryTransition>());
Set(presentation,"cratePrefab",UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>("Assets/SB/Prefabs/Cargo/TransportCargoCrate.prefab").GetComponent<UnityEngine.SpriteRenderer>()); Set(presentation,"lootRoot",Child("LootPresentation"));
Set(One<SB.Scripts.StageSpawnManager>(),"bossPresentation",presentation); Set(One<SB.Scripts.GameFlowManager>(),"bossPresentation",presentation); Set(feedback,"bossPresentation",presentation);
director.playOnAwake=false; director.playableAsset=intro; director.extrapolationMode=UnityEngine.Playables.DirectorWrapMode.Hold;
UnityEditor.EditorUtility.SetDirty(director); UnityEditor.AssetDatabase.SaveAssets(); UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene); UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
return new {configured=presentation.IsConfigured,introSeconds=intro.duration,victorySeconds=victory.duration,scene=scene.path,pipeline=UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline?.GetType().FullName};


