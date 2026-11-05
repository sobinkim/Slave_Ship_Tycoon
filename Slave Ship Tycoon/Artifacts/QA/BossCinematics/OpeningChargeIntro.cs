// Apply through Unity MCP in Edit Mode. Latest opening: full three-second charge before boss pan.
if(UnityEditor.EditorApplication.isPlaying)throw new System.InvalidOperationException("Edit mode required");
var p=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.Visual.BossBattlePresentation>();var so=new UnityEditor.SerializedObject(p);
UnityEngine.AnimationCurve Curve(float[] times,float[] values){var c=new UnityEngine.AnimationCurve(times.Select((time,i)=>new UnityEngine.Keyframe(time,values[i])).ToArray());for(int i=0;i<c.length;i++){UnityEditor.AnimationUtility.SetKeyLeftTangentMode(c,i,UnityEditor.AnimationUtility.TangentMode.ClampedAuto);UnityEditor.AnimationUtility.SetKeyRightTangentMode(c,i,UnityEditor.AnimationUtility.TangentMode.ClampedAuto);}return c;}
so.FindProperty("bossFocusWeight").animationCurveValue=Curve(new[]{0f,3f,4.3f,6.3f,7.3f,9.75f},new[]{0f,0f,1f,1f,0f,0f});
so.FindProperty("playerFocusWeight").animationCurveValue=Curve(new[]{0f,3f,4.3f,6.3f,7.3f,8.45f,9.5f,9.75f},new[]{1f,1f,0f,0f,1f,1f,0f,0f});
// Absolute keys keep repeated application from accumulating time offsets.
so.FindProperty("bossFocusDrift").animationCurveValue=Curve(new[]{0f,3.85f,4.5f,5.15f,5.9f,6.5f,7.3f,9.75f},new[]{0f,.8f,.55f,.1f,-.4f,-.75f,0f,0f});
so.FindProperty("bossFocusLift").animationCurveValue=Curve(new[]{0f,4.05f,4.75f,5.35f,5.95f,6.55f,7.15f,9.75f},new[]{0f,-.1f,-.18f,-.04f,.1f,.06f,0f,0f});
so.FindProperty("bossCloseupScale").animationCurveValue=Curve(new[]{0f,3.85f,4.5f,5f,5.35f,5.9f,6.55f,7.1f,9.75f},new[]{1f,1f,.82f,.7f,.64f,.68f,.9f,1f,1f});
so.FindProperty("threatCameraRecoil").animationCurveValue=Curve(new[]{0f,5.17f,5.2f,5.28f,5.4f,5.53f,9.75f},new[]{0f,0f,.09f,-.035f,.012f,0f,0f});
so.FindProperty("threatStartsAt").floatValue=5f;
so.FindProperty("introBrakeStartsAt").floatValue=8.65f;
so.FindProperty("introWindStrength").animationCurveValue=Curve(new[]{0f,.25f,4.6f,4.95f,6.3f,7.3f,8.65f,9.5f,9.75f},new[]{.7f,1f,1f,0f,0f,.7f,.7f,0f,0f});
so.FindProperty("introWindSpeedRatio").floatValue=2.2f;
so.FindProperty("introTravelSpeedMultiplier").floatValue=2.2f;
so.FindProperty("introTravelStrength").animationCurveValue=Curve(new[]{0f,4.6f,5f,9.75f},new[]{1f,1f,.444444f,.444444f});
var wind=UnityEngine.Object.FindObjectsByType<SB.Scripts.Bounty.PursuitRushWindEffect>(UnityEngine.FindObjectsInactive.Include,UnityEngine.FindObjectsSortMode.None).Single();
var windSo=new UnityEditor.SerializedObject(wind);windSo.FindProperty("bossPresentation").objectReferenceValue=p;windSo.ApplyModifiedProperties();UnityEditor.EditorUtility.SetDirty(wind);
so.FindProperty("approachStartsAt").floatValue=0f;so.FindProperty("startAtCruiseSpeed").boolValue=true;so.ApplyModifiedProperties();
var clip=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.AnimationClip>("Assets/SB/Content/BossCinematics/Timeline/BossIntroductionPlayer.anim");
var movement=Curve(new[]{0f,4.6f,5f,6.3f,7.3f,8.65f,9.5f,9.75f},new[]{-12f,-3.72f,-3.2f,-2.16f,-1.36f,-.28f,0f,0f});
for(int i=0;i<6;i++){
 UnityEditor.AnimationUtility.SetKeyLeftTangentMode(movement,i,UnityEditor.AnimationUtility.TangentMode.Free);
 UnityEditor.AnimationUtility.SetKeyRightTangentMode(movement,i,UnityEditor.AnimationUtility.TangentMode.Free);
 var key=movement.keys[i];key.inTangent=key.outTangent=i<2?1.8f:.8f;movement.MoveKey(i,key);
}
UnityEditor.AnimationUtility.SetEditorCurve(clip,UnityEditor.EditorCurveBinding.FloatCurve("",typeof(UnityEngine.Transform),"m_LocalPosition.x"),movement);
UnityEditor.AssetDatabase.SaveAssetIfDirty(clip);
var timeline=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Timeline.TimelineAsset>("Assets/SB/Content/BossCinematics/Timeline/BossIntroduction.playable");
timeline.fixedDuration=9.75d;
foreach(var track in timeline.GetOutputTracks()){foreach(var item in track.GetClips())item.duration=9.75d;UnityEditor.EditorUtility.SetDirty(track);}
UnityEditor.EditorUtility.SetDirty(timeline);UnityEditor.AssetDatabase.SaveAssetIfDirty(timeline);
UnityEditor.EditorUtility.SetDirty(p);
UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(p.gameObject.scene);UnityEditor.SceneManagement.EditorSceneManager.SaveScene(p.gameObject.scene);
return new{p.IsConfigured,initialSpeed=movement.keys[0].outTangent};






