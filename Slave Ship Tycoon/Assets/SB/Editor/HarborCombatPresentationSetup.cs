using System;
using System.IO;
using System.Linq;
using SB.Core;
using SB.Scripts;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SB.Editor
{
    public static class HarborCombatPresentationSetup
    {
        private static readonly string[] ShipPaths =
        {
            "Assets/SB/Prefabs/EnemyShips/Test/TestEnemy_A.prefab",
            "Assets/SB/Prefabs/EnemyShips/Test/TestEnemy_B.prefab",
            "Assets/SB/Prefabs/EnemyShips/Test/TestEnemy_C.prefab",
            "Assets/SB/Prefabs/EnemyShips/Test/TestBoss.prefab",
            "Assets/SB/Prefabs/PlayerShips/Test/TestMainShip.prefab",
            "Assets/SB/Prefabs/PlayerShips/Test/TestEscort_A.prefab",
            "Assets/SB/Prefabs/PlayerShips/Test/TestEscort_B.prefab",
            "Assets/SB/Prefabs/PlayerShips/Test/TestEscort_C.prefab"
        };
        private static void Backup(string path)
        {
            string directory = Path.GetFullPath("QA/visual-prefab-backups");
            Directory.CreateDirectory(directory);
            string destination = Path.Combine(directory, Path.GetFileName(path) + ".txt");
            if (!File.Exists(destination)) File.Copy(Path.GetFullPath(path), destination);
        }
        private static void Ref(SerializedObject so,string key,UnityEngine.Object value)
        {so.FindProperty(key).objectReferenceValue=value;}
        private static SpriteRenderer Bar(Transform parent,string name,Sprite sprite,Color color,int order,float width,float height)
        {
            var child=parent.Find(name);
            if(child==null){var go=new GameObject(name);go.transform.SetParent(parent,false);child=go.transform;}
            var renderer=child.GetComponent<SpriteRenderer>();
            if(renderer==null)renderer=child.gameObject.AddComponent<SpriteRenderer>();
            renderer.sprite=sprite;renderer.drawMode=SpriteDrawMode.Sliced;
            renderer.size=new Vector2(width,height);renderer.color=color;renderer.sortingOrder=order;
            return renderer;
        }
        public static string Apply()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play Mode first");
            var frameSprite=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/SB/Art/Sprites/UI/CombatHealthFrame.png");
            var fillSprite=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/SB/Art/Sprites/UI/CombatHealthFill.png");
            if(frameSprite==null || fillSprite==null)
                throw new InvalidOperationException("Combat health sprites are missing");
            foreach(string path in ShipPaths)
            {
                Backup(path);
                var root=PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var health=root.GetComponentInChildren<EntityHealth>(true);
                    var hull=root.GetComponentsInChildren<SpriteRenderer>(true).First(r=>r.name.Trim()=="Visual");
                    bool enemy=path.Contains("EnemyShips");
                    bool main=path.EndsWith("TestMainShip.prefab");
                    if(enemy) hull.color=new Color(1f,.64f,.47f,1f);
                    var feedback=root.GetComponent<ShipHullFeedback>();
                    if(feedback==null)feedback=root.AddComponent<ShipHullFeedback>();
                    var so=new SerializedObject(feedback);
                    var existingBar=so.FindProperty("healthBar").objectReferenceValue as GameObject;
                    var barRoot=existingBar!=null?existingBar.transform:root.transform.Find("HullCondition");
                    if(barRoot==null)
                    {
                        var go=new GameObject("HullCondition");
                        barRoot=go.transform;
                        barRoot.SetParent(root.transform,false);
                        Bounds bounds=hull.bounds;
                        barRoot.position=new Vector3(bounds.center.x,bounds.min.y-.06f,barRoot.position.z);
                    }
                    Vector3 parentScale=barRoot.parent.lossyScale;
                    barRoot.localScale=new Vector3(1f/Mathf.Abs(parentScale.x),1f/Mathf.Abs(parentScale.y),barRoot.localScale.z);
                    var existingTrack=barRoot.Find("Track")?.GetComponent<SpriteRenderer>();
                    Vector2 frameSize=existingTrack!=null?existingTrack.size:new Vector2(.76f,.068f);
                    Vector4 border=frameSprite.border/frameSprite.pixelsPerUnit;
                    Vector2 fillSize=frameSize-new Vector2(border.x+border.z,border.y+border.w);
                    Bar(barRoot,"Track",frameSprite,Color.white,0,frameSize.x,frameSize.y);
                    var fill=Bar(barRoot,"Fill",fillSprite,new Color(.22f,.78f,.62f),1,fillSize.x,fillSize.y);
                    var barSorting=barRoot.GetComponent<SortingGroup>();
                    if(barSorting==null)barSorting=barRoot.gameObject.AddComponent<SortingGroup>();
                    var hullSorting=hull.GetComponentInParent<SortingGroup>(true);
                    bool useHullGroup=hullSorting!=null && !barRoot.IsChildOf(hullSorting.transform);
                    barSorting.sortingLayerID=useHullGroup?hullSorting.sortingLayerID:hull.sortingLayerID;
                    barSorting.sortingOrder=useHullGroup?hullSorting.sortingOrder:hull.sortingOrder;
                    foreach(var renderer in barRoot.GetComponentsInChildren<SpriteRenderer>(true))renderer.sortingLayerID=hull.sortingLayerID;
                    Ref(so,"health",health);Ref(so,"hull",hull);Ref(so,"healthFill",fill);Ref(so,"healthBar",barRoot.gameObject);
                    Ref(so,"healthBarSorting",barSorting);
                    so.FindProperty("barWidth").floatValue=fillSize.x;
                    so.FindProperty("barHeight").floatValue=fillSize.y;
                    so.FindProperty("alwaysShowHealth").boolValue=main;
                    so.ApplyModifiedProperties();
                    PrefabUtility.SaveAsPrefabAsset(root,path);
                }
                finally{PrefabUtility.UnloadPrefabContents(root);}
            }
            const string projectilePath="Assets/SB/Prefabs/Projectiles/NormalProjectile.prefab";
            Backup(projectilePath);
            var projectile=PrefabUtility.LoadPrefabContents(projectilePath);
            try
            {
                projectile.transform.localScale=Vector3.one*.72f;
                foreach(var trail in projectile.GetComponentsInChildren<TrailRenderer>(true))
                {
                    trail.time=.14f;trail.widthMultiplier=.045f;
                    var gradient=new Gradient();
                    gradient.SetKeys(
                        new[]{new GradientColorKey(new Color(.86f,.78f,.61f),0f),new GradientColorKey(new Color(.58f,.67f,.69f),1f)},
                        new[]{new GradientAlphaKey(.5f,0f),new GradientAlphaKey(0f,1f)});
                    trail.colorGradient=gradient;
                }
                PrefabUtility.SaveAsPrefabAsset(projectile,projectilePath);
            }
            finally{PrefabUtility.UnloadPrefabContents(projectile);}
            AssetDatabase.SaveAssets();
            return "Visual-only feedback added to 8 ship prefabs; projectile smoke trail shortened. Original prefabs backed up under QA.";
        }
    }
}
