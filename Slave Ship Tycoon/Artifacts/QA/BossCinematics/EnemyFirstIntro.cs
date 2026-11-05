// Superseded by the latest user correction. Do not run; use OpeningChargeIntro.cs instead.
if(UnityEditor.EditorApplication.isPlaying) throw new System.InvalidOperationException("Edit mode required");
var p=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.Visual.BossBattlePresentation>();
var so=new UnityEditor.SerializedObject(p);
UnityEngine.AnimationCurve Curve(float[] times,float[] values){var c=new UnityEngine.AnimationCurve(times.Select((time,i)=>new UnityEngine.Keyframe(time,values[i])).ToArray());for(int i=0;i<c.length;i++){UnityEditor.AnimationUtility.SetKeyLeftTangentMode(c,i,UnityEditor.AnimationUtility.TangentMode.ClampedAuto);UnityEditor.AnimationUtility.SetKeyRightTangentMode(c,i,UnityEditor.AnimationUtility.TangentMode.ClampedAuto);}return c;}
so.FindProperty("bossFocusWeight").animationCurveValue=Curve(new[]{0f,3.45f,4.45f,6.9f},new[]{1f,1f,0f,0f});
so.FindProperty("playerFocusWeight").animationCurveValue=Curve(new[]{0f,3.45f,4.45f,5.6f,6.65f,6.9f},new[]{0f,0f,1f,1f,0f,0f});
so.FindProperty("enemyArrivalCameraFollow").animationCurveValue=Curve(new[]{0f,.35f,1.9f,6.9f},new[]{1f,1f,0f,0f});
so.ApplyModifiedProperties();UnityEditor.EditorUtility.SetDirty(p);UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(p.gameObject.scene);UnityEditor.SceneManagement.EditorSceneManager.SaveScene(p.gameObject.scene);return p.IsConfigured;

