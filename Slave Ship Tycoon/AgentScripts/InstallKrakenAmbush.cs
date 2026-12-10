using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using SB.Scripts.Boss.Kraken;

public static class InstallKrakenAmbush
{
    public static object Main()
    {
        if(EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play Mode first.");
        const string art="Assets/SB/Art/Sprites/Kraken/KrakenAmbushRefined.png";
        if(!System.IO.File.Exists(art)) throw new InvalidOperationException("Missing ambush sheet.");
        AssetDatabase.ImportAsset(art);
        var importer=(TextureImporter)AssetImporter.GetAtPath(art);
        importer.GetSourceTextureWidthAndHeight(out int width,out int height);
        importer.textureType=TextureImporterType.Sprite;
        importer.spriteImportMode=SpriteImportMode.Multiple;
        importer.spritePixelsPerUnit=(height/4f)/2f;
        importer.mipmapEnabled=false;importer.alphaIsTransparency=true;
        importer.textureCompression=TextureImporterCompression.Uncompressed;
        importer.maxTextureSize=4096;
        var decoded=new Texture2D(2,2);decoded.LoadImage(System.IO.File.ReadAllBytes(art));
        var pixels=decoded.GetPixels32();var metadata=new SpriteMetaData[32];
        for(int i=0;i<32;i++)
        {
            int x=Mathf.RoundToInt(i%8*width/8f),y=Mathf.RoundToInt((3-i/8)*height/4f);
            int w=Mathf.RoundToInt((i%8+1)*width/8f)-x,h=Mathf.RoundToInt((4-i/8)*height/4f)-y;
            float footX=w*.78f,footY=h*.04f;
            for(int py=0;py<h*.25f;py++)
            {
                int count=0,totalX=0;
                for(int px=0;px<w;px++) if(pixels[(y+py)*width+x+px].a>220){count++;totalX+=px;}
                if(count<w*.14f) continue;
                footX=totalX/(float)count;footY=py+h*.025f;break;
            }
            metadata[i]=new SpriteMetaData{name="KrakenAmbush_"+i.ToString("D2"),rect=new Rect(x,y,w,h),alignment=9,pivot=new Vector2(footX/w,footY/h)};
        }
        UnityEngine.Object.DestroyImmediate(decoded);
        importer.spritesheet=metadata;importer.SaveAndReimport();
        var frames=AssetDatabase.LoadAllAssetsAtPath(art).OfType<Sprite>().OrderBy(s=>s.name).ToArray();
        if(frames.Length!=32) throw new InvalidOperationException("Expected 32 sprites.");
        var profile=AssetDatabase.LoadAssetAtPath<KrakenAttackProfile>("Assets/SB/Data/Bosses/Kraken/AnchorSweep.asset");
        Undo.RecordObject(profile,"Configure kraken underwater ambush");
        profile.SearchSeconds=.65f;profile.LiftSeconds=.5f;profile.PrepareSeconds=.85f;
        profile.SwingSeconds=1.12f;profile.HitFraction=.68f;profile.RecoverySeconds=1.55f;
        profile.DiveDepth=2.2f;profile.ContactRadius=.45f;profile.ImpactScale=1.6f;
        profile.ReturnHomeFraction=.6f;profile.WarningWidth=.65f;profile.WarningDepth=.16f;
        profile.AmbushScale=.8f;profile.MainShipScaleMultiplier=1.15f;
        EditorUtility.SetDirty(profile);
        var flat=AssetDatabase.LoadAssetAtPath<Material>("Assets/SB/Art/Materials/Kraken/KrakenFlat.mat");
        var contactSprite=AssetDatabase.LoadAllAssetsAtPath("Assets/SB/Art/Sprites/Kraken/KrakenContact.png").OfType<Sprite>().First();
        var viewPrefab=CreateView(frames,flat,contactSprite);
        foreach(string name in new[]{"KrakenAnchorArm","KrakenAnchorArmDelayed"})
        {
            string path="Assets/SB/Prefabs/Bosses/Kraken/"+name+".prefab";
            var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                var pres=new SerializedObject(root.GetComponent<KrakenPartPresentation>());
                pres.FindProperty("ambushViewPrefab").objectReferenceValue=viewPrefab;
                var tool=pres.FindProperty("tool").objectReferenceValue as SpriteRenderer;
                if(tool!=null) tool.enabled=false;
                pres.ApplyModifiedPropertiesWithoutUndo();
                var legacyCue=root.transform.Find("AmbushCue");
                if(legacyCue!=null) UnityEngine.Object.DestroyImmediate(legacyCue.gameObject);
                var legacyContact=root.transform.Find("VisualRig/Body/AmbushContact");
                if(legacyContact!=null) UnityEngine.Object.DestroyImmediate(legacyContact.gameObject);
                PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        AssetDatabase.SaveAssets();
        return new{frames=frames.Length,attack="Dive -> warning -> fleet-wide simultaneous crush -> release",prefabs=2};
    }

    private static KrakenAmbushView CreateView(Sprite[] frames,Material flat,Sprite waterSprite)
    {
        var preview=UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
        var root=new GameObject("KrakenFleetAmbushTentacle");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,preview);
        try
        {
            var view=root.AddComponent<KrakenAmbushView>();
            var bodyGroup=root.AddComponent<SortingGroup>();bodyGroup.sortAtRoot=true;
            var bodyGo=Child(root.transform,"Body");
            var body=bodyGo.AddComponent<SpriteRenderer>();body.sprite=frames[0];body.enabled=false;
            body.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/SB/Art/Materials/Kraken/KrakenSurface.mat");
            var contact=Child(bodyGo.transform,"Contact").transform;contact.localPosition=new Vector3(-.95f,.72f,0);
            var cueGo=Child(root.transform,"WaterCue");
            var cueGroup=cueGo.AddComponent<SortingGroup>();cueGroup.sortAtRoot=true;
            var shadow=Child(cueGo.transform,"Shadow").AddComponent<SpriteRenderer>();
            shadow.sprite=waterSprite;shadow.sharedMaterial=flat;shadow.enabled=false;
            var ripple=Child(cueGo.transform,"Ripple").AddComponent<LineRenderer>();
            ripple.sharedMaterial=flat;ripple.useWorldSpace=true;ripple.loop=false;ripple.positionCount=48;
            ripple.startWidth=ripple.endWidth=.025f;ripple.numCornerVertices=2;ripple.enabled=false;ripple.sortingOrder=1;
            var water=Child(root.transform,"WaterContact").AddComponent<SpriteRenderer>();
            water.sprite=waterSprite;water.sharedMaterial=flat;water.sortingOrder=1;water.enabled=false;
            var so=new SerializedObject(view);
            so.FindProperty("body").objectReferenceValue=body;
            so.FindProperty("contact").objectReferenceValue=contact;
            so.FindProperty("shadow").objectReferenceValue=shadow;
            so.FindProperty("ripple").objectReferenceValue=ripple;
            so.FindProperty("waterContact").objectReferenceValue=water;
            so.FindProperty("bodySorting").objectReferenceValue=bodyGroup;
            so.FindProperty("cueSorting").objectReferenceValue=cueGroup;
            var array=so.FindProperty("frames");array.arraySize=frames.Length;
            for(int i=0;i<frames.Length;i++)array.GetArrayElementAtIndex(i).objectReferenceValue=frames[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            return PrefabUtility.SaveAsPrefabAsset(root,"Assets/SB/Prefabs/Bosses/Kraken/KrakenFleetAmbushTentacle.prefab").GetComponent<KrakenAmbushView>();
        }
        finally{UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(preview);}
    }
    private static GameObject Child(Transform parent,string name)
    {
        var go=new GameObject(name);go.transform.SetParent(parent,false);return go;
    }
}

