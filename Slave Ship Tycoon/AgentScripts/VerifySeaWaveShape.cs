using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public static class VerifySeaWaveShape
{
    public static object Run()
    {
        var renderers = new List<SpriteRenderer>();
        var originalBlocks = new List<MaterialPropertyBlock>();
        foreach(var renderer in UnityEngine.Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
        {
            if(renderer.sharedMaterial == null || renderer.sharedMaterial.shader.name != "Fleet/Cartoon Sea") continue;
            renderers.Add(renderer);
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            originalBlocks.Add(block);
        }
        Camera camera = Camera.main;
        RenderTexture previousTarget = camera.targetTexture;
        RenderTexture previousActive = RenderTexture.active;
        var target = new RenderTexture(768, 768, 24);
        var pixels = new Texture2D(768, 768, TextureFormat.RGB24, false);
        var properties = new MaterialPropertyBlock();
        var files = new List<string>();
        string folder = Path.GetFullPath("Temp/SeaWaveShape");
        Directory.CreateDirectory(folder);
        try
        {
            camera.targetTexture = target;
            foreach(float distance in new[] { 0f, 156f, 1560f, 15600f })
            {
                foreach(var renderer in renderers)
                {
                    renderer.GetPropertyBlock(properties);
                    properties.SetFloat("_TravelOffset", distance);
                    renderer.SetPropertyBlock(properties);
                }
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, 768, 768), 0, 0);
                pixels.Apply();
                string file = Path.Combine(folder, "distance-" + distance + ".png");
                File.WriteAllBytes(file, pixels.EncodeToPNG());
                files.Add(file);
            }
            return new { tiles = renderers.Count, files };
        }
        finally
        {
            for(int i = 0; i < renderers.Count; i++) renderers[i].SetPropertyBlock(originalBlocks[i]);
            camera.targetTexture = previousTarget;
            RenderTexture.active = previousActive;
            target.Release();
            UnityEngine.Object.DestroyImmediate(target);
            UnityEngine.Object.DestroyImmediate(pixels);
        }
    }
}
