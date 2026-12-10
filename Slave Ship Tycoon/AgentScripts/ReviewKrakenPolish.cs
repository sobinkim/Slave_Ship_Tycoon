using System;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using SB.Scripts;
using SB.Scripts.Boss.Kraken;
using SB.Core;

public static class ReviewKrakenPolish
{
    public static async Task<object> Main()
    {
        UnityEngine.Object.FindFirstObjectByType<GameFlowManager>().StartBossBattle();
        var parts=UnityEngine.Object.FindObjectsByType<KrakenPartEnemy>(FindObjectsSortMode.None);
        // Play Mode only: keep parts alive long enough to inspect every attack phase.
        foreach(var ship in UnityEngine.Object.FindObjectsByType<Ship>(FindObjectsSortMode.None))
        {
            var stats=ship.GetCompo<ShipStatCompo>();
            stats.SetBaseValue(stats.GetCommonStatSO(ShipCommonStatType.Health),100000);
            ship.GetCompo<EntityHealth>().ResetHealth();
        }
        System.IO.Directory.CreateDirectory("Temp/KrakenPolishReview");
        var snapshots=new System.Collections.Generic.List<object>();
        var camera=Camera.main;var rt=new RenderTexture(540,960,24);
        var frame=new Texture2D(540,960,TextureFormat.RGBA32,false);
        await Task.Delay(2600);
        try
        {
            for(int i=0;i<35;i++)
            {
                snapshots.Add(new {frame=i,parts=parts.Select(p=>new{role=p.PartRole.ToString(),slot=p.myShipData.SpawnSlot.ToString(),sprite=p.transform.Find("VisualRig/Body").GetComponent<SpriteRenderer>().sprite.name,
                    group=p.GetComponent<UnityEngine.Rendering.SortingGroup>().sortingOrder,
                    renderers=p.GetComponentsInChildren<Renderer>(true).Select(r=>new{name=r.name,on=r.enabled,order=r.sortingOrder}).ToArray(),
                    surface=Surface(p),phase=p.GetComponent<KrakenSweepAttackCompo>()?.Phase.ToString(),hits=p.GetComponent<KrakenSweepAttackCompo>()?.LastHitTargetCount}).ToArray()});
                var previous=camera.targetTexture;var active=RenderTexture.active;
                try {camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;frame.ReadPixels(new Rect(0,0,540,960),0,0);frame.Apply();System.IO.File.WriteAllBytes("Temp/KrakenPolishReview/frame"+i.ToString("D2")+".png",frame.EncodeToPNG());}
                finally {camera.targetTexture=previous;RenderTexture.active=active;}
                await Task.Delay(200);
            }
        }
        finally {UnityEngine.Object.Destroy(rt);UnityEngine.Object.Destroy(frame);}
        System.IO.File.WriteAllText("Temp/KrakenPolishReview/samples.json",Newtonsoft.Json.JsonConvert.SerializeObject(snapshots,Newtonsoft.Json.Formatting.Indented));
        return new{frames=snapshots.Count,groups=parts.Select(p=>new{slot=p.myShipData.SpawnSlot.ToString(),order=p.GetComponent<UnityEngine.Rendering.SortingGroup>().sortingOrder}).ToArray(),attacks=parts.Where(p=>p.PartRole==KrakenPartRole.Attack).Select(p=>new{count=p.GetComponent<KrakenSweepAttackCompo>().AttackCount,hits=p.GetComponent<KrakenSweepAttackCompo>().LastHitTargetCount}).ToArray()};
    }
    static object Surface(KrakenPartEnemy p)
    {
        var b=p.transform.Find("VisualRig/Body").GetComponent<SpriteRenderer>();
        var r=b.GetComponentInChildren<MeshRenderer>();var block=new MaterialPropertyBlock();
        if(r!=null)r.GetPropertyBlock(block);else b.GetPropertyBlock(block);
        return new{color=b.color.ToString(),rgba=block.GetColor("_Color").ToString(),water=block.GetFloat("_WaterY"),y=b.transform.position.y,hit=block.GetFloat("_HitFlash"),bend=block.GetFloat("_Bend"),tip=block.GetFloat("_TipFlex"),muscle=block.GetVector("_MuscleCurve").ToString(),uv=block.GetVector("_UVRect").ToString(),position=b.transform.position.ToString()};
    }
}
