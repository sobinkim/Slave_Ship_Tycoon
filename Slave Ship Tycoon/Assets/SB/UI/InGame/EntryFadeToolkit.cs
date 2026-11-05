using UnityEngine;
using UnityEngine.UIElements;

namespace SB.UI.InGame
{
    [DisallowMultipleComponent, RequireComponent(typeof(UIDocument))]
    public sealed class EntryFadeToolkit : MonoBehaviour
    {
        [SerializeField] private UIDocument document;
        [SerializeField, Min(.01f), Tooltip("운송 전환 전에 기존 화면이 서서히 어두워지는 시간입니다.")]
        private float coverSeconds = .45f;
        [SerializeField, Min(0f)] private float darkHoldSeconds = .2f;
        [SerializeField, Min(.01f)] private float revealSeconds = 1f;
        private VisualElement overlay;
        private bool playing;
        private float elapsed;
        private bool covering;
        private float coverStartOpacity;
        public bool IsPlaying => playing;
        public bool CanBlendEntry => playing && !covering;
        public VisualElement Overlay => overlay;
        public bool IsCovered => playing && covering && elapsed >= coverSeconds;

        private void OnEnable()
        {
            overlay = document != null ? document.rootVisualElement.Q("bossEntryFade") : null;
            Cancel();
        }

        private void OnDisable() => Cancel();

        public void Play()
        {
            if (!isActiveAndEnabled || overlay == null) return;
            elapsed = 0f;
            playing = true;
            covering = false;
            overlay.style.opacity = 1f;
            overlay.style.display = DisplayStyle.Flex;
        }

        public bool FadeOut()
        {
            if (!isActiveAndEnabled || overlay == null) return false;
            coverStartOpacity = playing ? overlay.style.opacity.value : 0f;
            elapsed = 0f;
            playing = true;
            covering = true;
            overlay.style.opacity = coverStartOpacity;
            overlay.style.display = DisplayStyle.Flex;
            return true;
        }

        private void Update()
        {
            if (!playing) return;
            elapsed += Time.unscaledDeltaTime;
            if (covering)
            {
                float coverProgress = Mathf.Clamp01(elapsed / Mathf.Max(.01f, coverSeconds));
                overlay.style.opacity = Mathf.Lerp(coverStartOpacity, 1f, Mathf.SmoothStep(0f, 1f, coverProgress));
                return;
            }
            float progress = Mathf.Clamp01((elapsed - darkHoldSeconds) / revealSeconds);
            overlay.style.opacity = 1f - Mathf.SmoothStep(0f, 1f, progress);
            if (progress >= 1f) Cancel();
        }

        public void Cancel()
        {
            playing = false;
            covering = false;
            elapsed = 0f;
            if (overlay == null) return;
            overlay.style.opacity = 0f;
            overlay.style.display = DisplayStyle.None;
        }
    }
}
