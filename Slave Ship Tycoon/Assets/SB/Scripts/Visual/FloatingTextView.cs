using System.Collections;
using TMPro;
using UnityEngine;

namespace SB.Scripts.Visual
{
    [RequireComponent(typeof(RectTransform))]
    public class FloatingTextView : MonoBehaviour, IPoolable
    {
        [SerializeField] private TMP_Text text;
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField, Min(0.01f)] private float duration = 0.7f;
        [SerializeField] private Vector2 moveOffset = new Vector2(0f, 70f);
        [Header("Impact presentation")]
        [SerializeField] private bool useImpactAnimation;
        [SerializeField, Range(0f, 1f)] private float fadeStartNormalized = 0.75f;
        [SerializeField, Min(0.01f)] private float popSeconds = 0.08f;
        [SerializeField, Min(0.01f)] private float settleSeconds = 0.12f;
        [SerializeField, Min(0.01f)] private float entryScale = 0.72f;
        [SerializeField, Min(0.01f)] private float peakScale = 1.18f;
        [SerializeField, Min(0f)] private float entryRisePixels = 14f;

        private RectTransform rectTransform;
        private Coroutine playCoroutine;
        private bool spawnedFromPool;
        private Vector3 initialScale;
        private float currentAlpha = 1f;
        private float playScaleMultiplier = 1f;
        private TMP_FontAsset originalFont;
        private Material originalFontMaterial;
        private float originalFontSize;
        private Color originalFontColor;
        private FontWeight originalFontWeight;
        private FontStyles originalFontStyle;
        private float originalCharacterSpacing;
        private bool originalVertexGradient;
        private VertexGradient originalFontColorGradient;

        public bool IsPlaying => playCoroutine != null && gameObject.activeInHierarchy;

        private void Awake()
        {
            rectTransform = transform as RectTransform;
            initialScale = transform.localScale;

            if (text != null)
            {
                originalFont = text.font;
                originalFontMaterial = text.fontSharedMaterial;
                originalFontSize = text.fontSize;
                originalFontColor = text.color;
                originalFontWeight = text.fontWeight;
                originalFontStyle = text.fontStyle;
                originalCharacterSpacing = text.characterSpacing;
                originalVertexGradient = text.enableVertexGradient;
                originalFontColorGradient = text.colorGradient;
            }

            if (canvasGroup == null)
                canvasGroup = GetComponent<CanvasGroup>();
        }

        public void Play(string message, Vector2 anchoredPosition, float scaleMultiplier = 1f,
            TMP_Text matchStyleSource = null, Vector3 styleWorldHeight = default,
            Camera worldCamera = null, float canvasScaleFactor = 1f, Color? colorOverride = null,
            float riseSpeedMultiplier = 1f)
        {
            if (text == null)
            {
                Debug.LogError($"{nameof(FloatingTextView)} needs a TMP text.", this);
                return;
            }

            if (playCoroutine != null)
                StopCoroutine(playCoroutine);

            rectTransform.anchoredPosition = anchoredPosition;
            text.text = message;
            ApplyTextStyle(matchStyleSource);
            if (colorOverride.HasValue)
            {
                text.enableVertexGradient = false;
                text.color = colorOverride.Value;
            }
            if (matchStyleSource != null && worldCamera != null && styleWorldHeight.sqrMagnitude > 0f)
                scaleMultiplier = CalculateMatchingScale(matchStyleSource, styleWorldHeight, worldCamera, canvasScaleFactor);
            playScaleMultiplier = Mathf.Max(0.01f, scaleMultiplier);
            currentAlpha = 1f;
            transform.localScale = initialScale * playScaleMultiplier * (useImpactAnimation ? entryScale : 1f);

            if (canvasGroup != null)
                canvasGroup.alpha = 1f;

            playCoroutine = StartCoroutine(PlayRoutine(anchoredPosition, riseSpeedMultiplier));
        }


