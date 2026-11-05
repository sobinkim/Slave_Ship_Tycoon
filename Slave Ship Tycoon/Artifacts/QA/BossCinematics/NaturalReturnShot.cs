// Preserve the opening charge and boss threat beats. The return shot opens directly into combat framing.
if(UnityEditor.EditorApplication.isPlaying) throw new System.InvalidOperationException("Edit mode required");
var p=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.Visual.BossBattlePresentation>();
var s=new UnityEditor.SerializedObject(p);
UnityEngine.AnimationCurve Curve(float[] times,float[] values){var c=new UnityEngine.AnimationCurve(times.Select((t,i)=>new UnityEngine.Keyframe(t,values[i])).ToArray());for(int i=0;i<c.length;i++){UnityEditor.AnimationUtility.SetKeyLeftTangentMode(c,i,UnityEditor.AnimationUtility.TangentMode.ClampedAuto);UnityEditor.AnimationUtility.SetKeyRightTangentMode(c,i,UnityEditor.AnimationUtility.TangentMode.ClampedAuto);}return c;}
s.FindProperty("bossFocusWeight").animationCurveValue=Curve(new[]{0f,3f,4.3f,6.3f,7.8f,9.75f},new[]{0f,0f,1f,1f,0f,0f});
s.FindProperty("playerFocusWeight").animationCurveValue=Curve(new[]{0f,3f,4.3f,9.75f},new[]{1f,1f,0f,0f});
s.FindProperty("introWindStrength").animationCurveValue=Curve(new[]{0f,.25f,4.6f,4.95f,9.75f},new[]{.7f,1f,1f,0f,0f});
s.ApplyModifiedPropertiesWithoutUndo();
UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(p.gameObject.scene);
UnityEditor.SceneManagement.EditorSceneManager.SaveScene(p.gameObject.scene);
return "Return shot: boss -> shared combat frame, no second rush wind";
