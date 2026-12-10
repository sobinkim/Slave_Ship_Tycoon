using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using SB.Scripts.Boss.Kraken;
public static class PolishKrakenBoss
{
    public static object Main()
    {
        if(EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play Mode first.");
        foreach(string name in new[]{"KrakenHead","KrakenChainGuard","KrakenAnchorArm","KrakenAnchorArmDelayed"})
        {
            string path="Assets/SB/Prefabs/Bosses/Kraken/"+name+".prefab";
            var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                bool head=name=="KrakenHead";
                var so=new SerializedObject(root.GetComponent<KrakenPartPresentation>());
                ((Transform)so.FindProperty("visualRig").objectReferenceValue).localScale=Vector3.one*(head?1.25f:.92f);
                so.FindProperty("skinTint").colorValue=head?new Color(.94f,.97f,1):new Color(.90f,.95f,.97f);
                so.FindProperty("rowMotionRates").vector3Value=new Vector3(.62f,.48f,.70f);
                so.FindProperty("waterlineOffset").floatValue=head?-.12f:.10f;
                so.ApplyModifiedPropertiesWithoutUndo();
                if(head)
                {
                    var body=new SerializedObject(root.GetComponent<KrakenSubmergedBody>());
                    body.FindProperty("opacity").floatValue=.22f;
                    body.FindProperty("torsoOffset").vector2Value=new Vector2(-.05f,-.12f);
                    body.ApplyModifiedPropertiesWithoutUndo();
                }
                PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        var layout=UnityEngine.Object.FindFirstObjectByType<KrakenSpawnPoints>();
        string headPoint="unchanged";
        if(layout!=null)
        {
            var so=new SerializedObject(layout);var point=(Transform)so.FindProperty("points").GetArrayElementAtIndex(5).objectReferenceValue;
            if(point!=null)
            {
                var p=point.localPosition;
                if(Mathf.Abs(p.x-2.25f)<.01f){Undo.RecordObject(point,"Inset kraken head");p.x=2.08f;point.localPosition=p;EditorSceneManager.MarkSceneDirty(point.gameObject.scene);EditorSceneManager.SaveScene(point.gameObject.scene);}
                headPoint=point.localPosition.ToString();
            }
        }
        AssetDatabase.SaveAssets();return new{prefabs=4,headPoint};
    }
}
