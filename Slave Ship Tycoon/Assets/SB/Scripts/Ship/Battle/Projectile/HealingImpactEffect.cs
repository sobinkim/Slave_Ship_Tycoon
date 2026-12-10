using SB.Core.EventBus;
using UnityEngine;

namespace SB.Scripts.Projectiles
{
    public sealed class HealingImpactEffect : MonoBehaviour, IPoolable
    {
        [Header("References")]
        [SerializeField] private PixelEffectAnimation impactAnimation;

        [Header("Sorting")]
        [SerializeField] private int baseSortingOrder = 4500;
        [SerializeField] private float sortingOrderPerUnit = 100f;

        private bool isPlaying;

        private void Awake()
        {
            if (impactAnimation == null)
                Debug.LogError("Healing impact requires a pixel animation.", this);
        }

        private void OnEnable()
        {
            Bus<StageBattleEndedEvent>.OnEvent += HandleBattleEnded;
        }

        private void OnDisable()
        {
            Bus<StageBattleEndedEvent>.OnEvent -= HandleBattleEnded;
            StopAnimation();
        }

        public void Play(float restoredHealth)
        {
            if (restoredHealth <= 0f || impactAnimation == null)
                return;

            impactAnimation.SetSortingOrder(baseSortingOrder +
                Mathf.RoundToInt(-transform.position.y * sortingOrderPerUnit));
            impactAnimation.Play();
            isPlaying = true;
        }

        private void Update()
        {
            if (isPlaying && !impactAnimation.IsPlaying)
                Release();
        }

        private void HandleBattleEnded(StageBattleEndedEvent evt) { Release(); }

        private void Release()
        {
            if (!isPlaying) return;
            StopAnimation();
            if (PoolingManager.Instance != null) PoolingManager.Instance.Release(this);
            else gameObject.SetActive(false);
        }

        private void StopAnimation()
        {
            isPlaying = false;
            if (impactAnimation != null) impactAnimation.Stop();
        }

        public void OnSpawnedFromPool() => StopAnimation();
        public void OnDespawnedToPool() => StopAnimation();
    }
}
