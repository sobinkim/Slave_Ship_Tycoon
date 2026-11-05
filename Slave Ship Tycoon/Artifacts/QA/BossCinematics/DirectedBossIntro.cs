if(UnityEditor.EditorApplication.isPlaying) throw new System.InvalidOperationException("Edit mode required");
var p=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.Visual.BossBattlePresentation>();
var so=new UnityEditor.SerializedObject(p);
UnityEngine.AnimationCurve Curve(float[] times,float[] values){var c=new UnityEngine.AnimationCurve(times.Select((time,i)=>new UnityEngine.Keyframe(time,values[i])).ToArray());for(int i=0;i<c.length;i++){UnityEditor.AnimationUtility.SetKeyLeftTangentMode(c,i,UnityEditor.AnimationUtility.TangentMode.ClampedAuto);UnityEditor.AnimationUtility.SetKeyRightTangentMode(c,i,UnityEditor.AnimationUtility.TangentMode.ClampedAuto);}return c;}
so.FindProperty("bossFocusWeight").animationCurveValue=Curve(new[]{0f,1.65f,2.15f,3.95f,4.05f,7.6f},new[]{0f,0f,1f,1f,0f,0f});
so.FindProperty("playerFocusWeight").animationCurveValue=Curve(new[]{0f,3.15f,3.95f,5.5f,7.35f,7.6f},new[]{0f,0f,1f,1f,0f,0f});
so.FindProperty("bossFocusDrift").animationCurveValue=Curve(new[]{0f,2.15f,3.15f,3.95f,4.05f,7.6f},new[]{0f,0f,.12f,.12f,0f,0f});
so.FindProperty("enemyArrivalStrength").animationCurveValue=Curve(new[]{0f,1.2f,1.85f,7.6f},new[]{1f,1f,0f,0f});
so.FindProperty("playerFocusOffsetX").floatValue=0f;
so.FindProperty("approachStartsAt").floatValue=4.5f;so.FindProperty("approachAccelerationSeconds").floatValue=.55f;
so.FindProperty("introBrakeStartsAt").floatValue=6.5f;so.FindProperty("introBrakeSeconds").floatValue=.85f;so.ApplyModifiedProperties();
var timeline=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Timeline.TimelineAsset>("Assets/SB/Content/BossCinematics/Timeline/BossIntroduction.playable");timeline.fixedDuration=7.6d;
void Animate(string name,float[] times,float[] values){var clip=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.AnimationClip>("Assets/SB/Content/BossCinematics/Timeline/"+name+".anim");UnityEditor.AnimationUtility.SetEditorCurve(clip,UnityEditor.EditorCurveBinding.FloatCurve("",typeof(UnityEngine.Transform),"m_LocalPosition.x"),Curve(times,values));foreach(string axis in new[]{"y","z"})UnityEditor.AnimationUtility.SetEditorCurve(clip,UnityEditor.EditorCurveBinding.FloatCurve("",typeof(UnityEngine.Transform),"m_LocalPosition."+axis),UnityEngine.AnimationCurve.Constant(0,7.6f,0));UnityEditor.AssetDatabase.SaveAssetIfDirty(clip);}
Animate("BossIntroductionEnemy",new[]{0f,.2f,1.25f,1.65f,7.6f},new[]{6f,5.8f,.55f,0f,0f});
Animate("BossIntroductionPlayer",new[]{0f,4.5f,4.95f,5.85f,6.9f,7.25f,7.6f},new[]{-4f,-4f,-3.65f,-1.65f,-.15f,0f,0f});
foreach(var track in timeline.GetOutputTracks()){foreach(var clip in track.GetClips())clip.duration=7.6d;UnityEditor.EditorUtility.SetDirty(track);}
UnityEditor.EditorUtility.SetDirty(timeline);UnityEditor.AssetDatabase.SaveAssetIfDirty(timeline);UnityEditor.EditorUtility.SetDirty(p);UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(p.gameObject.scene);UnityEditor.SceneManagement.EditorSceneManager.SaveScene(p.gameObject.scene);
return new{configured=p.IsConfigured,duration=timeline.duration};
