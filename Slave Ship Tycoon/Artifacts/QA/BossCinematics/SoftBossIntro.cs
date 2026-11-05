if(UnityEditor.EditorApplication.isPlaying) throw new System.InvalidOperationException("Edit mode required");
var p=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.Visual.BossBattlePresentation>();
var so=new UnityEditor.SerializedObject(p);
UnityEngine.AnimationCurve Curve(float[] times,float[] values){var c=new UnityEngine.AnimationCurve(times.Select((time,i)=>new UnityEngine.Keyframe(time,values[i])).ToArray());for(int i=0;i<c.length;i++){UnityEditor.AnimationUtility.SetKeyLeftTangentMode(c,i,UnityEditor.AnimationUtility.TangentMode.ClampedAuto);UnityEditor.AnimationUtility.SetKeyRightTangentMode(c,i,UnityEditor.AnimationUtility.TangentMode.ClampedAuto);}return c;}
so.FindProperty("bossFocusWeight").animationCurveValue=Curve(new[]{0f,.35f,1.45f,2.35f,3.35f,5.8f},new[]{0f,0f,1f,1f,0f,0f});
so.FindProperty("playerFocusWeight").animationCurveValue=Curve(new[]{0f,.35f,1.45f,2.35f,3.35f,4.7f,5.65f,5.8f},new[]{1f,1f,0f,0f,1f,1f,0f,0f});
so.FindProperty("bossFocusDrift").animationCurveValue=Curve(new[]{0f,1.9f,2.35f,3.35f,5.8f},new[]{0f,0f,.08f,0f,0f});
so.FindProperty("enemyArrivalStrength").animationCurveValue=Curve(new[]{0f,.35f,.8f,1.3f,1.95f,5.8f},new[]{0f,0f,1f,1f,0f,0f});
so.FindProperty("playerFocusOffsetX").floatValue=0f;
so.FindProperty("approachStartsAt").floatValue=3.65f;so.FindProperty("approachAccelerationSeconds").floatValue=.65f;
so.FindProperty("introBrakeStartsAt").floatValue=4.85f;so.FindProperty("introBrakeSeconds").floatValue=.8f;so.ApplyModifiedProperties();
var timeline=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Timeline.TimelineAsset>("Assets/SB/Content/BossCinematics/Timeline/BossIntroduction.playable");timeline.fixedDuration=5.8d;
void Animate(string name,float[] times,float[] values){var clip=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.AnimationClip>("Assets/SB/Content/BossCinematics/Timeline/"+name+".anim");UnityEditor.AnimationUtility.SetEditorCurve(clip,UnityEditor.EditorCurveBinding.FloatCurve("",typeof(UnityEngine.Transform),"m_LocalPosition.x"),Curve(times,values));foreach(string axis in new[]{"y","z"})UnityEditor.AnimationUtility.SetEditorCurve(clip,UnityEditor.EditorCurveBinding.FloatCurve("",typeof(UnityEngine.Transform),"m_LocalPosition."+axis),UnityEngine.AnimationCurve.Constant(0,5.8f,0));UnityEditor.AssetDatabase.SaveAssetIfDirty(clip);}
Animate("BossIntroductionEnemy",new[]{0f,.35f,1.9f,5.8f},new[]{6f,6f,0f,0f});
Animate("BossIntroductionPlayer",new[]{0f,3.65f,5.65f,5.8f},new[]{-4f,-4f,0f,0f});
foreach(var track in timeline.GetOutputTracks()){foreach(var clip in track.GetClips())clip.duration=5.8d;UnityEditor.EditorUtility.SetDirty(track);}
UnityEditor.EditorUtility.SetDirty(timeline);UnityEditor.AssetDatabase.SaveAssetIfDirty(timeline);UnityEditor.EditorUtility.SetDirty(p);UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(p.gameObject.scene);UnityEditor.SceneManagement.EditorSceneManager.SaveScene(p.gameObject.scene);
return new{configured=p.IsConfigured,duration=timeline.duration};
