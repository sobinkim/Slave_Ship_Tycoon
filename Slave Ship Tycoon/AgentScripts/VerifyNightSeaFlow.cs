using System;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using UnityEditor;
using SB.Scripts;
using SB.Scripts.Bounty;

public static class VerifyNightSeaFlow
{
    public static async Task<object> Run()
    {
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var night = UnityEngine.Object.FindFirstObjectByType<BountyNightEnvironment>();
        var pursuit = UnityEngine.Object.FindFirstObjectByType<BountyPursuitController>();
        var layers = UnityEngine.Object.FindObjectsByType<ParallaxLayer>(FindObjectsSortMode.None);
        var day = Array.Find(layers, x => x.name == "SeaLayerRoot");
        float expected = new SerializedObject(day).FindProperty("scrollSpeed").floatValue;
        var data = new SerializedObject(night);
        data.FindProperty("seaFlowSpeed").floatValue = expected;
        data.ApplyModifiedPropertiesWithoutUndo();
        var sea = (SpriteRenderer[])night.GetType().GetField("seaRenderers", flags).GetValue(night);
        var block = new MaterialPropertyBlock();
        Func<float> offset = () => { sea[0].GetPropertyBlock(block); return block.GetFloat("_TravelOffset"); };
        float zoom = Camera.main.orthographicSize;
        try
        {
            if(!pursuit.CanEnter) throw new Exception("Pursuit entry unavailable.");
            pursuit.EnterDefault();
            await Task.Delay(2700);
            if(!night.IsActive) throw new Exception("Night environment inactive.");
            float before = offset(), started = Time.time;
            await Task.Delay(400);
            float measured = (offset() - before) / (Time.time - started);
            if(Mathf.Abs(measured - expected) > .05f) throw new Exception("Night speed mismatch: " + measured);
            foreach(var renderer in sea)
            {
                renderer.GetPropertyBlock(block);
                if(Mathf.Abs(block.GetFloat("_TravelOffset") - offset()) > .001f) throw new Exception("Wave tile mismatch.");
            }
            night.SetScrolling(false);
            await Task.Delay(550);
            before = offset();
            await Task.Delay(200);
            if(Mathf.Abs(offset() - before) > .001f) throw new Exception("Night sea did not stop.");
            if(!Mathf.Approximately(zoom, Camera.main.orthographicSize)) throw new Exception("Camera size changed.");
            return new { expected, measured, tiles = sea.Length, stopPassed = true, zoom };
        }
        finally
        {
            if(pursuit.IsActive) pursuit.ReturnToFarming();
        }
    }
}
