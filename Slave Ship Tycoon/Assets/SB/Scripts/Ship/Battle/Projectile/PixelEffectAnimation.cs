using UnityEngine;

namespace SB.Scripts.Projectiles
{
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class PixelEffectAnimation : MonoBehaviour
    {
        [SerializeField] private Sprite[] frames = System.Array.Empty<Sprite>();
        [SerializeField, Min(1f)] private float framesPerSecond = 20f;
        [SerializeField] private bool playOnEnable;

        private SpriteRenderer spriteRenderer;
        private float elapsed;

        public bool IsPlaying { get; private set; }

        private void Awake() => spriteRenderer = GetComponent<SpriteRenderer>();

        private void OnEnable()
        {
            if (playOnEnable) Play();
        }

        private void OnDisable() => Stop();

        public void SetSortingOrder(int order) => spriteRenderer.sortingOrder = order;

        internal void Play(Sprite[] spriteFrames, float frameRate)
        {
            frames = spriteFrames;
            framesPerSecond = frameRate;
            Play();
        }

        public void Play()
        {
            if (frames.Length == 0) return;
            elapsed = 0f;
            IsPlaying = true;
            spriteRenderer.sprite = frames[0];
            spriteRenderer.enabled = true;
        }

        public void Stop()
        {
            IsPlaying = false;
            spriteRenderer.enabled = false;
        }

        private void Update()
        {
            if (!IsPlaying) return;
            elapsed += Time.deltaTime;
            int frame = (int)(elapsed * framesPerSecond);
            if (frame >= frames.Length) Stop();
            else spriteRenderer.sprite = frames[frame];
        }
    }
}
