using System;
using System.Linq;
using System.Text;
using SB.Scripts;
using SB.Scripts.Bounty;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RefineBountyPursuit
{
    const string Folder = "Assets/SB/Content/Bounty";
    public static string Validate()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Expected Edit Mode");
        var env = UnityEngine.Object.FindFirstObjectByType<BountyNightEnvironment>();
        var so = new SerializedObject(env);
        var shaders = new[]{"Fleet/Cartoon Sea", "Fleet/Pursuit Wake", "Fleet/Ship Water Contact"};
        var errors = shaders.SelectMany(n=>ShaderUtil.GetShaderMessages(Shader.Find(n))).ToArray();
        if (errors.Length > 0) throw new InvalidOperationException(string.Join(";", errors.Select(e=>e.message)));
        string[] names = {"MainPirate", "PursuitDefender", "PursuitInterceptor", "PursuitRaider", "PursuitSmoke"};
        foreach (var name in names)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/Prefabs/"+name+".prefab");
            int missing = prefab.GetComponentsInChildren<Transform>(true).Sum(t=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject));
            if (missing != 0) throw new InvalidOperationException("Missing script: "+name);
        }
        var director = UnityEngine.Object.FindFirstObjectByType<StageEncounterDirector>();
        var root = (Transform)new SerializedObject(director).FindProperty("enemyFleetRoot").objectReferenceValue;
        if (!Mathf.Approximately(root.localPosition.x,3.884f)) throw new InvalidOperationException("Enemy entrance changed");
        EditorSceneManager.SaveScene(env.gameObject.scene);
        return $"Edit Mode; 3 shaders without errors; 5 prefabs without missing scripts; sea speed={so.FindProperty("seaFlowSpeed").floatValue}, wake speed={so.FindProperty("wakeMotionMultiplier").floatValue}, sea references={so.FindProperty("seaRenderers").arraySize}; shared camera={Camera.main.orthographicSize}; enemy root={root.localPosition}; scene saved.";
    }
    public static string Apply()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Stop Play Mode before authoring.");
        var env = UnityEngine.Object.FindFirstObjectByType<BountyNightEnvironment>();
        if (env == null) throw new InvalidOperationException("Open SampleScene first.");
        Material wake = Material("NightWake", Shader.Find("Fleet/Pursuit Wake"));
        wake.SetFloat("_Desaturation", .85f);
        Material contact = Material("NightWaterContact", Shader.Find("Fleet/Ship Water Contact"));
        contact.SetColor("_ShadowColor", new Color(.01f, .025f, .045f, 1));
        contact.SetColor("_FoamColor", new Color(.27f, .36f, .46f, 1));
        contact.SetFloat("_ShadowOpacity", .18f);
        contact.SetFloat("_FoamOpacity", .12f);
        var so = new SerializedObject(env);
        so.FindProperty("nightWakeMaterial").objectReferenceValue = wake;
        so.FindProperty("nightWaterContactMaterial").objectReferenceValue = contact;
        so.FindProperty("wakeTint").colorValue = new Color(.48f, .60f, .70f, .65f);
        so.FindProperty("wakeMotionMultiplier").floatValue = 2.8f;
        so.FindProperty("seaFlowSpeed").floatValue = 8f;
        so.FindProperty("accelerationSeconds").floatValue = .45f;
        var seas = env.GetComponentsInChildren<SpriteRenderer>(true).Where(r=>r.sharedMaterial?.shader.name=="Fleet/Cartoon Sea").ToArray();
        var seaArray = so.FindProperty("seaRenderers");
        seaArray.arraySize = seas.Length;
        for (int i=0;i<seas.Length;i++) seaArray.GetArrayElementAtIndex(i).objectReferenceValue=seas[i];
        so.ApplyModifiedPropertiesWithoutUndo();
        foreach (var layer in env.GetComponentsInChildren<ParallaxLayer>(true))
        {
            var data = new SerializedObject(layer);
            data.FindProperty("scrollSpeed").floatValue = layer.name.Contains("Island") ? 1.2f : layer.name.Contains("Sky") ? .144f : 0f;
            data.FindProperty("idleScrollSpeed").floatValue = 0f;
            data.FindProperty("dontCare").boolValue = false;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
        string[] names = {"MainPirate", "PursuitDefender", "PursuitInterceptor", "PursuitRaider", "PursuitSmoke"};
        float[] sizes = {1.9f, 1.65f, 1.55f, 1.6f, 1.6f};
        for (int i=0;i<names.Length;i++)
        {
            string path = Folder + "/Prefabs/" + names[i] + ".prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var animator = root.GetComponentInChildren<Animator>(true);
                var hull = animator.GetComponent<SpriteRenderer>();
                hull.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/SB/Art/Sprites/Ships/Pursuit/"+names[i]+".png");
                hull.transform.localScale = new Vector3(sizes[i], sizes[i], 1);
                foreach (var water in root.GetComponentsInChildren<ShipWakeEffect>(true))
                {
                    var position = water.transform.localPosition;
                    position.y = -.3f * sizes[i];
                    water.transform.localPosition = position;
                    water.transform.localScale = new Vector3(i==0 ? 1.45f : 1.15f, i==0 ? .75f : .7f, 1);
                }
                foreach (var r in root.GetComponentsInChildren<SpriteRenderer>(true).Where(r=>r.sharedMaterial?.shader.name=="Fleet/Ship Water Contact"))
                {
                    var position = r.transform.localPosition;
                    position.y = -.3f * sizes[i];
                    r.transform.localPosition = position;
                }
                var label = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name=="MainPirateLabel");
                if (label!=null) label.localPosition = new Vector3(0,.84f,0);
                PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        EditorUtility.SetDirty(wake);
        EditorUtility.SetDirty(contact);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(env.gameObject.scene);
        EditorSceneManager.SaveScene(env.gameObject.scene);
        return $"Updated 5 pursuit prefabs; assigned {seas.Length} night sea renderers, wake/contact materials and layer speeds. Enemy fleet entrance transforms untouched.";
    }

    static Material Material(string name, Shader shader)
    {
        if (shader == null) throw new InvalidOperationException("Shader missing: " + name);
        string path = Folder+"/Materials/"+name+".mat";
        var value = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (value == null) { value = new Material(shader); value.name=name; AssetDatabase.CreateAsset(value,path); }
        return value;
    }
    public static string Inspect()
    {
        var output = new StringBuilder();
        output.AppendLine($"Scene: {EditorSceneManager.GetActiveScene().path}, playing={Application.isPlaying}");
        foreach (var path in new[] {Folder + "/Prefabs/MainPirate.prefab", Folder + "/Prefabs/PursuitDefender.prefab", Folder + "/Prefabs/PursuitInterceptor.prefab", "Assets/SB/Prefabs/EnemyShips/EnemyGunship.prefab", "Assets/SB/Prefabs/EnemyShips/EnemyIroncladDefender.prefab", "Assets/SB/Prefabs/PlayerShips/TransportMainShip.prefab"})
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            output.AppendLine(path);
            foreach (var renderer in prefab.GetComponentsInChildren<SpriteRenderer>(true).Where(r=>r.name=="Visual" || r.sharedMaterial?.shader.name=="Fleet/Ship Cloth Waterline" || r.GetComponent<ShipWakeEffect>()!=null))
                output.AppendLine($"  {renderer.name} scale={renderer.transform.lossyScale} sprite={renderer.sprite?.bounds.size} asset={AssetDatabase.GetAssetPath(renderer.sprite)} material={renderer.sharedMaterial?.name} pos={renderer.transform.localPosition}");
        }
        var environment = UnityEngine.Object.FindFirstObjectByType<BountyNightEnvironment>();
        output.AppendLine("Environment: " + environment?.name);
        if (environment != null)
        foreach (var layer in environment.GetComponentsInChildren<ParallaxLayer>(true))
        {
            var s = new SerializedObject(layer);
            output.AppendLine($"Layer {layer.name} speed={s.FindProperty("scrollSpeed").floatValue}");
        }
        return output.ToString();
    }
}
