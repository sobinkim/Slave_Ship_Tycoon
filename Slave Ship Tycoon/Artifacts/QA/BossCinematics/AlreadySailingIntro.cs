if(UnityEditor.EditorApplication.isPlaying)throw new System.InvalidOperationException("Edit mode required");
var p=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.Visual.BossBattlePresentation>();var so=new UnityEditor.SerializedObject(p);
so.FindProperty("approachStartsAt").floatValue=3f;so.ApplyModifiedProperties();
var clip=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.AnimationClip>("Assets/SB/Content/BossCinematics/Timeline/BossIntroductionPlayer.anim");
var curve=new UnityEngine.AnimationCurve(new UnityEngine.Keyframe(0,-4),new UnityEngine.Keyframe(3,-4),new UnityEngine.Keyframe(6.65f,0),new UnityEngine.Keyframe(6.9f,0));
for(int i=0;i<curve.length;i++){UnityEditor.AnimationUtility.SetKeyLeftTangentMode(curve,i,UnityEditor.AnimationUtility.TangentMode.ClampedAuto);UnityEditor.AnimationUtility.SetKeyRightTangentMode(curve,i,UnityEditor.AnimationUtility.TangentMode.ClampedAuto);}
UnityEditor.AnimationUtility.SetEditorCurve(clip,UnityEditor.EditorCurveBinding.FloatCurve("",typeof(UnityEngine.Transform),"m_LocalPosition.x"),curve);UnityEditor.AssetDatabase.SaveAssetIfDirty(clip);
UnityEditor.EditorUtility.SetDirty(p);UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(p.gameObject.scene);UnityEditor.SceneManagement.EditorSceneManager.SaveScene(p.gameObject.scene);
return new{p.IsConfigured,start=so.FindProperty("approachStartsAt").floatValue};
