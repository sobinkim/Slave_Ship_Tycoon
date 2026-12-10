using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using SB.Core;
using SB.Scripts;
using SB.Scripts.Boss.Kraken;

public static class VerifyKrakenAmbush
{
    public static object Main()
    {
        if(!EditorApplication.isPlaying) throw new InvalidOperationException("Play Mode required.");
        var arm=UnityEngine.Object.FindObjectsByType<KrakenSweepAttackCompo>(FindObjectsSortMode.None)
            .First(a=>a.Phase==KrakenAttackPhase.Swing && a.AttackCount>0);
        var part=arm.GetComponent<KrakenPartEnemy>();
        var fleet=arm.AmbushTargets.Select(t=>t.Ship).ToArray();
        float scale=Time.timeScale;
        var results=new List<object>();
        try
        {
            Time.timeScale=0;
            var before=Health(fleet);
            typeof(KrakenSweepAttackCompo).GetMethod("Fire",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(arm,null);
            if(Changed(fleet,before)!=0) throw new InvalidOperationException("Duplicate hit applied damage.");
            results.Add(new{scenario="duplicate-hit",changed=0});
            arm.ResetAttackState();Advance(arm,part,true);
            var moved=arm.AmbushTargets.Last().Ship;var position=moved.transform.position;
            try
            {
                moved.transform.position+=Vector3.right*3;
                before=Health(fleet);Advance(arm,part,false);
                int changed=Changed(fleet,before);
                if(changed!=fleet.Length-1 || arm.LastHitTargetCount!=fleet.Length-1) throw new InvalidOperationException("Moved-target miss failed.");
                results.Add(new{scenario="one-moved-target",changed,hits=arm.LastHitTargetCount});
            }
            finally{moved.transform.position=position;}
            arm.ResetAttackState();Advance(arm,part,true);
            var victim=arm.AmbushTargets.Last(t=>!t.IsMainShip).Ship;
            victim.GetCompo<EntityHealth>().ApplyDamage(1000000,victim.transform.position);
            before=Health(fleet);Advance(arm,part,false);
            int survivors=Changed(fleet,before);
            if(survivors!=fleet.Length-1 || arm.LastHitTargetCount!=fleet.Length-1) throw new InvalidOperationException("Dead target was damaged or redirected.");
            results.Add(new{scenario="one-dead-target",changed=survivors,hits=arm.LastHitTargetCount});
            arm.ResetAttackState();Advance(arm,part,true);
            before=Health(fleet);part.Withdraw();
            for(int i=0;i<300;i++)arm.TickAttack(.025f);
            int afterDeath=Changed(fleet,before);
            int visible=part.GetComponentsInChildren<KrakenAmbushView>().Count(v=>v.GetComponentInChildren<SpriteRenderer>().enabled);
            if(afterDeath!=0 || arm.AttackCount!=0 || visible!=0) throw new InvalidOperationException("Defeated arm continued attacking.");
            results.Add(new{scenario="attacker-defeat",changed=afterDeath,visible,viewsReused=part.GetComponentsInChildren<KrakenAmbushView>().Length});
            System.IO.File.WriteAllText("Temp/KrakenFleetAmbushVerification.json",Newtonsoft.Json.JsonConvert.SerializeObject(results,Newtonsoft.Json.Formatting.Indented));
            return results;
        }
        finally{Time.timeScale=scale;}
    }
    private static float[] Health(Ship[] fleet)=>fleet.Select(s=>s.GetCompo<EntityHealth>().CurrentHealth).ToArray();
    private static int Changed(Ship[] fleet,float[] before)=>fleet.Where((s,i)=>Mathf.Abs(s.GetCompo<EntityHealth>().CurrentHealth-before[i])>.01f).Count();
    private static void Advance(KrakenSweepAttackCompo arm,KrakenPartEnemy part,bool prepare)
    {
        for(int i=0;i<1200;i++)
        {
            arm.TickAttack(.025f);part.Presentation.TickLiving(.025f);
            if(prepare && arm.Phase==KrakenAttackPhase.Prepare) return;
            if(!prepare && arm.AttackCount>0 && arm.Phase==KrakenAttackPhase.Swing) return;
        }
        throw new InvalidOperationException("Ambush did not reach requested phase.");
    }
}
