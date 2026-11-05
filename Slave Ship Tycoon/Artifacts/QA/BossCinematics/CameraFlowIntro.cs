if(UnityEditor.EditorApplication.isPlaying) throw new System.InvalidOperationException("Edit mode required");
var p=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.Visual.BossBattlePresentation>();
var so=new UnityEditor.SerializedObject(p);
UnityEngine.AnimationCurve Curve(float[] times,float[] values){var c=new UnityEngine.AnimationCurve(times.Select((time,i)=>new UnityEngine.Keyframe(time,values[i])).ToArray());for(int i=0;i<c.length;i++){UnityEditor.AnimationUtility.SetKeyLeftTangentMode(c,i,UnityEditor.AnimationUtility.TangentMode.ClampedAuto);UnityEditor.AnimationUtility.SetKeyRightTangentMode(c,i,UnityEditor.AnimationUtility.TangentMode.ClampedAuto);}return c;}
so.FindProperty("bossFocusDrift").animationCurveValue=Curve(new[]{0f,1f,1.65f,2.3f,3.05f,3.65f,4.45f,6.9f},new[]{0f,.8f,.55f,.1f,-.4f,-.75f,0f,0f});
so.FindProperty("bossFocusLift").animationCurveValue=Curve(new[]{0f,1.2f,1.9f,2.5f,3.1f,3.7f,4.3f,6.9f},new[]{0f,-.1f,-.18f,-.04f,.1f,.06f,0f,0f});
so.FindProperty("cameraFollowSmoothSeconds").floatValue=.14f;
so.FindProperty("bossCloseupScale").animationCurveValue=Curve(new[]{0f,1f,1.65f,2.15f,2.5f,3.05f,3.7f,4.25f,6.9f},new[]{1f,1f,.82f,.7f,.64f,.68f,.9f,1f,1f});
so.FindProperty("threatCameraRecoil").animationCurveValue=Curve(new[]{0f,2.32f,2.35f,2.43f,2.55f,2.68f,6.9f},new[]{0f,0f,.09f,-.035f,.012f,0f,0f});
so.FindProperty("playerFocusWeight").animationCurveValue=Curve(new[]{0f,.35f,1.45f,3.45f,4.45f,5.6f,6.65f,6.9f},new[]{1f,1f,0f,0f,1f,1f,0f,0f});
so.FindProperty("approachStartsAt").floatValue=4.55f;
so.FindProperty("introBrakeStartsAt").floatValue=5.8f;
so.FindProperty("introBrakeSeconds").floatValue=.85f;
so.ApplyModifiedProperties();
var clip=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.AnimationClip>("Assets/SB/Content/BossCinematics/Timeline/BossIntroductionPlayer.anim");
UnityEditor.AnimationUtility.SetEditorCurve(clip,UnityEditor.EditorCurveBinding.FloatCurve("",typeof(UnityEngine.Transform),"m_LocalPosition.x"),Curve(new[]{0f,4.55f,6.65f,6.9f},new[]{-4f,-4f,0f,0f}));
UnityEditor.AssetDatabase.SaveAssetIfDirty(clip);
UnityEditor.EditorUtility.SetDirty(p);UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(p.gameObject.scene);UnityEditor.SceneManagement.EditorSceneManager.SaveScene(p.gameObject.scene);
return new{p.IsConfigured,duration=p.GetComponent<UnityEngine.Playables.PlayableDirector>().playableAsset.duration};
