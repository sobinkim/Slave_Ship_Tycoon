using System;
using SB.Scripts.Bounty;
using SB.Scripts.Visual;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace SB.UI.Recruitment
{
    public sealed partial class RecruitmentToolkitScreen
    {
        private static readonly int CabinScreenParams = Shader.PropertyToID("_ScreenParams");
        private VisualElement fruitCabinWindow;
        private VisualElement fruitCabinLantern;
        private VisualElement fruitChestShadow;
        private ChapterEnvironmentController cabinEnvironment;
        private BountyNightEnvironment cabinNightEnvironment;
        private SpriteRenderer[] cabinNightRenderers;
        private Camera cabinWorldCamera;
        private RenderTexture cabinView;
        private CommandBuffer cabinDraw;

        private void BindFruitCabin()
        {
            fruitCabinWindow = root.Q("fruitCabinWindow");
            fruitCabinLantern = root.Q("fruitCabinLantern");
            fruitChestShadow = root.Q("fruitChestShadow");
            fruitCabinLantern.generateVisualContent += DrawFruitCabinLantern;
            fruitChestShadow.generateVisualContent += DrawFruitChestShadow;
            cabinEnvironment = FindFirstObjectByType<ChapterEnvironmentController>();
            cabinNightEnvironment = FindFirstObjectByType<BountyNightEnvironment>();
            var nightBackground = cabinNightEnvironment != null ? cabinNightEnvironment.PursuitBackground : null;
            if (nightBackground != null)
            {
                cabinNightRenderers = nightBackground.GetComponentsInChildren<SpriteRenderer>(true);
                Array.Sort(cabinNightRenderers, (a, b) => a.sortingOrder.CompareTo(b.sortingOrder));
            }
        }

        private void StartFruitCabinView()
        {
            cabinWorldCamera = Camera.main;
            if (cabinWorldCamera == null || cabinEnvironment == null || fruitCabinWindow == null) return;

            cabinView = new RenderTexture(540, 520, 0, RenderTextureFormat.ARGB32)
            {
                name = "Fruit Cabin Window",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            cabinView.Create();
            cabinDraw = new CommandBuffer { name = "Fruit Cabin Environment" };
            fruitCabinWindow.style.backgroundImage = new StyleBackground(Background.FromRenderTexture(cabinView));
            Camera.onPostRender += DrawFruitCabinView;
            RenderPipelineManager.endCameraRendering += DrawFruitCabinSrp;
        }

        private void StopFruitCabinView()
        {
            Camera.onPostRender -= DrawFruitCabinView;
            RenderPipelineManager.endCameraRendering -= DrawFruitCabinSrp;
            if (fruitCabinWindow != null)
                fruitCabinWindow.style.backgroundImage = StyleKeyword.Null;
            if (cabinDraw != null)
            {
                cabinDraw.Release();
                cabinDraw = null;
            }
            if (cabinView != null)
            {
                cabinView.Release();
                Destroy(cabinView);
                cabinView = null;
            }
        }

        private void UnbindFruitCabin()
        {
            fruitCabinWindow = null;
            fruitCabinLantern.generateVisualContent -= DrawFruitCabinLantern;
            fruitCabinLantern = null;
            fruitChestShadow.generateVisualContent -= DrawFruitChestShadow;
            fruitChestShadow = null;
            cabinEnvironment = null;
            cabinNightEnvironment = null;
            cabinNightRenderers = null;
            cabinWorldCamera = null;
        }

        private static void DrawFruitCabinLantern(MeshGenerationContext context)
        {
            Vector2 size = context.visualElement.contentRect.size;
            if (size.x < 1f || size.y < 1f) return;

            float time = Time.unscaledTime;
            float flame = Mathf.PerlinNoise(time * 5.2f, 0.71f);
            float flutter = Mathf.PerlinNoise(time * 12f, 3.27f);
            float light = Mathf.Lerp(0.28f, 0.84f, Mathf.SmoothStep(0f, 1f, flame * 0.73f + flutter * 0.27f));
            // Glass pane centers in the 180 x 320 cabin art.
            Vector2 lowerPane = Vector2.Scale(size, new Vector2(25f / 180f, 46f / 320f));
            Vector2 upperPane = Vector2.Scale(size, new Vector2(25f / 180f, 38f / 320f));
            DrawSoftFruitLight(context, lowerPane, Vector2.Scale(size, new Vector2(0.126f, 0.062f)),
                new Color(1f, 0.52f, 0.20f), 0.37f * light);
            DrawSoftFruitLight(context, upperPane, Vector2.Scale(size, new Vector2(0.030f, 0.013f)),
                new Color(1f, 0.79f, 0.39f), 0.69f * light);
            DrawSoftFruitLight(context, lowerPane, Vector2.Scale(size, new Vector2(0.030f, 0.014f)),
                new Color(1f, 0.85f, 0.46f), light);
        }

        private static void DrawFruitChestShadow(MeshGenerationContext context)
        {
            Vector2 size = context.visualElement.contentRect.size;
            if (size.x < 1f || size.y < 1f) return;

            Rect chest = FruitChestLayout(size);
            var contact = new Vector2(chest.center.x + chest.width * 0.02f,
                chest.y + chest.height * (85f / 88f));
            var shade = new Color32(12, 11, 12, 255);
            DrawSoftFruitLight(context, contact + Vector2.up * (chest.height * 0.022f),
                new Vector2(chest.width * 0.53f, chest.height * 0.092f), shade, 0.74f);
            DrawSoftFruitLight(context, contact,
                new Vector2(chest.width * 0.49f, chest.height * 0.039f), shade, 0.97f);
        }

        private void DrawFruitCabinSrp(ScriptableRenderContext context, Camera camera) => DrawFruitCabinView(camera);

        private void DrawFruitCabinView(Camera camera)
        {
            if (camera != cabinWorldCamera || cabinView == null) return;

            bool night = cabinNightRenderers != null && cabinNightEnvironment != null && cabinNightEnvironment.IsActive;
            SpriteRenderer[] sea = night ? cabinNightEnvironment.SeaRenderers : cabinEnvironment.SeaRenderers;
            float horizon = float.NegativeInfinity;
            float seabed = float.PositiveInfinity;
            float left = float.PositiveInfinity;
            float right = float.NegativeInfinity;
            foreach (SpriteRenderer tile in sea)
            {
                if (tile == null || !tile.enabled || !tile.gameObject.activeInHierarchy) continue;
                Bounds bounds = tile.bounds;
                horizon = Mathf.Max(horizon, bounds.max.y);
                seabed = Mathf.Min(seabed, bounds.min.y);
                left = Mathf.Min(left, bounds.min.x);
                right = Mathf.Max(right, bounds.max.x);
            }
            if (float.IsInfinity(horizon)) return;

            float seaDepth = Mathf.Clamp(horizon - (camera.transform.position.y - camera.orthographicSize),
                0.01f, horizon - seabed);
            float halfHeight = Mathf.Min(camera.orthographicSize * 0.5f, seaDepth);
            float halfWidth = halfHeight * cabinView.width / cabinView.height;
            Vector3 eye = camera.transform.position;
            if (right - left >= 2f * halfWidth)
                eye.x = Mathf.Clamp(eye.x, left + halfWidth, right - halfWidth);
            eye.y = horizon;
            Matrix4x4 view = camera.worldToCameraMatrix *
                Matrix4x4.Translate(camera.transform.position - eye);
            Matrix4x4 projection = Matrix4x4.Ortho(-halfWidth, halfWidth, -halfHeight, halfHeight,
                camera.nearClipPlane, camera.farClipPlane);
            cabinDraw.Clear();
            cabinDraw.SetRenderTarget(cabinView);
            cabinDraw.SetViewport(new Rect(0, 0, cabinView.width, cabinView.height));
            var clear = camera.backgroundColor;
            clear.a = 1f;
            cabinDraw.ClearRenderTarget(false, true, clear);
            cabinDraw.SetGlobalVector(CabinScreenParams, ScreenParameters(cabinView.width, cabinView.height));
            cabinDraw.SetViewProjectionMatrices(view, GL.GetGPUProjectionMatrix(projection, false));
            if (night)
                DrawCabinTiles(cabinNightRenderers);
            else
            {
                DrawCabinTiles(cabinEnvironment.SkyRenderers);
                DrawCabinTiles(sea);
                DrawCabinTiles(cabinEnvironment.DistantRenderers);
            }
            cabinDraw.SetGlobalVector(CabinScreenParams, ScreenParameters(camera.scaledPixelWidth, camera.scaledPixelHeight));
            Graphics.ExecuteCommandBuffer(cabinDraw);
        }

        private static Vector4 ScreenParameters(float width, float height) =>
            new(width, height, 1f + 1f / width, 1f + 1f / height);

        private void DrawCabinTiles(SpriteRenderer[] tiles)
        {
            foreach (SpriteRenderer tile in tiles)
            {
                if (tile == null || !tile.enabled || !tile.gameObject.activeInHierarchy || tile.sprite == null) continue;
                Material material = tile.sharedMaterial;
                if (material != null) cabinDraw.DrawRenderer(tile, material, 0, 0);
            }
        }
    }
}
