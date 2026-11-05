using System;
using System.Linq;
using System.Text;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using SB.Scripts;
using SB.Scripts.Bounty;
using SB.Scripts.Projectiles;
using SB.Scripts.AttackCompo;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class AlignBountyMuzzles
{
    const string Folder = "Assets/SB/Content/Bounty";
    static readonly string[] Names = {"MainPirate", "PursuitDefender", "PursuitInterceptor", "PursuitRaider", "PursuitSmoke"};
    // Port centers measured in the approved 1536 x 1024 artwork, from the top left.
    static readonly Vector2[] PortPixels = {new Vector2(87,545),new Vector2(166,608),new Vector2(124,537),new Vector2(192,605),new Vector2(205,451)};
    static readonly float[] PortAngles = {170f,170f,170f,170f,138f};
    public static string PreviewBefore() => RenderPorts("06-Muzzle-Before.png");
    public static string PreviewAfter() => RenderPorts("07-Muzzle-Aligned.png");
    static string RenderPorts(string filename)
    {
        var scene=EditorSceneManager.NewPreviewScene();
        var material=new Material(Shader.Find("Sprites/Default"));
        var target=new RenderTexture(1920,400,24);
        var previous=RenderTexture.active;
        Texture2D image=null;
        Camera camera=null;
        try
        {
            var cameraObject=new GameObject("Muzzle QA Camera");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cameraObject,scene);
            camera=cameraObject.AddComponent<Camera>();
            camera.scene=scene;
            camera.transform.position=new Vector3(0,0,-10);
            camera.orthographic=true;camera.orthographicSize=1.1f;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.10f,.14f,.19f,1);
            camera.targetTexture=target;
            for(int i=0;i<Names.Length;i++)
            {
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/Prefabs/"+Names[i]+".prefab");
                var source=prefab.GetComponentInChildren<Animator>(true).GetComponent<SpriteRenderer>();
                var go=new GameObject(Names[i]);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go,scene);
                var renderer=go.AddComponent<SpriteRenderer>();
                renderer.sprite=source.sprite;renderer.sharedMaterial=source.sharedMaterial;
                go.transform.position=new Vector3((i-2)*2f,0,0);
                go.transform.localScale=source.transform.localScale;
                var muzzle=prefab.GetComponentsInChildren<Transform>(true).First(t=>t.name=="ShootPos");
                var local=source.transform.InverseTransformPoint(muzzle.position);
                var center=go.transform.TransformPoint(local);
                DrawLine(go.transform,material,center+Vector3.left*.045f,center+Vector3.right*.045f);
                DrawLine(go.transform,material,center+Vector3.down*.045f,center+Vector3.up*.045f);
            }
            camera.Render();
            RenderTexture.active=target;
            image=new Texture2D(1920,400,TextureFormat.RGBA32,false);
            image.ReadPixels(new Rect(0,0,1920,400),0,0);image.Apply();
            string folder=Path.GetFullPath("Artifacts/BountyPursuit");Directory.CreateDirectory(folder);
            string path=Path.Combine(folder,filename);File.WriteAllBytes(path,image.EncodeToPNG());
            return path;
        }
        finally
        {
            RenderTexture.active=previous;
            if(camera!=null)camera.targetTexture=null;
            if(image!=null)UnityEngine.Object.DestroyImmediate(image);
            UnityEngine.Object.DestroyImmediate(target);UnityEngine.Object.DestroyImmediate(material);
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }
    static void DrawLine(Transform parent,Material material,Vector3 start,Vector3 end)
    {
        var go=new GameObject("Actual fire point");go.transform.SetParent(parent,false);
        var line=go.AddComponent<LineRenderer>();line.sharedMaterial=material;line.positionCount=2;
        start.z=end.z=-.1f;line.SetPositions(new[]{start,end});line.startWidth=line.endWidth=.012f;
        line.startColor=line.endColor=Color.green;line.sortingOrder=1000;
    }
    public static Vector3 PortPosition(Sprite sprite, int index) => new Vector3(
        (PortPixels[index].x-sprite.pivot.x)/sprite.pixelsPerUnit,
        (sprite.rect.height-PortPixels[index].y-sprite.pivot.y)/sprite.pixelsPerUnit,0);

    public static string Apply()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Stop Play Mode first.");
        var output = new StringBuilder();
        for(int i=0;i<Names.Length;i++)
        {
            string path=Folder+"/Prefabs/"+Names[i]+".prefab";
            var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                var hull=root.GetComponentInChildren<Animator>(true).GetComponent<SpriteRenderer>();
                var position=PortPosition(hull.sprite,i);
                var rotation=Quaternion.Euler(0,0,PortAngles[i]);
                int count=0;
                foreach(var attack in root.GetComponentsInChildren<Base_ShipAttackCompo>(true))
                {
                    var so=new SerializedObject(attack);
                    var array=so.FindProperty("firePoints");
                    var single=so.FindProperty("firePoint");
                    Transform[] points=array!=null ? Enumerable.Range(0,array.arraySize).Select(n=>array.GetArrayElementAtIndex(n).objectReferenceValue as Transform).ToArray()
                        : single!=null ? new[]{single.objectReferenceValue as Transform} : Array.Empty<Transform>();
                    foreach(var point in points)
                    {
                        if(point==null || point.parent!=hull.transform) throw new InvalidOperationException("Unexpected fire point hierarchy: "+Names[i]);
                        point.localPosition=position;
                        point.localRotation=rotation;
                        count++;
                    }
                }
                foreach(var vfx in root.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="MuzzleVfx"))
                {
                    if(vfx.parent!=hull.transform) throw new InvalidOperationException("Unexpected muzzle hierarchy");
                    vfx.localPosition=position;
                    vfx.localRotation=rotation;
                    var scale=vfx.localScale;
                    vfx.localScale=new Vector3(Mathf.Abs(scale.x),Mathf.Abs(scale.y),Mathf.Abs(scale.z));
                }
                var loaded=root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name=="LoadedHarpoon");
                if(loaded!=null)
                {
                    var sprite=loaded.GetComponent<SpriteRenderer>();
                    sprite.flipX=sprite.flipY=false;
                    loaded.localScale=Vector3.one*.28f;
                    loaded.localRotation=rotation;
                    var bounds=sprite.sprite.bounds;
                    var tip=new Vector3(bounds.min.x+bounds.size.x*.79f,bounds.max.y-bounds.size.y*.47f,0);
                    loaded.localPosition=position+rotation*Vector3.right*.04f-rotation*(tip*.28f);
                    RetargetLoadedHarpoon(loaded);
                }
                if(i==0)
                {
                    hull.transform.localScale=new Vector3(1.9f,1.9f,1);
                    foreach(var water in root.GetComponentsInChildren<SB.Scripts.ShipWakeEffect>(true))
                    {
                        var p=water.transform.localPosition;p.y=-.57f;water.transform.localPosition=p;
                        water.transform.localScale=new Vector3(1.45f,.75f,1);
                    }
                    foreach(var renderer in root.GetComponentsInChildren<SpriteRenderer>(true).Where(r=>r.sharedMaterial?.shader.name=="Fleet/Ship Water Contact"))
                    {
                        var p=renderer.transform.localPosition;p.y=-.57f;renderer.transform.localPosition=p;
                    }
                    var label=root.GetComponentsInChildren<Transform>(true).First(t=>t.name=="MainPirateLabel");
                    label.localPosition=new Vector3(0,.84f,0);
                }
                PrefabUtility.SaveAsPrefabAsset(root,path);
                output.AppendLine($"{Names[i]}: {count} fire point(s), port pixel={PortPixels[i]}, local={position}");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        AssetDatabase.SaveAssets();
        return output.ToString();
    }

    static void RetargetLoadedHarpoon(Transform loaded)
    {
        const string sourceFolder="Assets/SB/Animations/Ships/Enemies/EnemyHarpoonRaider/EnemyHarpoonRaider_";
        var xBinding=EditorCurveBinding.FloatCurve("LoadedHarpoon",typeof(Transform),"m_LocalPosition.x");
        var yBinding=EditorCurveBinding.FloatCurve("LoadedHarpoon",typeof(Transform),"m_LocalPosition.y");
        var idle=AssetDatabase.LoadAssetAtPath<AnimationClip>(sourceFolder+"Idle.anim");
        float originalRest=AnimationUtility.GetEditorCurve(idle,xBinding).Evaluate(0);
        Vector3 axis=loaded.localRotation*Vector3.right;
        float scaleRatio=loaded.localScale.x/.72f;
        foreach(string state in new[]{"Idle","Move","Attack","Dead"})
        {
            var source=AssetDatabase.LoadAssetAtPath<AnimationClip>(sourceFolder+state+".anim");
            var target=AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder+"/Animations/PursuitRaider_"+state+".anim");
            var curve=AnimationUtility.GetEditorCurve(source,xBinding);
            AnimationUtility.SetEditorCurve(target,xBinding,MapCurve(curve,loaded.localPosition.x,originalRest,axis.x*scaleRatio));
            AnimationUtility.SetEditorCurve(target,yBinding,MapCurve(curve,loaded.localPosition.y,originalRest,axis.y*scaleRatio));
            EditorUtility.SetDirty(target);
        }
    }

    static AnimationCurve MapCurve(AnimationCurve source,float rest,float originalRest,float multiplier)
    {
        var keys=source.keys;
        for(int i=0;i<keys.Length;i++)
        {
            keys[i].value=rest+(keys[i].value-originalRest)*multiplier;
            keys[i].inTangent*=multiplier;keys[i].outTangent*=multiplier;
        }
        return new AnimationCurve(keys){preWrapMode=source.preWrapMode,postWrapMode=source.postWrapMode};
    }

    public static async Task<string> VerifyRuntime()
    {
        if(!Application.isPlaying)throw new InvalidOperationException("Enter Play Mode first");
        Application.runInBackground=true;Time.timeScale=1;
        await Task.Delay(500);
        var pursuit=UnityEngine.Object.FindFirstObjectByType<BountyPursuitController>();
        if(pursuit.IsActive){pursuit.ReturnToFarming();await Task.Delay(200);}
        if(!pursuit.Enter(1))throw new InvalidOperationException("Pursuit entry failed");
        double deadline=EditorApplication.timeSinceStartup+12;
        while(pursuit.State!=PursuitState.Chasing && EditorApplication.timeSinceStartup<deadline)await Task.Delay(30);
        var enemies=UnityEngine.Object.FindObjectsByType<Enemy>(FindObjectsSortMode.None);
        if(enemies.Length!=5)throw new InvalidOperationException("Expected five pirate ships");
        var observed=new HashSet<string>();var flights=new HashSet<string>();
        const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
        var muzzleField=typeof(ShipMuzzleEffect).GetField("muzzle",flags);
        var startField=typeof(BaseProjectile).GetField("pathStartPosition",flags);
        int checkedFlights=0,loadedFrames=0,unloadedFrames=0;
        for(int frame=0;frame<100;frame++)
        {
            foreach(var enemy in enemies)
            {
                var hull=enemy.GetComponentInChildren<Animator>(true).GetComponent<SpriteRenderer>();
                int index=Array.FindIndex(Names,n=>enemy.name.StartsWith(n));
                var point=enemy.GetComponentsInChildren<Transform>(true).First(t=>t.name=="ShootPos");
                if(Vector3.Distance(hull.transform.InverseTransformPoint(point.position),PortPosition(hull.sprite,index))>.00001f)
                    throw new InvalidOperationException("Animated muzzle drift: "+enemy.name);
                var legacy=enemy.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name=="MuzzleVfx");
                if(legacy!=null && Vector3.Distance(legacy.position,point.position)>.00001f)
                    throw new InvalidOperationException("Legacy muzzle drift: "+enemy.name);
                if(index==0 && !Mathf.Approximately(hull.transform.localScale.x,1.9f))throw new InvalidOperationException("Main pirate size changed");
                if(index==3)
                {
                    var loaded=enemy.GetComponentsInChildren<Transform>(true).First(t=>t.name=="LoadedHarpoon");
                    var renderer=loaded.GetComponent<SpriteRenderer>();
                    var bounds=renderer.sprite.bounds;
                    var tip=new Vector3(bounds.min.x+bounds.size.x*.79f,bounds.max.y-bounds.size.y*.47f,0);
                    var axis=loaded.localRotation*Vector3.right;
                    var relative=hull.transform.InverseTransformPoint(loaded.TransformPoint(tip))-point.localPosition;
                    float along=Vector3.Dot(relative,axis);
                    float sideways=(relative-axis*along).magnitude;
                    if(sideways>.001f || along<.015f || along>.045f)throw new InvalidOperationException("Loaded round leaves barrel during animation: "+relative);
                    if(renderer.enabled)loadedFrames++;else unloadedFrames++;
                }
            }
            foreach(var effect in UnityEngine.Object.FindObjectsByType<ShipMuzzleEffect>(FindObjectsSortMode.None))
            {
                var point=muzzleField.GetValue(effect) as Transform;
                var owner=point!=null ? point.GetComponentInParent<Enemy>() : null;
                if(owner==null || !enemies.Contains(owner))continue;
                if(Vector3.Distance(effect.transform.position,point.position)>.035f)throw new InvalidOperationException("Pooled muzzle detached");
                observed.Add(owner.name);
            }
            foreach(var projectile in UnityEngine.Object.FindObjectsByType<BaseProjectile>(FindObjectsSortMode.None))
            {
                if(projectile.IntendedTarget==null || projectile.IntendedTarget is Enemy)continue;
                string key=projectile.GetInstanceID()+":"+projectile.FlightGeneration;
                if(!flights.Add(key))continue;
                Vector3 origin=(Vector3)startField.GetValue(projectile);
                float distance=enemies.Min(e=>Vector3.Distance(origin,e.GetComponentsInChildren<Transform>(true).First(t=>t.name=="ShootPos").position));
                if(distance>.08f)throw new InvalidOperationException("Projectile origin outside gun port: "+distance);
                checkedFlights++;
            }
            await Task.Delay(40);
        }
        if(observed.Count<2 || checkedFlights<2)throw new InvalidOperationException("Too few natural shots observed");
        if(loadedFrames==0 || unloadedFrames==0)throw new InvalidOperationException("Load/fire visibility cycle not observed");
        Time.timeScale=0;
        return $"PASS: all five barrel anchors remain aligned during combat/recoil; loaded round stays on barrel axis in {loadedFrames} loaded / {unloadedFrames} unloaded frames; main scale=1.9; legacy muzzle origins agree; {checkedFlights} natural projectiles started at ports; pooled flash observed on {string.Join(", ",observed)}. Paused for capture.";
    }

    public static async Task<string> PreviewLoadedRound()
    {
        Time.timeScale=1;Application.runInBackground=true;
        var pursuit=UnityEngine.Object.FindFirstObjectByType<BountyPursuitController>();
        if(pursuit.IsActive)pursuit.ReturnToFarming();
        await Task.Delay(200);
        if(!pursuit.Enter(0))throw new InvalidOperationException("Entry failed");
        double deadline=EditorApplication.timeSinceStartup+10;
        while(EditorApplication.timeSinceStartup<deadline)
        {
            var raider=UnityEngine.Object.FindObjectsByType<Enemy>(FindObjectsSortMode.None).FirstOrDefault(e=>e.name.StartsWith("PursuitRaider"));
            var loaded=raider!=null ? raider.GetComponentsInChildren<Transform>(true).First(t=>t.name=="LoadedHarpoon").GetComponent<SpriteRenderer>() : null;
            if(pursuit.State==PursuitState.Chasing && loaded!=null && loaded.enabled)
            {
                Time.timeScale=0;
                var hull=raider.GetComponentInChildren<Animator>().GetComponent<SpriteRenderer>();
                var min=Camera.main.WorldToViewportPoint(hull.bounds.min);
                var max=Camera.main.WorldToViewportPoint(hull.bounds.max);
                return $"Paused while round is loaded. Ship viewport bounds min={min}, max={max}.";
            }
            await Task.Delay(10);
        }
        throw new InvalidOperationException("Loaded state not observed");
    }
    public static string Inspect()
    {
        var output = new StringBuilder();
        output.AppendLine("Playing=" + Application.isPlaying);
        foreach (string name in Names)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/Prefabs/"+name+".prefab");
            var hull = prefab.GetComponentInChildren<Animator>(true).GetComponent<SpriteRenderer>();
            output.AppendLine(name+" hull="+hull.sprite.bounds+" scale="+hull.transform.localScale);
            foreach (var component in prefab.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (component == null) continue;
                var s = new SerializedObject(component);
                var p = s.GetIterator();
                while (p.Next(true))
                    if (p.propertyType==SerializedPropertyType.ObjectReference && p.objectReferenceValue is Transform t &&
                        (p.name.ToLowerInvariant().Contains("fire") || p.name.ToLowerInvariant().Contains("muzzle") || component is Base_ShipAttackCompo))
                        output.AppendLine($"  {component.GetType().Name}.{p.propertyPath} -> {t.name}, parent={t.parent?.name}, local={t.localPosition}, hull-local={hull.transform.InverseTransformPoint(t.position)}");
            }
            foreach (Transform t in prefab.GetComponentsInChildren<Transform>(true).Where(t=>t.name.Contains("Shoot") || t.name.Contains("Muzzle") || t.name.Contains("Harpoon")))
            {
                output.AppendLine($"  child {t.name} parent={t.parent?.name} position={t.localPosition}, angle={t.localEulerAngles}, scale={t.localScale}");
                if (t.name=="LoadedHarpoon")
                {
                    var renderer=t.GetComponent<SpriteRenderer>();
                    output.AppendLine($"  loaded sprite={AssetDatabase.GetAssetPath(renderer.sprite)}, bounds={renderer.sprite.bounds}");
                }
            }
        }
        return output.ToString();
    }
}
