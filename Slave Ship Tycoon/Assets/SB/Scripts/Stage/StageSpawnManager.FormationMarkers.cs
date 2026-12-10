using UnityEngine;

namespace SB.Scripts
{
    public sealed partial class StageSpawnManager
    {
        private static readonly int RippleColorId = Shader.PropertyToID("_RippleColor");
        private static readonly int RippleOpacityId = Shader.PropertyToID("_RippleOpacity");

        [Header("Formation markers")]
        [SerializeField] private SpriteRenderer formationSeaRenderer;
        [SerializeField] private SpriteRenderer pursuitFormationSeaRenderer;
        [SerializeField] private Vector2 formationMarkerSize = new Vector2(1.0824f, .3564f);
        [SerializeField] private float formationMarkerWaterlineOffset = -.4f;
        [SerializeField, Range(0f, 1f)] private float formationMarkerLighten = .16f;
        [SerializeField, Range(0f, 1f)] private float formationMarkerOpacityBoost = .13f;

        private SpriteRenderer[] formationMarkers;
        private Sprite formationMarkerSprite;
        private Texture2D formationMarkerTexture;
        private Color formationMarkerColor;

        private void SetFormationMarkersVisible(bool visible)
        {
            if (visible && formationMarkers == null && formationSeaRenderer != null)
                CreateFormationMarkers();
            if (formationMarkers == null) return;

            foreach (SpriteRenderer marker in formationMarkers)
                if (marker != null) marker.enabled = visible;
            if (visible) UpdateFormationMarkerColor();
        }

        private void CreateFormationMarkers()
        {
            const int width = 77;
            const int height = 26;
            const float strokePixels = 2f;
            const int dashCount = 10;
            const float dashLengthRatio = .68f;
            var radii = new Vector2(width * .5f - 1f, height * .5f - 1f);
            var innerRadii = radii - Vector2.one * strokePixels;
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                var point = new Vector2(x + .5f - width * .5f, y + .5f - height * .5f);
                Vector2 outer = point / radii;
                if (outer.sqrMagnitude > 1f || (point / innerRadii).sqrMagnitude < 1f) continue;

                float angle = Mathf.Atan2(outer.y, outer.x) / (2f * Mathf.PI);
                if (Mathf.Repeat(angle * dashCount + dashLengthRatio * .5f, 1f) < dashLengthRatio)
                    pixels[y * width + x] = new Color32(255, 255, 255, 255);
            }

            formationMarkerTexture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "Formation marker pixels",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            formationMarkerTexture.SetPixels32(pixels);
            formationMarkerTexture.Apply(false, true);
            formationMarkerSprite = Sprite.Create(formationMarkerTexture, new Rect(0, 0, width, height),
                new Vector2(.5f, .5f), width, 0, SpriteMeshType.FullRect);

            formationMarkers = new SpriteRenderer[PlayerFleetLoadout.SlotCount];
            for (int i = 0; i < formationMarkers.Length; i++)
            {
                Transform slot = GetEscortSpawnPoint(i);
                if (slot == null) continue;

                var marker = new GameObject("Formation Waterline", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
                marker.transform.SetParent(slot, false);
                marker.transform.localPosition = new Vector3(0f, formationMarkerWaterlineOffset, 0f);
                marker.transform.localScale = new Vector3(formationMarkerSize.x, formationMarkerSize.y * width / height, 1f);
                marker.sprite = formationMarkerSprite;
                marker.sortingLayerName = "Ship";
                marker.sortingOrder = -1000;
                marker.color = Color.clear;
                formationMarkers[i] = marker;
            }
        }

        private void LateUpdate() => UpdateFormationMarkerColor();

        private void UpdateFormationMarkerColor()
        {
            if (formationMarkers == null || formationSeaRenderer == null) return;
            SpriteRenderer sea = pursuitFormationSeaRenderer != null && pursuitFormationSeaRenderer.enabled &&
                pursuitFormationSeaRenderer.gameObject.activeInHierarchy
                ? pursuitFormationSeaRenderer : formationSeaRenderer;
            Material material = sea.sharedMaterial;
            if (material == null || !material.HasProperty(RippleColorId)) return;

            Color color = Color.Lerp(material.GetColor(RippleColorId), Color.white, formationMarkerLighten);
            float rippleOpacity = material.HasProperty(RippleOpacityId) ? material.GetFloat(RippleOpacityId) : .35f;
            color.a = Mathf.Clamp01(rippleOpacity + formationMarkerOpacityBoost);
            if (color == formationMarkerColor) return;

            formationMarkerColor = color;
            foreach (SpriteRenderer marker in formationMarkers)
                if (marker != null) marker.color = color;
        }
    }
}
