using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using SB.Scripts;

public static class RefineShipSubmersion
{
    static readonly string[] Folders = { "Assets/SB/Prefabs/PlayerShips", "Assets/SB/Prefabs/EnemyShips", "Assets/SB/Content/Bounty/Prefabs" };

    public static async Task<string> DayPreview()
    {
        if (!Application.isPlaying) throw new InvalidOperationException("Play Mode required.");
        Application.runInBackground = true;
        Time.timeScale = 1f;
        UnityEngine.Object.FindFirstObjectByType<GameFlowManager>().StartStage();
        await Task.Delay(4500);
        Time.timeScale = 0f;
        await Task.Delay(100);
        return "Paused actual day gameplay for visual inspection. Active ships: "
            + UnityEngine.Object.FindObjectsByType<Ship>(FindObjectsSortMode.None).Length;
    }

    public static async Task<string> NightPreview()
    {
        Application.runInBackground = true;
        Time.timeScale = 1f;
        var pursuit = UnityEngine.Object.FindFirstObjectByType<SB.Scripts.Bounty.BountyPursuitController>();
        if (pursuit.IsActive) pursuit.ReturnToFarming();
        await Task.Delay(100);
        if (!pursuit.Enter(1)) throw new InvalidOperationException("Could not enter pursuit.");
        double until = EditorApplication.timeSinceStartup + 12;
        while (pursuit.State != SB.Scripts.Bounty.PursuitState.Chasing && EditorApplication.timeSinceStartup < until)
            await Task.Delay(30);
        await Task.Delay(500);
        Time.timeScale = 0f;
        await Task.Delay(100);
        return "Paused actual night pursuit for visual inspection. Active ships: "
            + UnityEngine.Object.FindObjectsByType<Ship>(FindObjectsSortMode.None).Length;
    }

