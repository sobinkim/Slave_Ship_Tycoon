using UnityEngine;
using UnityEditor;
using SB.Scripts.Boss.Kraken;

public static class InstallKrakenBody
{
    public static object Main()
    {
        if(EditorApplication.isPlaying) throw new System.InvalidOperationException("Stop Play Mode first.");
        const string spritePath="Assets/SB/Art/Sprites/Kraken/KrakenSubmergedTorso.png";
        AssetDatabase.Refresh();
        var importer=(TextureImporter)AssetImporter.GetAtPath(spritePath);
        importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;
        importer.spritePixelsPerUnit=470;importer.alphaIsTransparency=true;importer.mipmapEnabled=false;
        importer.textureCompression=TextureImporterCompression.Uncompressed;importer.maxTextureSize=2048;
        var settings=new TextureImporterSettings();importer.ReadTextureSettings(settings);
        settings.spriteAlignment=9;settings.spritePivot=new Vector2(.78f,.80f);importer.SetTextureSettings(settings);
        importer.SaveAndReimport();
        const string materialPath="Assets/SB/Art/Materials/Kraken/KrakenSubmerged.mat";
        var material=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if(material==null){material=new Material(Shader.Find("SB/KrakenSubmerged"));AssetDatabase.CreateAsset(material,materialPath);}
        const string headPath="Assets/SB/Prefabs/Bosses/Kraken/KrakenHead.prefab";
        var head=PrefabUtility.LoadPrefabContents(headPath);
        try
        {
            var body=head.GetComponent<KrakenSubmergedBody>();
            if(body==null) body=head.AddComponent<KrakenSubmergedBody>();
            var so=new SerializedObject(body);
            so.FindProperty("owner").objectReferenceValue=head.GetComponent<KrakenPartEnemy>();
            so.FindProperty("torsoSprite").objectReferenceValue=AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
            so.FindProperty("submergedMaterial").objectReferenceValue=material;
            so.ApplyModifiedPropertiesWithoutUndo();
            var encounter=new SerializedObject(head.GetComponent<KrakenEncounter>());
            encounter.FindProperty("submergedBody").objectReferenceValue=body;
            encounter.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(head,headPath);
        }
        finally{PrefabUtility.UnloadPrefabContents(head);}
        AssetDatabase.SaveAssets();return "Submerged torso and connected roots installed";
    }
}
