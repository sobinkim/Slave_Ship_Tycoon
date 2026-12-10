using System;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEditor;
using SB.Core;
using SB.Core.EventBus;
using SB.Scripts;
using SB.Scripts.Boss.Kraken;

public static class VerifyKrakenDefeat
{
    public static async Task<object> Main()
    {
        if(!EditorApplication.isPlaying) throw new InvalidOperationException("Play Mode required");
        bool defeated=false;
        Action<StageBattleEndedEvent> onEnd=e=>{if(!e.IsClear)defeated=true;};
        Bus<StageBattleEndedEvent>.OnEvent+=onEnd;
        try
        {
            var flow=UnityEngine.Object.FindFirstObjectByType<GameFlowManager>();
            flow.StartBossBattle();
            await Task.Delay(3000);
            if(!EditorApplication.isPlaying)throw new InvalidOperationException("Play Mode stopped during verification");
            var main=UnityEngine.Object.FindFirstObjectByType<MainShip>();
            var escorts=UnityEngine.Object.FindObjectsByType<Ship>(FindObjectsSortMode.None).Where(s=>s.myShipData.ShipType==ShipType.EscortShip).ToArray();
            foreach(var escort in escorts)escort.GetCompo<EntityHealth>().ApplyDamage(100000,escort.transform.position);
            var health=main.GetCompo<EntityHealth>();health.ApplyDamage(Mathf.Max(0,health.CurrentHealth-20),main.transform.position);
            float before=health.CurrentHealth;
            await Task.Delay(1000);
            var phase=UnityEngine.Object.FindFirstObjectByType<MainShipDefeatDirector>().Phase.ToString();
            await Task.Delay(10000);
            if(!EditorApplication.isPlaying)throw new InvalidOperationException("Play Mode stopped during verification");
            var result=new{escortsKilled=escorts.Length,mainBeforeSweep=before,finalSalvoPhase=phase,defeatEvent=defeated,
                canChallengeAgain=flow.CanStartBossBattle,activeKrakenParts=UnityEngine.Object.FindObjectsByType<KrakenPartEnemy>(FindObjectsSortMode.None).Length,
                submergedBodyLeft=GameObject.Find("KrakenSubmergedBodyDisplay")!=null};
            System.IO.Directory.CreateDirectory("Temp/KrakenBuild/Verification");
            System.IO.File.WriteAllText("Temp/KrakenBuild/Verification/defeat-final.json",Newtonsoft.Json.JsonConvert.SerializeObject(result,Newtonsoft.Json.Formatting.Indented));
            return result;
        }
        finally{Bus<StageBattleEndedEvent>.OnEvent-=onEnd;}
    }
}
