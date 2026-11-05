if (UnityEditor.EditorApplication.isPlaying) throw new System.InvalidOperationException("Edit mode required");
var p = UnityEngine.Object.FindFirstObjectByType<SB.Scripts.Visual.BossBattlePresentation>();
if (p.gameObject.scene.isDirty) throw new System.InvalidOperationException("Scene has unsaved changes; inspect before saving");
var so = new UnityEditor.SerializedObject(p);
UnityEngine.AnimationCurve Smooth(float[] times, float[] values)
{
    var curve = new UnityEngine.AnimationCurve(times.Select((t,i)=>new UnityEngine.Keyframe(t,values[i])).ToArray());
    for(int i=0;i<curve.length;i++)
    {
        UnityEditor.AnimationUtility.SetKeyLeftTangentMode(curve,i,UnityEditor.AnimationUtility.TangentMode.ClampedAuto);
        UnityEditor.AnimationUtility.SetKeyRightTangentMode(curve,i,UnityEditor.AnimationUtility.TangentMode.ClampedAuto);
    }
    return curve;
}
so.FindProperty("bossFocusWeight").animationCurveValue = Smooth(new[]{0f,3f,4.3f,6.05f,7.15f,7.5f},new[]{0f,0f,1f,1f,0f,0f});
so.FindProperty("introBrakeStartsAt").floatValue = 6.9f;
so.FindProperty("introBrakeSeconds").floatValue = .5f;
so.FindProperty("introTravelStrength").animationCurveValue = Smooth(new[]{0f,4.6f,5f,6f,6.2f,7.5f},new[]{1f,1f,.444444f,.444444f,1f,1f});
so.ApplyModifiedProperties();
var clip = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.AnimationClip>("Assets/SB/Content/BossCinematics/Timeline/BossIntroductionPlayer.anim");
var binding = UnityEditor.EditorCurveBinding.FloatCurve("",typeof(UnityEngine.Transform),"m_LocalPosition.x");
var movement = UnityEditor.AnimationUtility.GetEditorCurve(clip,binding);
var prefix = movement.keys.Where(k=>k.time<=5f).ToList();
prefix.Add(new UnityEngine.Keyframe(6f,-2.4f,.8f,.8f));
prefix.Add(new UnityEngine.Keyframe(6.2f,-2.1f,2.2f,2.2f));
prefix.Add(new UnityEngine.Keyframe(6.9f,-.56f,2.2f,2.2f));
prefix.Add(new UnityEngine.Keyframe(7.4f,0f,0f,0f));
prefix.Add(new UnityEngine.Keyframe(7.5f,0f,0f,0f));
var keys=prefix.ToArray();
movement.keys=keys;
for(int i=0;i<movement.length;i++)
{
    UnityEditor.AnimationUtility.SetKeyLeftTangentMode(movement,i,UnityEditor.AnimationUtility.TangentMode.Free);
    UnityEditor.AnimationUtility.SetKeyRightTangentMode(movement,i,UnityEditor.AnimationUtility.TangentMode.Free);
    var key=movement.keys[i]; key.inTangent=keys[i].inTangent; key.outTangent=keys[i].outTangent; movement.MoveKey(i,key);
}
UnityEditor.AnimationUtility.SetEditorCurve(clip,binding,movement);
UnityEditor.AssetDatabase.SaveAssetIfDirty(clip);
var timeline = (UnityEngine.Timeline.TimelineAsset)so.FindProperty("introduction").objectReferenceValue;
timeline.fixedDuration = 7.5d;
foreach(var track in timeline.GetOutputTracks())
{
    foreach(var item in track.GetClips()) item.duration=7.5d;
    UnityEditor.EditorUtility.SetDirty(track);
    UnityEditor.AssetDatabase.SaveAssetIfDirty(track);
}
UnityEditor.EditorUtility.SetDirty(timeline);
UnityEditor.AssetDatabase.SaveAssetIfDirty(timeline);
UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(p.gameObject.scene);
UnityEditor.SceneManagement.EditorSceneManager.SaveScene(p.gameObject.scene);
return new {duration=timeline.duration,scene=p.gameObject.scene.path,keys=movement.keys.Select(k=>new{k.time,k.value,k.inTangent,k.outTangent}).ToArray()};
