using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using UnityEditor;
using SB.Core;
using SB.Core.EventBus;
using SB.Scripts;
using SB.UI.InGame;

public static class VerifyTransportSeaFlow
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
    private static void Set(object owner, string name, object value) => owner.GetType().GetField(name, Flags).SetValue(owner, value);
    private static float Offset(SpriteRenderer renderer)
    {
        var block = new MaterialPropertyBlock();
        renderer.GetPropertyBlock(block);
        return block.GetFloat("_TravelOffset");
    }
    public static async Task<object> Run()
    {
        var flow = UnityEngine.Object.FindFirstObjectByType<GameFlowManager>();
        var director = UnityEngine.Object.FindFirstObjectByType<StageEncounterDirector>();
        var ui = UnityEngine.Object.FindFirstObjectByType<InGameToolkitScreen>();
        var layers = UnityEngine.Object.FindObjectsByType<ParallaxLayer>(FindObjectsSortMode.None);
        var sea = Array.Find(layers, x => x.name == "SeaLayerRoot");
        var renderers = sea.GetComponentsInChildren<SpriteRenderer>();
        float zoom = Camera.main.orthographicSize;
        var errors = new List<string>();
        Application.LogCallback logger = (message, trace, type) => { if(type == LogType.Error || type == LogType.Exception) errors.Add(message); };
        Application.logMessageReceived += logger;
        try
        {
            EditorApplication.isPaused = false;
            flow.enabled = false;
            var cargo = UnityEngine.Object.FindFirstObjectByType<CargoManager>();
            if(!cargo.PrepareTransportCargo()) throw new Exception("Saved cargo plan could not be prepared.");
            Bus<SellChapterStartedEvent>.Raise(new SellChapterStartedEvent(4));
            await Task.Delay(700);
            Set(flow, "currentChapter", 4);
            Set(flow, "currentStage", 2);
            flow.enabled = true;
            flow.StartStage();
            await Task.Delay(1450);
            foreach(var enemy in UnityEngine.Object.FindObjectsByType<Enemy>(FindObjectsSortMode.None))
                if(!enemy.IsDead) enemy.GetCompo<EntityHealth>().ApplyDamage(1000000f);

            float deadline = Time.realtimeSinceStartup + 4f;
            while(!director.IsDeparturePreviewPlaying && Time.realtimeSinceStartup < deadline) await Task.Delay(20);
            if(!director.IsDeparturePreviewPlaying || !ui.IsTransportBonusPlaying) throw new Exception("Transport bonus departure did not start.");
            await Task.Delay(280);
            float startTime = Time.time;
            float startOffset = Offset(renderers[0]);
            await Task.Delay(400);
            float elapsed = Time.time - startTime;
            float measuredSpeed = (Offset(renderers[0]) - startOffset) / elapsed;
            if(measuredSpeed < 2.3f || measuredSpeed > 2.9f) throw new Exception("Incorrect visible sea speed: " + measuredSpeed);
            foreach(var renderer in renderers)
                if(Mathf.Abs(Offset(renderer) - Offset(renderers[0])) > .001f) throw new Exception("Sea tiles have mismatched wave distances.");
            bool bonusDuringSample = ui.IsTransportBonusPlaying;
            deadline = Time.realtimeSinceStartup + 7f;
            while((director.IsDeparturePreviewPlaying || director.IsPlaying || ui.IsTransportBonusPlaying) && Time.realtimeSinceStartup < deadline) await Task.Delay(20);
            if(director.IsDeparturePreviewPlaying || director.IsPlaying) throw new Exception("Arrival did not finish.");
            float stoppedOffset = Offset(renderers[0]);
            await Task.Delay(200);
            if(Mathf.Abs(Offset(renderers[0]) - stoppedOffset) > .001f) throw new Exception("Sailing flow did not stop after arrival.");
            if(!Mathf.Approximately(zoom, Camera.main.orthographicSize)) throw new Exception("Camera zoom changed.");
            if(errors.Count > 0) throw new Exception(string.Join(" | ", errors));
            return new { bonusDuringSample, elapsed, measuredSpeed, stoppedOffset, cameraSize = zoom, tiles = renderers.Length, errors };
        }
        finally
        {
            Application.logMessageReceived -= logger;
            EditorApplication.isPaused = true;
        }
    }
}