        private void ApplyTextStyle(TMP_Text matchStyleSource)
        {
            if (matchStyleSource != null)
            {
                text.font = matchStyleSource.font;
                text.fontSharedMaterial = matchStyleSource.fontSharedMaterial;
                // Keep the canvas size; the world label's visible height is matched below.
                text.fontSize = originalFontSize;
                text.fontWeight = matchStyleSource.fontWeight;
                text.fontStyle = matchStyleSource.fontStyle;
                Color sourceColor = matchStyleSource.color;
                sourceColor.a = 1f;
                text.color = sourceColor;
                text.enableVertexGradient = matchStyleSource.enableVertexGradient;
                text.colorGradient = matchStyleSource.colorGradient;
                text.characterSpacing = matchStyleSource.characterSpacing;
                return;
            }

            text.font = originalFont;
            text.fontSharedMaterial = originalFontMaterial;
            text.fontSize = originalFontSize;
            text.fontWeight = originalFontWeight;
            text.fontStyle = originalFontStyle;
            text.color = originalFontColor;
            text.enableVertexGradient = originalVertexGradient;
            text.colorGradient = originalFontColorGradient;
            text.characterSpacing = originalCharacterSpacing;
        }

        private float CalculateMatchingScale(TMP_Text matchStyleSource, Vector3 styleWorldHeight,
            Camera worldCamera, float canvasScaleFactor)
        {
            text.ForceMeshUpdate();
            float popupLocalHeight = text.GetRenderedValues(false).y;
            if (popupLocalHeight <= 0.0001f) return 1f;

            Vector3 sourceBottom = matchStyleSource.transform.position;
            Vector3 sourceTop = sourceBottom + styleWorldHeight;
            Vector2 bottomScreen = RectTransformUtility.WorldToScreenPoint(worldCamera, sourceBottom);
            Vector2 topScreen = RectTransformUtility.WorldToScreenPoint(worldCamera, sourceTop);
            float sourcePixelHeight = Vector2.Distance(bottomScreen, topScreen);
            float popupPixelHeight = popupLocalHeight * Mathf.Max(0.01f, canvasScaleFactor);
            return sourcePixelHeight / popupPixelHeight;
        }

        public void Release()
        {
            if (spawnedFromPool && PoolingManager.Instance != null)
                PoolingManager.Instance.Release(this);
            else
                Destroy(gameObject);
        }

        public void SetReferences(TMP_Text targetText, CanvasGroup targetCanvasGroup)
        {
            text = targetText;
            canvasGroup = targetCanvasGroup;
        }

        public void OnSpawnedFromPool()
        {
            spawnedFromPool = true;

            if (canvasGroup != null)
                canvasGroup.alpha = 1f;
        }

        public void OnDespawnedToPool()
        {
            if (playCoroutine != null)
            {
                StopCoroutine(playCoroutine);
                playCoroutine = null;
            }

            spawnedFromPool = false;
            playScaleMultiplier = 1f;
            transform.localScale = initialScale;
        }

        private IEnumerator PlayRoutine(Vector2 startPosition, float riseSpeedMultiplier)
        {
            Vector2 travel = new Vector2(moveOffset.x, moveOffset.y * riseSpeedMultiplier);
            float entryRise = entryRisePixels * riseSpeedMultiplier;
            float time = 0f;

            while (time < duration)
            {
                time += Time.deltaTime;
                float progress = Mathf.Clamp01(time / duration);

                if (useImpactAnimation)
                {
                    float pop = Mathf.Clamp01(time / Mathf.Max(0.01f, popSeconds));
                    float settle = Mathf.Clamp01((time - popSeconds) / Mathf.Max(0.01f, settleSeconds));
                    float scale = time < popSeconds
                        ? Mathf.Lerp(entryScale, peakScale, 1f - Mathf.Pow(1f - pop, 3f))
                        : Mathf.Lerp(peakScale, 1f, Mathf.SmoothStep(0f, 1f, settle));
                    transform.localScale = initialScale * playScaleMultiplier * scale;
                    rectTransform.anchoredPosition = startPosition + travel * progress +
                        Vector2.up * (entryRise * (1f - Mathf.Pow(1f - pop, 3f)));
                    currentAlpha = 1f - Mathf.SmoothStep(0f, 1f,
                        Mathf.InverseLerp(fadeStartNormalized, 1f, progress));
                }
                else
                {
                    rectTransform.anchoredPosition = Vector2.Lerp(startPosition, startPosition + travel, progress);
                    currentAlpha = 1f - progress;
                }
                if (canvasGroup != null) canvasGroup.alpha = currentAlpha;

                yield return null;
            }

            playCoroutine = null;

            Release();
        }
    }
}
