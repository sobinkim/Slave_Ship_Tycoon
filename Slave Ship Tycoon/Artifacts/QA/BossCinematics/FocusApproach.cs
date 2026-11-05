if(UnityEditor.EditorApplication.isPlaying) throw new System.InvalidOperationException("Edit mode required");
var p=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.Visual.BossBattlePresentation>();
var pursuit=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.Bounty.BountyPursuitIntro>(UnityEngine.FindObjectsInactive.Include);
var source=new UnityEditor.SerializedObject(pursuit);var data=new UnityEditor.SerializedObject(p);
data.FindProperty("gameplayCamera").objectReferenceValue=source.FindProperty("gameplayCamera").objectReferenceValue;
data.FindProperty("introBrakeStartsAt").floatValue=2.6f;data.FindProperty("introBrakeSeconds").floatValue=1.1f;
data.FindProperty("scatterSeconds").floatValue=.95f;data.FindProperty("crateStaggerSeconds").floatValue=.035f;
data.FindProperty("lootHoldSeconds").floatValue=.6f;data.FindProperty("wreckSinkSeconds").floatValue=1.4f;
data.ApplyModifiedProperties();
var timeline=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Timeline.TimelineAsset>("Assets/SB/Content/BossCinematics/Timeline/BossIntroduction.playable");
timeline.fixedDuration=4d;
void Curve(string name,float[] times,float[] values){
 var clip=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.AnimationClip>("Assets/SB/Content/BossCinematics/Timeline/"+name+".anim");
 var curve=new UnityEngine.AnimationCurve(times.Select((time,i)=>new UnityEngine.Keyframe(time,values[i])).ToArray());
 for(int i=0;i<curve.length;i++){UnityEditor.AnimationUtility.SetKeyLeftTangentMode(curve,i,UnityEditor.AnimationUtility.TangentMode.ClampedAuto);UnityEditor.AnimationUtility.SetKeyRightTangentMode(curve,i,UnityEditor.AnimationUtility.TangentMode.ClampedAuto);}
 UnityEditor.AnimationUtility.SetEditorCurve(clip,UnityEditor.EditorCurveBinding.FloatCurve("",typeof(UnityEngine.Transform),"m_LocalPosition.x"),curve);
 foreach(string axis in new[]{"y","z"})UnityEditor.AnimationUtility.SetEditorCurve(clip,UnityEditor.EditorCurveBinding.FloatCurve("",typeof(UnityEngine.Transform),"m_LocalPosition."+axis),UnityEngine.AnimationCurve.Constant(0,4,0));
 UnityEditor.AssetDatabase.SaveAssetIfDirty(clip);
}
Curve("BossIntroductionEnemy",new[]{0f,4f},new[]{0f,0f});
Curve("BossIntroductionPlayer",new[]{0f,.85f,1.25f,2.25f,3.45f,3.7f,4f},new[]{-7f,-7f,-6.4f,-2.6f,-.08f,0f,0f});
foreach(var track in timeline.GetOutputTracks()) {foreach(var clip in track.GetClips())clip.duration=4d;UnityEditor.EditorUtility.SetDirty(track);}
UnityEditor.EditorUtility.SetDirty(timeline);UnityEditor.AssetDatabase.SaveAssetIfDirty(timeline);
foreach(string file in new[]{"BossHullBurst.prefab","BossArrivalWash.prefab"})UnityEditor.AssetDatabase.DeleteAsset("Assets/SB/Content/BossCinematics/Effects/"+file);
UnityEditor.EditorUtility.SetDirty(p);UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(p.gameObject.scene);UnityEditor.SceneManagement.EditorSceneManager.SaveScene(p.gameObject.scene);
return new {configured=p.IsConfigured,duration=timeline.duration};
