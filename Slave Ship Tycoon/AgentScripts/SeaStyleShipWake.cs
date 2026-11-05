using System;
using System.Linq;
using System.Text;
using SB.Scripts;
using UnityEditor;
using UnityEngine;

public static class SeaStyleShipWake
{
    const string DayPath = "Assets/SB/Art/Materials/Sea/ShipSailingWake.mat";
    const string NightPath = "Assets/SB/Content/Bounty/Materials/NightWake.mat";
    static readonly string[] Folders = { "Assets/SB/Prefabs/PlayerShips", "Assets/SB/Prefabs/EnemyShips", "Assets/SB/Content/Bounty/Prefabs" };

    public static string Apply()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Stop Play Mode before authoring.");
        AssetDatabase.Refresh();
        var shader = Shader.Find("Fleet/Pursuit Wake");
        if (shader == null || ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("Wake shader failed.");
        var day = AssetDatabase.LoadAssetAtPath<Material>(DayPath);
        if (day == null) { day = new Material(shader); AssetDatabase.CreateAsset(day, DayPath); }
        day.shader = shader;
        day.SetColor("_CrestColor", new Color(.55f,.80f,.82f));
        day.SetColor("_FoamColor", new Color(.78f,.91f,.91f));
        day.SetFloat("_Opacity", .9f);
        day.SetFloat("_Thickness", .032f);
        day.SetFloat("_Breakup", .4f);
        var night = AssetDatabase.LoadAssetAtPath<Material>(NightPath);
        night.shader = shader;
        // Environment tint supplies the night attenuation; retain the sea's crest palette here.
        night.CopyPropertiesFromMaterial(day);
        EditorUtility.SetDirty(day);
        EditorUtility.SetDirty(night);
        var quad = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/SB/Art/Sprites/Effects/ShipWaterContactQuad.png");
        var old = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/SB/Art/Sprites/Effects/ShipWaterWake_Right.png");
        int count = 0;
        foreach (var path in AssetDatabase.FindAssets("t:Prefab", Folders).Select(AssetDatabase.GUIDToAssetPath))
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset.GetComponentsInChildren<ShipWakeEffect>(true).Length == 0) continue;
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                foreach (var wake in root.GetComponentsInChildren<ShipWakeEffect>(true))
                {
                    var data = new SerializedObject(wake);
                    var main = (SpriteRenderer)data.FindProperty("wakeRenderer").objectReferenceValue;
                    Configure(main, quad, old, day);
                    main.sortingOrder = -2; // Water belongs behind the illustrated hull.
                    var foam = data.FindProperty("trailingFoam");
                    for (int i = 0; i < foam.arraySize; i++)
                        Configure((SpriteRenderer)foam.GetArrayElementAtIndex(i).objectReferenceValue, quad, old, day);
                    if (path.Contains("/Bounty/"))
                    {
                        var travel = data.FindProperty("foamTravelLocalOffset").vector2Value;
                        travel.x = -Mathf.Abs(travel.x);
                        data.FindProperty("foamTravelLocalOffset").vector2Value = travel;
                        var start = data.FindProperty("foamStartLocalPosition").vector2Value;
                        start.x = -Mathf.Abs(start.x);
                        data.FindProperty("foamStartLocalPosition").vector2Value = start;
                    }
                    data.ApplyModifiedPropertiesWithoutUndo();
                    count++;
                }
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        AssetDatabase.SaveAssets();
        return $"Applied sea-style bow crests and detached wavelets to {count} ship prefabs. Original wake dimensions/transforms/animation retained; water sorts behind hulls. Pursuit foam trails left behind right-facing hulls.";
    }

    static void Configure(SpriteRenderer renderer, Sprite quad, Sprite old, Material material)
    {
        if (renderer == null) return;
        var authoredScale = renderer.transform.localScale;
        // Preserve authored physical dimensions without scaling the wake's children or travel path.
        if (renderer.sprite == old) renderer.size = old.bounds.size;
        else if (renderer.sprite != quad) throw new InvalidOperationException("Unexpected wake sprite: " + renderer.name);
        renderer.sprite = quad;
        renderer.drawMode = SpriteDrawMode.Sliced;
        // Unity rescales the Transform when switching from Simple to Sliced.
        renderer.transform.localScale = authoredScale;
        renderer.sharedMaterial = material;
    }

    public static string Validate()
    {
        var shader = Shader.Find("Fleet/Pursuit Wake");
        if (ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("Wake shader errors");
        int count = 0;
        foreach (var path in AssetDatabase.FindAssets("t:Prefab", Folders).Select(AssetDatabase.GUIDToAssetPath))
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            foreach (var wake in root.GetComponentsInChildren<ShipWakeEffect>(true))
            {
                var data = new SerializedObject(wake);
                var main = (SpriteRenderer)data.FindProperty("wakeRenderer").objectReferenceValue;
                if (main.drawMode != SpriteDrawMode.Sliced || main.sprite.name != "ShipWaterContactQuad" || main.sharedMaterial.shader != shader)
                    throw new InvalidOperationException("Invalid wake: " + path);
                if (path.Contains("/Bounty/") && data.FindProperty("foamTravelLocalOffset").vector2Value.x >= 0)
                    throw new InvalidOperationException("Forward trailing foam: " + path);
                count++;
            }
        }
        return $"PASS: {count} ship prefabs, full-rect wave surfaces, materials, pursuit trailing direction; shader compiles.";
    }
}
