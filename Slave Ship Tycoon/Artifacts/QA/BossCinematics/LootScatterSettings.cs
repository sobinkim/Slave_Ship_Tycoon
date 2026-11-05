if(UnityEditor.EditorApplication.isPlaying)throw new System.InvalidOperationException("Edit mode required");
var p=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.Visual.BossBattlePresentation>();var so=new UnityEditor.SerializedObject(p);
so.FindProperty("scatterWidth").floatValue=1.25f;so.FindProperty("scatterDepth").floatValue=.65f;
so.FindProperty("arcHeightRange").vector2Value=new UnityEngine.Vector2(1.4f,2.3f);
so.FindProperty("crateFlightTimeRange").vector2Value=new UnityEngine.Vector2(.8f,1.15f);so.ApplyModifiedProperties();
UnityEditor.EditorUtility.SetDirty(p);UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(p.gameObject.scene);UnityEditor.SceneManagement.EditorSceneManager.SaveScene(p.gameObject.scene);return p.IsConfigured;
