if(UnityEditor.EditorApplication.isPlaying) throw new System.InvalidOperationException("Edit mode required");
var p=UnityEngine.Object.FindFirstObjectByType<SB.Scripts.Visual.BossBattlePresentation>();
string folder="Assets/SB/Content/BossCinematics/Effects";
System.IO.Directory.CreateDirectory(folder);UnityEditor.AssetDatabase.Refresh();
UnityEngine.GameObject MakeEffect(string source,string name,bool water){
 var root=UnityEditor.PrefabUtility.LoadPrefabContents(source);
 root.name=name;root.transform.localScale=UnityEngine.Vector3.one;
 var timed=root.GetComponent<SB.Scripts.Projectiles.TimedPoolEffect>();if(timed!=null) UnityEngine.Object.DestroyImmediate(timed);
 foreach(var ps in root.GetComponentsInChildren<UnityEngine.ParticleSystem>(true)){
  ps.Stop(true,UnityEngine.ParticleSystemStopBehavior.StopEmittingAndClear);
  if(water && ps.name!="WaterColumn"){ps.gameObject.SetActive(false);continue;}
  var main=ps.main;main.playOnAwake=true;main.loop=false;main.stopAction=UnityEngine.ParticleSystemStopAction.None;main.scalingMode=UnityEngine.ParticleSystemScalingMode.Hierarchy;main.startDelay=0;
  var emission=ps.emission;emission.rateOverTime=0;
  if(water){main.duration=.4f;main.startLifetime=.38f;main.startSize3D=true;main.startSizeX=1.15f;main.startSizeY=.3f;main.startSizeZ=1;emission.SetBursts(new[]{new UnityEngine.ParticleSystem.Burst(0,1)});}
  else{
   main.duration=.65f;main.startSize3D=false;
   int count=ps.name=="Flash"?1:ps.name=="Fire"?5:ps.name=="Smoke"?3:6;
   main.startSize=ps.name=="Flash"?4f:ps.name=="Fire"?4f:ps.name=="Smoke"?4.5f:.55f;
   main.startLifetime=ps.name=="Flash"?.12f:ps.name=="Fire"?.32f:ps.name=="Smoke"?.55f:.55f;
   main.startSpeed=ps.name=="Smoke"?.3f:ps.name=="WoodDebris"?.95f:.45f;
   emission.SetBursts(new[]{new UnityEngine.ParticleSystem.Burst(0,(short)count)});
  }
 }
 var result=UnityEditor.PrefabUtility.SaveAsPrefabAsset(root,folder+"/"+name+".prefab");UnityEditor.PrefabUtility.UnloadPrefabContents(root);return result;
}
var burst=MakeEffect("Assets/SB/Art/Effects/TransportMainShip/TransportMainShipExplosion.prefab","BossHullBurst",false);
var wash=MakeEffect("Assets/SB/Art/Effects/CannonWaterSplashPreview/CannonWaterSplash_Preview.prefab","BossArrivalWash",true);
var so=new UnityEditor.SerializedObject(p);so.FindProperty("hullBurstPrefab").objectReferenceValue=burst;so.FindProperty("arrivalWashPrefab").objectReferenceValue=wash;
so.FindProperty("introBrakeStartsAt").floatValue=1.65f;so.FindProperty("introBrakeSeconds").floatValue=1.25f;
so.FindProperty("scatterSeconds").floatValue=.8f;so.FindProperty("crateStaggerSeconds").floatValue=.025f;
var offsets=so.FindProperty("hullBurstOffsets");offsets.arraySize=3;offsets.GetArrayElementAtIndex(0).vector2Value=new UnityEngine.Vector2(-.3f,.35f);offsets.GetArrayElementAtIndex(1).vector2Value=new UnityEngine.Vector2(.3f,.5f);offsets.GetArrayElementAtIndex(2).vector2Value=new UnityEngine.Vector2(0f,.6f);
so.ApplyModifiedProperties();
void Curve(string name,float[] times,float[] values){
 var clip=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.AnimationClip>("Assets/SB/Content/BossCinematics/Timeline/"+name+".anim");
 var curve=new UnityEngine.AnimationCurve(times.Select((time,i)=>new UnityEngine.Keyframe(time,values[i])).ToArray());
 for(int i=0;i<curve.length;i++){UnityEditor.AnimationUtility.SetKeyLeftTangentMode(curve,i,UnityEditor.AnimationUtility.TangentMode.ClampedAuto);UnityEditor.AnimationUtility.SetKeyRightTangentMode(curve,i,UnityEditor.AnimationUtility.TangentMode.ClampedAuto);}
 UnityEditor.AnimationUtility.SetEditorCurve(clip,UnityEditor.EditorCurveBinding.FloatCurve("",typeof(UnityEngine.Transform),"m_LocalPosition.x"),curve);UnityEditor.AssetDatabase.SaveAssetIfDirty(clip);
}
Curve("BossIntroductionEnemy",new[]{0f,.35f,1.65f,2.15f,2.7f,3.6f},new[]{6f,5.65f,.55f,-.1f,0f,0f});
Curve("BossIntroductionPlayer",new[]{0f,.5f,2.6f,3.6f},new[]{-1.1f,-1.1f,0f,0f});
UnityEditor.EditorUtility.SetDirty(p);UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(p.gameObject.scene);UnityEditor.SceneManagement.EditorSceneManager.SaveScene(p.gameObject.scene);
return new{configured=p.IsConfigured,effects=new[]{UnityEditor.AssetDatabase.GetAssetPath(burst),UnityEditor.AssetDatabase.GetAssetPath(wash)}};


