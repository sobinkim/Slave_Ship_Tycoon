using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using SB.Scripts.Boss.Kraken;

public static class InstallKrakenFrameAnimations
{
    const string Folder="Assets/SB/Animations/KrakenFrames/";
    const int FramesPerMotion=32;
    const int Columns=8;
    const int Rows=4;
    static Sprite[] frames;
    static int PaintedHeight(Color32[] pixels,int width,int ox,int oy,int cellWidth,int cellHeight)
    {
        int min=cellHeight,max=-1;
        for(int y=0;y<cellHeight;y++)
        for(int x=0;x<cellWidth;x++)
            if(pixels[(oy+y)*width+ox+x].a>220){min=Mathf.Min(min,y);max=Mathf.Max(max,y);}
        return Mathf.Max(1,max-min+1);
    }
    static AnimationClip Clip(string name,int[] sequence,float seconds,bool loop)
    {
        string path=Folder+name+".anim";
        var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if(clip==null){clip=new AnimationClip();AssetDatabase.CreateAsset(clip,path);}
        clip.ClearCurves();
        clip.frameRate=60;
        var keys=new ObjectReferenceKeyframe[sequence.Length+1];
        for(int i=0;i<keys.Length;i++) keys[i]=new ObjectReferenceKeyframe{time=seconds*i/sequence.Length,value=frames[sequence[Mathf.Min(i,sequence.Length-1)]]};
        if(loop) keys[keys.Length-1].value=frames[sequence[0]];
        AnimationUtility.SetObjectReferenceCurve(clip,EditorCurveBinding.PPtrCurve("",typeof(SpriteRenderer),"m_Sprite"),keys);
        if(name.StartsWith("Attack"))
        {
            Vector2[] hands=Enumerable.Range(0,FramesPerMotion).Select(i=>new Vector2(-.55f+Mathf.Sin(i*Mathf.PI*2/FramesPerMotion)*.035f,.70f+Mathf.Sin(i*Mathf.PI*2/FramesPerMotion-.4f)*.05f)).ToArray();
            for(int axis=0;axis<2;axis++)
            {
                var curve=new AnimationCurve();
                for(int i=0;i<keys.Length;i++)
                {
                    int index=loop && i==sequence.Length?0:Mathf.Min(i,sequence.Length-1);
                    curve.AddKey(keys[i].time,hands[sequence[index]%FramesPerMotion][axis]);
                }
                for(int i=0;i<curve.length;i++)curve.SmoothTangents(i,0);
                if(loop)
                {
                    // Match endpoint velocity as well as position across the loop seam.
                    float slope=(curve[1].value-curve[curve.length-2].value)/(2*seconds/sequence.Length);
                    var first=curve[0];first.inTangent=first.outTangent=slope;curve.MoveKey(0,first);
                    var last=curve[curve.length-1];last.inTangent=last.outTangent=slope;curve.MoveKey(curve.length-1,last);
                }
                AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve("ToolGrip",typeof(Transform),"m_LocalPosition."+(axis==0?"x":"y")),curve);
            }
        }
        var settings=AnimationUtility.GetAnimationClipSettings(clip);settings.loopTime=loop;settings.startTime=0;settings.stopTime=seconds;AnimationUtility.SetAnimationClipSettings(clip,settings);
        EditorUtility.SetDirty(clip);return clip;
    }
    public static object Main()
    {
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play Mode first.");
        // Validate the complete set before touching existing clips or prefab references.
        foreach(string sheet in new[]{"Upper","Middle","Lower","Attack"})
            if(!System.IO.File.Exists("Assets/SB/Art/Sprites/Kraken/KrakenFluid"+sheet+".png"))
                throw new InvalidOperationException("Missing 32-frame sheet: "+sheet);
        System.IO.Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
        var all=new System.Collections.Generic.List<Sprite>();
        foreach(string sheet in new[]{"Upper","Middle","Lower","Attack"})
        {
            string art="Assets/SB/Art/Sprites/Kraken/KrakenFluid"+sheet+".png";
            var importer=(TextureImporter)AssetImporter.GetAtPath(art);
            importer.GetSourceTextureWidthAndHeight(out int width,out int height);
            int cellWidth=width/Columns,cellHeight=height/Rows;
            importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit=cellHeight*470f/724f;importer.mipmapEnabled=false;importer.alphaIsTransparency=true;
            importer.maxTextureSize=4096;importer.textureCompression=TextureImporterCompression.Uncompressed;
            var decoded=new Texture2D(2,2);decoded.LoadImage(System.IO.File.ReadAllBytes(art));
            var pixels=decoded.GetPixels32();var meta=new SpriteMetaData[FramesPerMotion];
            // Match the existing neutral silhouette's world height; do not resize
            // the boss just because the denser sheet uses smaller source cells.
            string previousArt="Assets/SB/Art/Sprites/Kraken/KrakenSmooth"+sheet+".png";
            var previousImporter=(TextureImporter)AssetImporter.GetAtPath(previousArt);
            var previous=new Texture2D(2,2);previous.LoadImage(System.IO.File.ReadAllBytes(previousArt));
            float previousHeight=PaintedHeight(previous.GetPixels32(),previous.width,0,previous.height*3/4,previous.width/4,previous.height/4)/previousImporter.spritePixelsPerUnit;
            importer.spritePixelsPerUnit=PaintedHeight(pixels,width,0,(Rows-1)*cellHeight,cellWidth,cellHeight)/previousHeight;
            UnityEngine.Object.DestroyImmediate(previous);
            for(int i=0;i<FramesPerMotion;i++)
            {
                int ox=Mathf.RoundToInt(i%Columns*width/(float)Columns);
                int oy=Mathf.RoundToInt((Rows-1-i/Columns)*height/(float)Rows);
                int frameWidth=Mathf.RoundToInt((i%Columns+1)*width/(float)Columns)-ox;
                int frameHeight=Mathf.RoundToInt((Rows-i/Columns)*height/(float)Rows)-oy;
                float baseX=frameWidth*.74f,baseY=frameHeight*.1f;
                // Register the painted basal foot once at import, with a constant immersion margin.
                for(int y=0;y<frameHeight*.28f;y++)
                {
                    int count=0,sumX=0;
                    for(int x=0;x<frameWidth;x++)if(pixels[(oy+y)*width+ox+x].a>220){count++;sumX+=x;}
                    if(count<frameWidth*.12f)continue;
                    baseX=sumX/(float)count;baseY=y+frameHeight*.04f;break;
                }
                meta[i]=new SpriteMetaData{name="KrakenFluid"+sheet+"_"+i.ToString("D2"),rect=new Rect(ox,oy,frameWidth,frameHeight),alignment=9,pivot=new Vector2(baseX/frameWidth,baseY/frameHeight)};
            }
            UnityEngine.Object.DestroyImmediate(decoded);
            importer.spritesheet=meta;importer.SaveAndReimport();
            all.AddRange(AssetDatabase.LoadAllAssetsAtPath(art).OfType<Sprite>().OrderBy(s=>s.name));
        }
        frames=all.ToArray();
        var clips=new[]{Clip("GuardUpper",Enumerable.Range(0,FramesPerMotion).ToArray(),1.35f,true),Clip("GuardMiddle",Enumerable.Range(FramesPerMotion,FramesPerMotion).ToArray(),1.5f,true),Clip("GuardLower",Enumerable.Range(FramesPerMotion*2,FramesPerMotion).ToArray(),1.25f,true),
            Clip("AttackIdle",Enumerable.Range(FramesPerMotion*3,FramesPerMotion).ToArray(),1.4f,true),Clip("AttackWindup",Enumerable.Range(FramesPerMotion*3,FramesPerMotion).ToArray(),2.05f,true),Clip("AttackStrike",Enumerable.Range(FramesPerMotion*3,FramesPerMotion).ToArray(),.68f,true),Clip("AttackRecover",Enumerable.Range(FramesPerMotion*3,FramesPerMotion).ToArray(),1.6f,true)};
        string controllerPath=Folder+"KrakenTentacle.controller";
        var controller=AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
        if(controller==null)controller=AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
        if(!controller.parameters.Any(p=>p.name=="ATTACK"))controller.AddParameter("ATTACK",AnimatorControllerParameterType.Bool);
        if(!controller.parameters.Any(p=>p.name=="MOVE"))controller.AddParameter("MOVE",AnimatorControllerParameterType.Bool);
        if(!controller.parameters.Any(p=>p.name=="AttackSpeedMultiplier"))controller.AddParameter(new AnimatorControllerParameter{name="AttackSpeedMultiplier",type=AnimatorControllerParameterType.Float,defaultFloat=1f});
        var machine=controller.layers[0].stateMachine;
        foreach(var clip in clips)
        {
            var state=machine.states.Select(s=>s.state).FirstOrDefault(s=>s.name==clip.name)??machine.AddState(clip.name);
            state.motion=clip;state.writeDefaultValues=false;
        }
        foreach(string name in new[]{"KrakenChainGuard","KrakenAnchorArm","KrakenAnchorArmDelayed"})
        {
            string path="Assets/SB/Prefabs/Bosses/Kraken/"+name+".prefab";
            var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                var pres=new SerializedObject(root.GetComponent<KrakenPartPresentation>());
                var body=(SpriteRenderer)pres.FindProperty("body").objectReferenceValue;
                body.enabled=true;body.sprite=frames[name=="KrakenChainGuard"?0:FramesPerMotion*3];
                var animator=body.GetComponent<Animator>();if(animator==null)animator=body.gameObject.AddComponent<Animator>();
                animator.runtimeAnimatorController=controller;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                pres.FindProperty("spriteAnimator").objectReferenceValue=animator;pres.ApplyModifiedPropertiesWithoutUndo();
                var grip=(Transform)pres.FindProperty("toolGrip").objectReferenceValue;
                if(grip!=null && grip.parent!=body.transform)grip.SetParent(body.transform,false);
                PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        AssetDatabase.SaveAssets();return new{frames=frames.Length,clips=clips.Length,controller=controllerPath};
    }
}
