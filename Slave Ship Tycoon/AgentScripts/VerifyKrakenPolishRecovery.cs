using System;
using System.Linq;
using System.Threading.Tasks;
using System.Reflection;
using UnityEngine;
using SB.Scripts;
using SB.Scripts.Boss.Kraken;
public static class VerifyKrakenPolishRecovery
{
    public static async Task<object> Main()
    {
        Time.timeScale=1;
        await Task.Delay(650);
        var pressure=typeof(ShipHullFeedback).GetField("hasPressure",BindingFlags.Instance|BindingFlags.NonPublic);
        int pressed=UnityEngine.Object.FindObjectsByType<ShipHullFeedback>(FindObjectsSortMode.None).Count(f=>(bool)pressure.GetValue(f));
        if(pressed!=0) throw new InvalidOperationException("Hull pressure did not recover.");
        int maxActive=0;
        for(int i=0;i<20;i++)
        {
            int active=UnityEngine.Object.FindObjectsByType<KrakenSweepAttackCompo>(FindObjectsSortMode.None).Count(a=>a.Phase!=KrakenAttackPhase.Idle);
            maxActive=Mathf.Max(active,maxActive);
            if(active>1) throw new InvalidOperationException("Fleet attack phases overlapped.");
            await Task.Delay(50);
        }
        return new{pressureRestored=pressed==0,maxSimultaneousAttacks=maxActive};
    }
}