    public static string Apply()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Stop Play Mode before authoring.");
        var quad = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/SB/Art/Sprites/Effects/ShipWaterContactQuad.png");
        var contactMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/SB/Art/Materials/Sea/ShipWaterContact.mat");
        contactMaterial.SetFloat("_ShadowOpacity", .18f);
        EditorUtility.SetDirty(contactMaterial);
        int count = 0;
        var report = new StringBuilder();
        foreach (var path in AssetDatabase.FindAssets("t:Prefab", Folders).Select(AssetDatabase.GUIDToAssetPath))
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset.GetComponent<Ship>() == null) continue;
            var sourceHull = asset.GetComponentInChildren<Animator>(true)?.GetComponent<SpriteRenderer>();
            if (sourceHull == null || sourceHull.sharedMaterial.shader.name != "Fleet/Ship Cloth Waterline") continue;
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var hull = root.GetComponentInChildren<Animator>(true).GetComponent<SpriteRenderer>();
                var owner = root.GetComponent<Ship>();
                // Author once from actual painted hull pixels. No runtime image scanning or auto-correction.
                float draft = path.Contains("TransportMainShip") || path.EndsWith("/MainPirate.prefab") ? .09f : .065f;
                float bottom = OpaqueBottom(hull.sprite);
                float surfaceWorldY = hull.transform.TransformPoint(new Vector3(0f, bottom, 0f)).y + draft;
                float surfaceOwnerY = root.transform.InverseTransformPoint(new Vector3(root.transform.position.x, surfaceWorldY, root.transform.position.z)).y;
                var contact = root.GetComponentInChildren<ShipWaterContact>(true);
                if (contact == null)
                {
                    var go = new GameObject("ShipWaterContact");
                    go.transform.SetParent(root.transform, false);
                    var renderer = go.AddComponent<SpriteRenderer>();
                    renderer.sprite = quad;
                    renderer.drawMode = SpriteDrawMode.Sliced;
                    renderer.size = new Vector2(hull.bounds.size.x * .78f / Mathf.Abs(root.transform.lossyScale.x), .26f / Mathf.Abs(root.transform.lossyScale.y));
                    renderer.sharedMaterial = contactMaterial;
                    renderer.sortingLayerID = hull.sortingLayerID;
                    renderer.sortingOrder = hull.sortingOrder - 3;
                    go.transform.position = new Vector3(hull.bounds.center.x, surfaceWorldY, hull.transform.position.z);
                    contact = go.AddComponent<ShipWaterContact>();
                    var initial = new SerializedObject(contact);
                    initial.FindProperty("owner").objectReferenceValue = owner;
                    initial.FindProperty("contactRenderer").objectReferenceValue = renderer;
                    initial.ApplyModifiedPropertiesWithoutUndo();
                }
                var data = new SerializedObject(contact);
                data.FindProperty("hullRenderer").objectReferenceValue = hull;
                data.FindProperty("surfaceLocalY").floatValue = surfaceOwnerY;
                data.FindProperty("contactTintDepth").floatValue = .055f;
                data.FindProperty("edgeFadeDepth").floatValue = .025f;
                data.FindProperty("surfaceWaveHeight").floatValue = .008f;
                data.FindProperty("waterTint").colorValue = new Color(.2f, .52f, .57f, .55f);
                data.ApplyModifiedPropertiesWithoutUndo();
                var contactRenderer = (SpriteRenderer)data.FindProperty("contactRenderer").objectReferenceValue;
                // Its lower broken arc touches the hull waterline; the shadow remains behind the hull.
                var position = contact.transform.position;
                position.y = surfaceWorldY + contactRenderer.bounds.size.y * .24f;
                contact.transform.position = position;
                foreach (var wake in root.GetComponentsInChildren<ShipWakeEffect>(true))
                {
                    var wakePosition = wake.transform.position;
                    wakePosition.y = surfaceWorldY + .01f;
                    wake.transform.position = wakePosition;
                }
                PrefabUtility.SaveAsPrefabAsset(root, path);
                report.AppendLine($"{root.name}: bottom={bottom:F4}, waterline(owner)={surfaceOwnerY:F4}, draft(world)={draft:F3}");
                count++;
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        AssetDatabase.SaveAssets();
        return $"Authored {count} hull surfaces, ripple and wake heights.\n" + report;
    }

    public static string Inspect()
    {
        var result = new StringBuilder();
        foreach (var path in AssetDatabase.FindAssets("t:Prefab", Folders).Select(AssetDatabase.GUIDToAssetPath))
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var contact = root.GetComponentInChildren<ShipWaterContact>(true);
            if (contact == null) continue;
            var hull = root.GetComponentInChildren<Animator>(true).GetComponent<SpriteRenderer>();
            var sprite = hull.sprite;
            var material = hull.sharedMaterial;
            float bottom = OpaqueBottom(sprite);
            float waterY = material.HasProperty("_Waterline") ? material.GetFloat("_Waterline") : 0;
            result.AppendLine($"{path}: sprite={sprite.name} source={AssetDatabase.GetAssetPath(sprite.texture)} bounds={sprite.bounds} opaqueBottom={bottom:F4} oldLine={waterY:F4} visualPos={hull.transform.localPosition} scale={hull.transform.lossyScale} contactOwnerPos={root.transform.InverseTransformPoint(contact.transform.position)} contactSize={contact.GetComponent<SpriteRenderer>().bounds.size}");
        }
        return result.ToString();
    }

    static float OpaqueBottom(Sprite sprite)
    {
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            ImageConversion.LoadImage(texture, File.ReadAllBytes(AssetDatabase.GetAssetPath(sprite.texture)));
            var pixels = texture.GetPixels32();
            var rect = sprite.rect;
            for (int y = 0; y < rect.height; y++)
            {
                int count = 0;
                for (int x = 0; x < rect.width; x++)
                    if (pixels[((int)rect.y + y) * texture.width + (int)rect.x + x].a > 100) count++;
                if (count >= Mathf.Max(3, (int)(rect.width * .02f)))
                    return (y - sprite.pivot.y) / sprite.pixelsPerUnit;
            }
            throw new InvalidOperationException("Empty ship sprite: " + sprite.name);
        }
        finally { UnityEngine.Object.DestroyImmediate(texture); }
    }
}
