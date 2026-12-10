using System;
using System.Linq;
using System.IO;
using UnityEngine;
using UnityEditor;
using SB.Core;
using SB.Scripts;
using SB.Scripts.Boss.Kraken;
using SB.Scripts.AttackCompo;
using SB.Scripts.Fleet.Effects;
using SB.Scripts.Projectiles;

public static class BuildKrakenBoss
{
    const string Art = "Assets/SB/Art/Sprites/Kraken/";
    const string Prefabs = "Assets/SB/Prefabs/Bosses/Kraken/";
    const string Data = "Assets/SB/Data/Bosses/Kraken/";
    static Material bodyMaterial, plainMaterial;
    static Sprite white, contact;
    static GameObject source;

    static void Set(UnityEngine.Object target, string field, UnityEngine.Object value)
    {
        var so=new SerializedObject(target);so.FindProperty(field).objectReferenceValue=value;so.ApplyModifiedPropertiesWithoutUndo();
    }
    static void Number(UnityEngine.Object target,string field,float value)
    {
        var so=new SerializedObject(target);var p=so.FindProperty(field);
        if(p.propertyType==SerializedPropertyType.Float)p.floatValue=value;else p.intValue=(int)value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
    static void Bool(UnityEngine.Object target,string field,bool value)
    {var so=new SerializedObject(target);so.FindProperty(field).boolValue=value;so.ApplyModifiedPropertiesWithoutUndo();}
    static Transform Child(string name,Transform parent,Vector3 position)
    {var obj=new GameObject(name);obj.transform.SetParent(parent,false);obj.transform.localPosition=position;return obj.transform;}
    static SpriteRenderer Renderer(string name,Transform parent,Sprite sprite,Vector3 position,Vector3 scale,Material material,int order)
    {
        var t=Child(name,parent,position);t.localScale=scale;
        var r=t.gameObject.AddComponent<SpriteRenderer>();r.sprite=sprite;r.sharedMaterial=material;
        r.sortingLayerID=source.GetComponentInChildren<SpriteRenderer>(true).sortingLayerID;r.sortingOrder=order;return r;
    }
    static Sprite[] Atlas(string file,string[] names,float ppu,Vector2 pivot)
    {
        var importer=(TextureImporter)AssetImporter.GetAtPath(Art+file);
        importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Multiple;
        importer.spritePixelsPerUnit=ppu;importer.alphaIsTransparency=true;importer.mipmapEnabled=false;
        importer.filterMode=FilterMode.Bilinear;importer.textureCompression=TextureImporterCompression.Uncompressed;
        importer.maxTextureSize=4096;
        importer.GetSourceTextureWidthAndHeight(out int width,out int height);
        int tile=width/3;
        importer.spritesheet=names.Select((n,i)=>new SpriteMetaData{name=n,rect=new Rect(i*tile,0,tile,height),alignment=9,pivot=pivot}).ToArray();
        importer.SaveAndReimport();
        return names.Select(n=>AssetDatabase.LoadAllAssetsAtPath(Art+file).OfType<Sprite>().First(s=>s.name==n)).ToArray();
    }
    static Sprite Solid(string name,bool ellipse)
    {
        string path=Art+name+".png";int width=64,height=ellipse?16:8;
        var texture=new Texture2D(width,height,TextureFormat.RGBA32,false);
        for(int y=0;y<height;y++)for(int x=0;x<width;x++)
        {
            float a=1;
            if(ellipse){float u=(x+.5f)/width*2-1,v=(y+.5f)/height*2-1;float r=Mathf.Sqrt(u*u+v*v);a=Mathf.Clamp01(1-Mathf.Abs(r-.78f)*8f);}
            texture.SetPixel(x,y,new Color(1,1,1,a));
        }
        texture.Apply();File.WriteAllBytes(path,texture.EncodeToPNG());UnityEngine.Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path);
        var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.textureType=TextureImporterType.Sprite;
        importer.spritePixelsPerUnit=width;importer.mipmapEnabled=false;importer.alphaIsTransparency=true;importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
    static T Asset<T>(string path) where T:ScriptableObject
    {var a=AssetDatabase.LoadAssetAtPath<T>(path);if(a==null){a=ScriptableObject.CreateInstance<T>();AssetDatabase.CreateAsset(a,path);}return a;}
    static KrakenPartEnemy Part(string name,KrakenPartRole role,Sprite sprite,Sprite[] eyes,KrakenAttackProfile profile,float delay,GameObject toolPrefab,KrakenRowProtection protection)
    {
        var root=new GameObject(name);root.SetActive(false);
        try
        {
            var enemy=root.AddComponent<KrakenPartEnemy>();Number(enemy,"_myShipType",2);Number(enemy,"_shipRole",role==KrakenPartRole.Defense?1:role==KrakenPartRole.Attack?18:0);
            Number(enemy,"partRole",(int)role);
            enemy.EntityName=role==KrakenPartRole.Head?"쇄사슬 크라켄":role==KrakenPartRole.Defense?"사슬 방어 촉수":"닻 공격 촉수";
            Number(enemy,"maximumHealth",role==KrakenPartRole.Head?900:role==KrakenPartRole.Defense?350:260);
            var stats=Child("Stats",root.transform,Vector3.zero).gameObject.AddComponent<ShipStatCompo>();
            EditorUtility.CopySerialized(source.GetComponentInChildren<ShipStatCompo>(),stats);
            var statSo=new SerializedObject(stats);var values=statSo.FindProperty("statContainer.StatOverrides");
            values.GetArrayElementAtIndex(1).FindPropertyRelative("useOverride").boolValue=true;
            values.GetArrayElementAtIndex(1).FindPropertyRelative("overrideBaseValue").floatValue=32;
            statSo.ApplyModifiedPropertiesWithoutUndo();
            root.AddComponent<EntityAnimator>();root.AddComponent<ShipCombatStatCompo>();
            var rig=Child("VisualRig",root.transform,new Vector3(0,role==KrakenPartRole.Head?.13f:.02f,0));
            var body=Renderer("Body",rig,sprite,Vector3.zero,role==KrakenPartRole.Head?Vector3.one*1.35f:new Vector3(.94f,1,1),bodyMaterial,25);
            body.sortingOrder=role==KrakenPartRole.Head?28:role==KrakenPartRole.Defense?27:25;
            var group=root.AddComponent<UnityEngine.Rendering.SortingGroup>();group.sortingLayerID=body.sortingLayerID;group.sortingOrder=role==KrakenPartRole.Head?30:role==KrakenPartRole.Defense?40:20;
            var marker=root.AddComponent<RaidTargetMarker>();
            var markerHook=Child("RaidTargetHook",root.transform,Vector3.zero).gameObject.AddComponent<MeshRenderer>();markerHook.enabled=false;
            Set(marker,"ship",enemy);Set(marker,"hull",body);Set(marker,"hookIcon",markerHook);
            var hit=Child("HitAnchor",rig,role==KrakenPartRole.Head?new Vector3(-.32f,.3f,0):new Vector3(-.08f,.45f,0));
            var water=Child("WaterImpact",root.transform,Vector3.zero);
            var health=root.AddComponent<EntityHealth>();EditorUtility.CopySerialized(source.GetComponentInChildren<EntityHealth>(),health);Set(health,"hitDamageTexPos",hit);
            var anchors=root.AddComponent<ShipProjectileAnchorCompo>();Set(anchors,"hitPoint",hit);Set(anchors,"waterImpactPoint",water);Bool(anchors,"trackMovementDuringFlight",true);
            var receiver=root.AddComponent<FleetEffectReceiver>();Set(receiver,"owner",enemy);
            var target=root.AddComponent<TargetSelector>();
            EditorUtility.CopySerialized(source.GetComponentInChildren<TargetSelector>(),target);
            var contactRenderer=Renderer("WaterContact",root.transform,contact,Vector3.zero,new Vector3(.9f,.06f,1),plainMaterial,24);
            var bar=Child("HealthBar",root.transform,new Vector3(0,-.04f,0));
            Renderer("Back",bar,white,Vector3.zero,new Vector3(.68f,.23f,1),plainMaterial,30).color=new Color(.12f,.025f,.085f);
            var fillOrigin=Child("FillOrigin",bar,new Vector3(-.31f,0,0));
            Renderer("Fill",fillOrigin,white,new Vector3(.5f,0,0),new Vector3(1,.14f,1),plainMaterial,31).color=new Color(.86f,.18f,.28f);
            fillOrigin.localScale=new Vector3(.62f,1,1);
            var presentation=root.AddComponent<KrakenPartPresentation>();Set(presentation,"owner",enemy);Set(presentation,"visualRig",rig);Set(presentation,"body",body);
            Set(presentation,"sortingGroup",group);
            Number(presentation,"waterlineOffset",role==KrakenPartRole.Head?-.20f:.08f);
            Set(presentation,"waterContact",contactRenderer);Set(presentation,"healthBar",bar);Set(presentation,"healthFill",fillOrigin);Set(enemy,"presentation",presentation);
            if(eyes!=null){var so=new SerializedObject(presentation);var e=so.FindProperty("eyeFrames");e.arraySize=eyes.Length;for(int i=0;i<eyes.Length;i++)e.GetArrayElementAtIndex(i).objectReferenceValue=eyes[i];so.ApplyModifiedPropertiesWithoutUndo();}
            if(role==KrakenPartRole.Head)
            {
                var encounter=root.AddComponent<KrakenEncounter>();Set(encounter,"head",enemy);
                var reward=root.AddComponent<SB.Scripts.Reward.EnemyRewardDropCompo>();EditorUtility.CopySerialized(source.GetComponentInChildren<SB.Scripts.Reward.EnemyRewardDropCompo>(),reward);
                Set(reward,"dropPosition",hit);
            }
            else if(role==KrakenPartRole.Defense)
            {
                root.AddComponent<KrakenChainArmor>();var provider=root.AddComponent<FleetEffectProvider>();Set(provider,"owner",enemy);Set(provider,"sourceReceiver",receiver);
                var so=new SerializedObject(provider);var e=so.FindProperty("effects");e.arraySize=1;e.GetArrayElementAtIndex(0).objectReferenceValue=protection;so.ApplyModifiedPropertiesWithoutUndo();
            }
            else
            {
                var grip=Child("ToolGrip",rig,new Vector3(-.35f,.8f,0));
                var tool=(GameObject)PrefabUtility.InstantiatePrefab(toolPrefab,grip);tool.transform.localPosition=Vector3.zero;
                var attack=root.AddComponent<KrakenSweepAttackCompo>();Set(attack,"part",enemy);Set(attack,"profile",profile);Number(attack,"initialDelay",delay);Number(attack,"attackCooldown",3.4f);Number(attack,"impactType",1);
                Set(attack,"impactWaterPrefab",AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs+"KrakenFleetImpact.prefab"));
                Set(presentation,"toolGrip",grip);Set(presentation,"tool",tool.GetComponent<SpriteRenderer>());Set(presentation,"attack",attack);Set(enemy,"sweepAttack",attack);
            }
            root.SetActive(true);
            return PrefabUtility.SaveAsPrefabAsset(root,Prefabs+name+".prefab").GetComponent<KrakenPartEnemy>();
        }
        finally{UnityEngine.Object.DestroyImmediate(root);}
    }
    public static object Main()
    {
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play Mode before asset construction.");
        Directory.CreateDirectory(Prefabs);Directory.CreateDirectory(Data);Directory.CreateDirectory("Assets/SB/Art/Materials/Kraken");AssetDatabase.Refresh();
        source=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/SB/Prefabs/EnemyShips/EnemyCrusherBoss.prefab");
        var heads=Atlas("KrakenHeadFrames.png",new[]{"KrakenHeadOpen","KrakenHeadHalfClosed","KrakenHeadClosed"},440,new Vector2(.48f,.19f));
        var parts=Atlas("KrakenParts.png",new[]{"KrakenChainTentacle","KrakenAttackTentacle","KrakenAnchor"},470,new Vector2(.74f,.10f));
        // The anchor hangs from its top ring rather than from the tentacle's basal pivot.
        var importer=(TextureImporter)AssetImporter.GetAtPath(Art+"KrakenParts.png");var sheets=importer.spritesheet;sheets[2].pivot=new Vector2(.5f,.83f);importer.spritesheet=sheets;importer.SaveAndReimport();
        parts=AssetDatabase.LoadAllAssetsAtPath(Art+"KrakenParts.png").OfType<Sprite>().OrderBy(s=>s.name=="KrakenChainTentacle"?0:s.name=="KrakenAttackTentacle"?1:2).ToArray();
        bodyMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/SB/Art/Materials/Kraken/KrakenSurface.mat");
        if(bodyMaterial==null){bodyMaterial=new Material(Shader.Find("SB/KrakenSurface"));AssetDatabase.CreateAsset(bodyMaterial,"Assets/SB/Art/Materials/Kraken/KrakenSurface.mat");}
        plainMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/SB/Art/Materials/Kraken/KrakenFlat.mat");
        if(plainMaterial==null){plainMaterial=new Material(Shader.Find("Sprites/Default"));AssetDatabase.CreateAsset(plainMaterial,"Assets/SB/Art/Materials/Kraken/KrakenFlat.mat");}
        white=Solid("KrakenHealthPixel",false);contact=Solid("KrakenContact",true);
        string splashSource=AssetDatabase.GUIDToAssetPath("a715d4cb1f77dbc459b95e7b2f8b7c67");
        var splash=PrefabUtility.LoadPrefabContents(splashSource);
        try{splash.name="KrakenFleetImpact";PrefabUtility.SaveAsPrefabAsset(splash,Prefabs+"KrakenFleetImpact.prefab");}finally{PrefabUtility.UnloadPrefabContents(splash);}
        var tool=new GameObject("KrakenAnchorTool");tool.SetActive(false);var ts=tool.AddComponent<SpriteRenderer>();ts.sprite=parts[2];ts.sharedMaterial=bodyMaterial;ts.sortingLayerID=source.GetComponentInChildren<SpriteRenderer>(true).sortingLayerID;ts.sortingOrder=26;tool.transform.localScale=Vector3.one*.70f;tool.SetActive(true);
        var toolPrefab=PrefabUtility.SaveAsPrefabAsset(tool,Prefabs+"KrakenAnchorTool.prefab");UnityEngine.Object.DestroyImmediate(tool);
        var profile=Asset<KrakenAttackProfile>(Data+"AnchorSweep.asset");profile.GripLocalPosition=new Vector2(-.55f,.70f);
        profile.SearchSeconds=.9f;profile.LiftSeconds=1.15f;profile.PrepareSeconds=.9f;profile.SwingSeconds=.68f;profile.RecoverySeconds=1.6f;profile.HitFraction=.48f;
        profile.ReadyAngle=-18f;profile.StrikeAngle=35f;profile.ToolAngle=-30f;
        profile.WindupOffset=new Vector2(.07f,.12f);profile.StrikeOffset=new Vector2(-.28f,.05f);EditorUtility.SetDirty(profile);
        var protection=Asset<KrakenRowProtection>(Data+"ChainRowProtection.asset");
        var head=Part("KrakenHead",KrakenPartRole.Head,heads[0],heads,null,0,null,protection);
        var defense=Part("KrakenChainGuard",KrakenPartRole.Defense,parts[0],null,null,0,null,protection);
        var attackA=Part("KrakenAnchorArm",KrakenPartRole.Attack,parts[1],null,profile,1,toolPrefab,protection);
        var attackB=Part("KrakenAnchorArmDelayed",KrakenPartRole.Attack,parts[1],null,profile,4.6f,toolPrefab,protection);
        var layout=Asset<StageEnemyLayout>(Data+"Chapter01_KrakenBoss.asset");var ls=new SerializedObject(layout);ls.FindProperty("chapter").intValue=1;ls.FindProperty("stage").intValue=1;ls.FindProperty("encounterFocusSlot").intValue=5;
        var slots=ls.FindProperty("enemySlots");slots.arraySize=12;for(int i=0;i<12;i++)slots.GetArrayElementAtIndex(i).objectReferenceValue=null;
        slots.GetArrayElementAtIndex(0).objectReferenceValue=defense;slots.GetArrayElementAtIndex(2).objectReferenceValue=attackA;
        slots.GetArrayElementAtIndex(3).objectReferenceValue=defense;slots.GetArrayElementAtIndex(5).objectReferenceValue=head;
        slots.GetArrayElementAtIndex(6).objectReferenceValue=defense;slots.GetArrayElementAtIndex(8).objectReferenceValue=attackB;ls.ApplyModifiedPropertiesWithoutUndo();
        var chapter=AssetDatabase.LoadAssetAtPath<ChapterContainer>("Assets/SB/Data/StageEnemies/Chapters/Chapter_01.asset");Set(chapter,"bossLayout",layout);
        AssetDatabase.SaveAssets();return new{chapter=chapter.name,layout=layout.name,parts=layout.EnemyCount,head=head.name};
    }
}
