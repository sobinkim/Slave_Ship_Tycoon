using TMPro;
using UnityEngine;

namespace SB.Scripts.Bounty
{
    [DisallowMultipleComponent]
    public sealed class PursuitAwarenessEffect : MonoBehaviour
    {
        [SerializeField] private Ship owner;
        [SerializeField] private TextMeshPro label;
        [SerializeField, Min(.01f)] private float durationSeconds = .48f;
        [SerializeField, Min(.01f)] private float popSeconds = .07f;
        [SerializeField, Min(.01f)] private float settleSeconds = .1f;
        [SerializeField, Range(0f, 1f)] private float fadeStartNormalized = .65f;
        [SerializeField, Min(.01f)] private float entryScale = .55f;
        [SerializeField, Min(.01f)] private float peakScale = 1.16f;
        [SerializeField, Min(0f)] private float riseDistance = .12f;

        private Vector3 labelOrigin;
        private Vector3 labelScale;
        private Color labelColor;
        private int spawnGeneration;
        private float elapsedSeconds;
        private bool isPlaying;

        public bool IsPlaying => isPlaying;

        private void Awake()
        {
            if (label == null) return;
            labelOrigin = label.transform.localPosition;
            labelScale = label.transform.localScale;
            labelColor = label.color;
            label.enabled = false;
        }

        public void Play()
        {
            if (owner == null || label == null || !owner.isActiveAndEnabled || owner.IsDead) return;
            spawnGeneration = owner.SpawnGeneration;
            elapsedSeconds = 0f;
            isPlaying = true;
            enabled = true;
            label.enabled = true;
            Refresh();
        }

        public void Cancel()
        {
            isPlaying = false;
            if (label != null) label.enabled = false;
            enabled = false;
        }

        private void LateUpdate()
        {
            if (!isPlaying) return;
            if (owner == null || !owner.isActiveAndEnabled || owner.IsDead || owner.SpawnGeneration != spawnGeneration)
            {
                Cancel();
                return;
            }
            elapsedSeconds += Time.deltaTime;
            if (elapsedSeconds >= durationSeconds) { Cancel(); return; }
            Refresh();
        }

        private void Refresh()
        {
            float pop = Mathf.Clamp01(elapsedSeconds / Mathf.Max(.01f, popSeconds));
            float rise = 1f - Mathf.Pow(1f - pop, 3f);
            float settle = Mathf.Clamp01((elapsedSeconds - popSeconds) / Mathf.Max(.01f, settleSeconds));
            float scale = elapsedSeconds < popSeconds
                ? Mathf.Lerp(entryScale, peakScale, rise)
                : Mathf.Lerp(peakScale, 1f, Mathf.SmoothStep(0f, 1f, settle));
            label.transform.localPosition = labelOrigin + Vector3.up * (riseDistance * rise);
            label.transform.localScale = labelScale * scale;
            Color color = labelColor;
            color.a *= 1f - Mathf.SmoothStep(0f, 1f,
                Mathf.InverseLerp(fadeStartNormalized, 1f, elapsedSeconds / durationSeconds));
            label.color = color;
        }

        private void OnDisable()
        {
            isPlaying = false;
            if (label != null) label.enabled = false;
        }
    }
}
