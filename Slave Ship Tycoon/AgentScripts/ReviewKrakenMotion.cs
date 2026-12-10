using System;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using SB.Scripts;
using SB.Scripts.Boss.Kraken;

public static class ReviewKrakenMotion
{
    public static async Task<object> Main()
    {
        UnityEngine.Object.FindFirstObjectByType<GameFlowManager>().StartBossBattle();
        await Task.Delay(3000);
        System.IO.Directory.CreateDirectory("Temp/KrakenMotionReview");
        var samples=new System.Collections.Generic.List<object>();
        var camera=Camera.main;
        var rt=new RenderTexture(540,960,24);
        var frame=new Texture2D(540,960,TextureFormat.RGBA32,false);
        try
        {
            for(int i=0;i<8;i++)
            {
                var parts=UnityEngine.Object.FindObjectsByType<KrakenPartEnemy>(FindObjectsSortMode.None);
                var guard=parts.First(p=>p.PartRole==KrakenPartRole.Defense);
                var renderer=guard.transform.Find("VisualRig/Body").GetComponent<SpriteRenderer>();
                var block=new MaterialPropertyBlock();renderer.GetPropertyBlock(block);
                samples.Add(new{frame=i,vertices=renderer.sprite.vertices.Length,bend=block.GetFloat("_Bend"),tip=block.GetFloat("_TipFlex"),strength=block.GetFloat("_FlexStrength"),water=block.GetFloat("_WaterY"),position=guard.transform.position.ToString()});
                var previous=camera.targetTexture;var active=RenderTexture.active;
                try {camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;frame.ReadPixels(new Rect(0,0,540,960),0,0);frame.Apply();System.IO.File.WriteAllBytes("Temp/KrakenMotionReview/frame"+i+".png",frame.EncodeToPNG());}
                finally {camera.targetTexture=previous;RenderTexture.active=active;}
                await Task.Delay(250);
            }
        }
        finally {UnityEngine.Object.Destroy(rt);UnityEngine.Object.Destroy(frame);}
        System.IO.File.WriteAllText("Temp/KrakenMotionReview/samples.json",Newtonsoft.Json.JsonConvert.SerializeObject(samples,Newtonsoft.Json.Formatting.Indented));
        return samples;
    }
}
