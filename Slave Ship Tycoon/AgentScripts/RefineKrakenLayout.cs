using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using SB.Scripts;
using SB.Scripts.Boss.Kraken;

public static class RefineKrakenLayout
{
    public static object Main()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play Mode first.");
        var manager = UnityEngine.Object.FindFirstObjectByType<StageSpawnManager>();
        var so = new SerializedObject(manager);
        var shared = (Transform)so.FindProperty("spawnPoints").GetArrayElementAtIndex(0).objectReferenceValue;
        var formation = shared.parent.Find("KrakenBossSpawnPoints");
        if (formation == null)
        {
            formation = new GameObject("KrakenBossSpawnPoints").transform;
            formation.SetParent(shared.parent, false);
        }
        var points = formation.GetComponent<KrakenSpawnPoints>();
        formation.localPosition = new Vector3(0,-.85f,0);
        if (points == null) points = formation.gameObject.AddComponent<KrakenSpawnPoints>();
        var ps = new SerializedObject(points);
        var slots = ps.FindProperty("points"); slots.arraySize = StageEnemyLayout.SlotCount;
        int[] indices = {0,3,6,2,5,8};
        string[] names = {"DefenseUpper","DefenseMiddle","DefenseLower","AttackUpper","Head","AttackLower"};
        Vector3[] positions = {new Vector3(.72f,1.43f,0),new Vector3(.72f,.38f,0),new Vector3(.72f,-.50f,0),new Vector3(2.6f,1.50f,0),new Vector3(2.25f,.73f,0),new Vector3(2.6f,-.60f,0)};
        for (int i=0;i<indices.Length;i++)
        {
            var p = formation.Find(names[i]);
            if(p==null) {p=new GameObject(names[i]).transform; p.SetParent(formation,false);}
            p.localPosition=positions[i];
            slots.GetArrayElementAtIndex(indices[i]).objectReferenceValue=p;
        }
        ps.ApplyModifiedPropertiesWithoutUndo();
        so.FindProperty("krakenSpawnPoints").objectReferenceValue=points;so.ApplyModifiedPropertiesWithoutUndo();

        const string art="Assets/SB/Art/Sprites/Kraken/KrakenHeadFrames.png";
        var importer=(TextureImporter)AssetImporter.GetAtPath(art);
        importer.GetSourceTextureWidthAndHeight(out int width,out int height);
        var sheet=importer.spritesheet;
        for(int i=0;i<sheet.Length;i++){sheet[i].rect=new Rect(i*(width/3),0,width/3,height);sheet[i].alignment=9;sheet[i].pivot=new Vector2(.48f,.19f);}
        importer.spritesheet=sheet;importer.SaveAndReimport();
        var limbs=(TextureImporter)AssetImporter.GetAtPath("Assets/SB/Art/Sprites/Kraken/KrakenParts.png");
        limbs.GetSourceTextureWidthAndHeight(out int limbWidth,out int limbHeight);
        var limbSheet=limbs.spritesheet;
        for(int i=0;i<limbSheet.Length;i++)
        {
            limbSheet[i].rect=new Rect(i*(limbWidth/3),0,limbWidth/3,limbHeight);
            limbSheet[i].alignment=9;
            limbSheet[i].pivot=i==2?new Vector2(.5f,.83f):new Vector2(.74f,.10f);
        }
        limbs.spritePixelsPerUnit=470;limbs.spritesheet=limbSheet;limbs.SaveAndReimport();
        string[] prefabs={"KrakenHead","KrakenChainGuard","KrakenAnchorArm","KrakenAnchorArmDelayed"};
        foreach(string name in prefabs)
        {
            string path="Assets/SB/Prefabs/Bosses/Kraken/"+name+".prefab";
            var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                bool head=name=="KrakenHead";
                var part=root.GetComponent<KrakenPartEnemy>();
                var po=new SerializedObject(part);po.FindProperty("spawnOffset").vector3Value=Vector3.zero;po.ApplyModifiedPropertiesWithoutUndo();
                var presentation=new SerializedObject(root.GetComponent<KrakenPartPresentation>());
                var group=root.GetComponent<UnityEngine.Rendering.SortingGroup>();
                if(group==null) group=root.AddComponent<UnityEngine.Rendering.SortingGroup>();
                presentation.FindProperty("sortingGroup").objectReferenceValue=group;
                var rig=(Transform)presentation.FindProperty("visualRig").objectReferenceValue;
                var body=(SpriteRenderer)presentation.FindProperty("body").objectReferenceValue;
                rig.localPosition=new Vector3(0,head?.13f:.02f,0);
                presentation.FindProperty("waterlineOffset").floatValue=head?-.20f:.08f;
                presentation.ApplyModifiedPropertiesWithoutUndo();
                var healthBar=(Transform)presentation.FindProperty("healthBar").objectReferenceValue;
                healthBar.localPosition=new Vector3(0,-.04f,0);
                // Newly drawn proportions: uniform scaling only.
                body.transform.localScale=head?Vector3.one*1.35f:new Vector3(.94f,1f,1f);
                // Rear arms stay behind the mantle even while searching or winding up.
                body.sortingOrder=head?28:name=="KrakenChainGuard"?27:25;
                group.sortingLayerID=body.sortingLayerID;
                group.sortingOrder=head?30:name=="KrakenChainGuard"?40:20;
                if(!head && name!="KrakenChainGuard")
                {
                    var attack=new SerializedObject(root.GetComponent<KrakenSweepAttackCompo>());
                    attack.FindProperty("attackCooldown").floatValue=3.4f;
                    attack.FindProperty("initialDelay").floatValue=name=="KrakenAnchorArm"?1f:4.6f;
                    attack.ApplyModifiedPropertiesWithoutUndo();
                }
                PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        var profile=AssetDatabase.LoadAssetAtPath<KrakenAttackProfile>("Assets/SB/Data/Bosses/Kraken/AnchorSweep.asset");
        profile.GripLocalPosition=new Vector2(-.55f,.70f);EditorUtility.SetDirty(profile);
        profile.SearchSeconds=.9f;profile.LiftSeconds=1.15f;profile.PrepareSeconds=.9f;
        profile.SwingSeconds=.68f;profile.RecoverySeconds=1.6f;profile.HitFraction=.48f;
        profile.ReadyAngle=-18f;profile.StrikeAngle=35f;
        profile.WindupOffset=new Vector2(.07f,.12f);profile.StrikeOffset=new Vector2(-.28f,.05f);
        profile.ToolAngle=-30f;
        var tool=PrefabUtility.LoadPrefabContents("Assets/SB/Prefabs/Bosses/Kraken/KrakenAnchorTool.prefab");
        try { tool.transform.localScale=Vector3.one*.70f;PrefabUtility.SaveAsPrefabAsset(tool,"Assets/SB/Prefabs/Bosses/Kraken/KrakenAnchorTool.prefab"); }
        finally { PrefabUtility.UnloadPrefabContents(tool); }
        EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
        EditorSceneManager.SaveScene(manager.gameObject.scene);
        AssetDatabase.SaveAssets();
        return new {dedicatedPoints=indices.Length,headUniformScale=1.35f,tentacleWidthScale=.94f,formationYOffset=-.85f};
    }
}
