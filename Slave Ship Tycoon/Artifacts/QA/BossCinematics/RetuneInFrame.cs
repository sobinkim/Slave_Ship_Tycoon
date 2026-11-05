if(UnityEditor.EditorApplication.isPlaying) throw new System.InvalidOperationException("Edit mode required");
var p=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.Visual.BossBattlePresentation>();
var director=p.GetComponent<UnityEngine.Playables.PlayableDirector>();
var intro=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Timeline.TimelineAsset>("Assets/SB/Content/BossCinematics/Timeline/BossIntroduction.playable");
foreach(var track in intro.GetOutputTracks().Where(t=>t.name=="Camera").ToArray()) { director.ClearGenericBinding(track); intro.DeleteTrack(track); }
var oldVictory=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Timeline.TimelineAsset>("Assets/SB/Content/BossCinematics/Timeline/BossLootRecovery.playable");
if(oldVictory!=null) foreach(var track in oldVictory.GetOutputTracks()) director.ClearGenericBinding(track);
var proxy=p.transform.Find("CameraFocus");if(proxy!=null) UnityEditor.Undo.DestroyObjectImmediate(proxy.gameObject);
foreach(string file in new[]{"BossIntroductionCamera.anim","BossLootRecovery.playable","BossLootRecoveryCamera.anim","BossLootRecoveryEnemy.anim","BossLootRecoveryPlayer.anim"}) UnityEditor.AssetDatabase.DeleteAsset("Assets/SB/Content/BossCinematics/Timeline/"+file);
var data=new UnityEditor.SerializedObject(p);data.FindProperty("lootHoldSeconds").floatValue=.6f;data.ApplyModifiedProperties();
UnityEditor.EditorUtility.SetDirty(p);UnityEditor.EditorUtility.SetDirty(director);UnityEditor.EditorUtility.SetDirty(intro);UnityEditor.AssetDatabase.SaveAssetIfDirty(intro);
var scene=p.gameObject.scene;UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
return new{configured=p.IsConfigured,introTracks=intro.GetOutputTracks().Select(x=>x.name).ToArray(),hold=.6f};
