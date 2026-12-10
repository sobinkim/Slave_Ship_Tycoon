using System;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEditor;
using SB.Core;
using SB.Scripts;
using SB.Scripts.Boss.Kraken;

public static class ReviewKrakenFleetAmbush
{
    public static async Task<object> Main()
    {
        UnityEngine.Object.FindFirstObjectByType<GameFlowManager>().StartBossBattle();
        foreach(var ship in UnityEngine.Object.FindObjectsByType<Ship>(FindObjectsSortMode.None))
        {
            var stats=ship.GetCompo<ShipStatCompo>();
            stats.SetBaseValue(stats.GetCommonStatSO(ShipCommonStatType.Health),100000);
            ship.GetCompo<EntityHealth>().ResetHealth();
        }
        var fleet=UnityEngine.Object.FindObjectsByType<Ship>(FindObjectsSortMode.None).Where(s=>s.myShipData.ShipType!=ShipType.Enemy).ToArray();
        var before=fleet.Select(s=>s.GetCompo<EntityHealth>().CurrentHealth).ToArray();
        for(int i=0;i<150;i++)
        {
            await Task.Delay(50);
            var arm=UnityEngine.Object.FindObjectsByType<KrakenSweepAttackCompo>(FindObjectsSortMode.None)
                .FirstOrDefault(a=>a.Phase==KrakenAttackPhase.Swing && a.PhaseProgress>.75f);
            if(arm==null) continue;
            Time.timeScale=0;
            Capture("Temp/KrakenFleetAmbushContact.png");
            return new{phase=arm.Phase.ToString(),progress=arm.PhaseProgress,hits=arm.LastHitTargetCount,
                changed=fleet.Select((s,j)=>s.GetCompo<EntityHealth>().CurrentHealth<before[j]).Count(x=>x),
                targets=arm.AmbushTargets.Select(t=>new{name=t.Ship.name,hit=t.HitPosition.ToString(),water=t.WaterPosition.ToString(),sorting=t.SortingOrder,layer=t.SortingLayer}).ToArray(),
                views=arm.GetComponentsInChildren<KrakenAmbushView>().Select(v=>{
                    var s=new SerializedObject(v);var b=(SpriteRenderer)s.FindProperty("body").objectReferenceValue;
                    var block=new MaterialPropertyBlock();b.GetPropertyBlock(block);
                    return new{position=v.transform.position.ToString(),body=b.transform.position.ToString(),viewport=Camera.main.WorldToViewportPoint(b.bounds.center).ToString(),visible=b.isVisible,enabled=b.enabled,color=b.color.ToString(),water=block.GetFloat("_WaterY"),contact=v.ContactPosition.ToString()};}).ToArray()};
        }
        throw new InvalidOperationException("No fleet ambush contact observed.");
    }
    public static void Capture(string path)
    {
        var cam=Camera.main;var old=cam.targetTexture;var active=RenderTexture.active;
        var rt=RenderTexture.GetTemporary(540,960,24);var image=new Texture2D(540,960,TextureFormat.RGBA32,false);
        try{cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,540,960),0,0);image.Apply();System.IO.File.WriteAllBytes(path,image.EncodeToPNG());}
        finally{cam.targetTexture=old;RenderTexture.active=active;RenderTexture.ReleaseTemporary(rt);UnityEngine.Object.DestroyImmediate(image);}
    }
}
