if(UnityEditor.EditorApplication.isPlaying) throw new System.InvalidOperationException("Edit mode required");
var p=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.Visual.BossBattlePresentation>();
var so=new UnityEditor.SerializedObject(p);
UnityEngine.AnimationCurve Curve(float[] times,float[] values){var c=new UnityEngine.AnimationCurve(times.Select((time,i)=>new UnityEngine.Keyframe(time,values[i])).ToArray());for(int i=0;i<c.length;i++){UnityEditor.AnimationUtility.SetKeyLeftTangentMode(c,i,UnityEditor.AnimationUtility.TangentMode.ClampedAuto);UnityEditor.AnimationUtility.SetKeyRightTangentMode(c,i,UnityEditor.AnimationUtility.TangentMode.ClampedAuto);}return c;}
so.FindProperty("bossFocusWeight").animationCurveValue=Curve(new[]{0f,.35f,1.45f,3.45f,4.45f,6.9f},new[]{0f,0f,1f,1f,0f,0f});
so.FindProperty("playerFocusWeight").animationCurveValue=Curve(new[]{0f,.35f,1.45f,3.45f,4.45f,5.8f,6.75f,6.9f},new[]{1f,1f,0f,0f,1f,1f,0f,0f});
so.FindProperty("bossFocusDrift").animationCurveValue=Curve(new[]{0f,1.9f,3.45f,4.45f,6.9f},new[]{0f,0f,.08f,0f,0f});
so.FindProperty("enemyArrivalStrength").animationCurveValue=Curve(new[]{0f,.35f,.8f,1.3f,1.95f,6.9f},new[]{0f,0f,1f,1f,0f,0f});
so.FindProperty("playerFocusOffsetX").floatValue=0f;
so.FindProperty("approachStartsAt").floatValue=4.75f;so.FindProperty("approachAccelerationSeconds").floatValue=.65f;
so.FindProperty("introBrakeStartsAt").floatValue=5.95f;so.FindProperty("introBrakeSeconds").floatValue=.8f;so.FindProperty("threatStartsAt").floatValue=2.15f;so.FindProperty("threatPoseSeconds").floatValue=.65f;so.FindProperty("threatMuzzleDelay").floatValue=.17f;so.FindProperty("bossCloseupScale").animationCurveValue=Curve(new[]{0f,1.65f,2.2f,3.05f,3.65f,6.9f},new[]{1f,1f,.72f,.72f,1f,1f});so.FindProperty("threatCameraRecoil").animationCurveValue=Curve(new[]{0f,2.32f,2.35f,2.43f,2.55f,2.68f,6.9f},new[]{0f,0f,.055f,-.02f,.008f,0f,0f});so.ApplyModifiedProperties();
var timeline=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Timeline.TimelineAsset>("Assets/SB/Content/BossCinematics/Timeline/BossIntroduction.playable");timeline.fixedDuration=6.9d;
void Animate(string name,float[] times,float[] values){var clip=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.AnimationClip>("Assets/SB/Content/BossCinematics/Timeline/"+name+".anim");UnityEditor.AnimationUtility.SetEditorCurve(clip,UnityEditor.EditorCurveBinding.FloatCurve("",typeof(UnityEngine.Transform),"m_LocalPosition.x"),Curve(times,values));foreach(string axis in new[]{"y","z"})UnityEditor.AnimationUtility.SetEditorCurve(clip,UnityEditor.EditorCurveBinding.FloatCurve("",typeof(UnityEngine.Transform),"m_LocalPosition."+axis),UnityEngine.AnimationCurve.Constant(0,6.9f,0));UnityEditor.AssetDatabase.SaveAssetIfDirty(clip);}
Animate("BossIntroductionEnemy",new[]{0f,.35f,1.9f,6.9f},new[]{6f,6f,0f,0f});
Animate("BossIntroductionPlayer",new[]{0f,4.75f,6.75f,6.9f},new[]{-4f,-4f,0f,0f});
foreach(var track in timeline.GetOutputTracks()){foreach(var clip in track.GetClips())clip.duration=6.9d;UnityEditor.EditorUtility.SetDirty(track);}
UnityEditor.EditorUtility.SetDirty(timeline);UnityEditor.AssetDatabase.SaveAssetIfDirty(timeline);UnityEditor.EditorUtility.SetDirty(p);UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(p.gameObject.scene);UnityEditor.SceneManagement.EditorSceneManager.SaveScene(p.gameObject.scene);
return new{configured=p.IsConfigured,duration=timeline.duration};

