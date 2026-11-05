using SB.Core;
using SB.Core.EventBus;
using SB.Scripts;
using SB.Scripts.Visual;
using UnityEngine;
using UnityEngine.UIElements;

namespace SB.UI.InGame
{
    [DisallowMultipleComponent, RequireComponent(typeof(UIDocument))]
    public sealed class BossHealthToolkit : MonoBehaviour
    {
        [SerializeField] private UIDocument document;
        [SerializeField] private EntryFadeToolkit entryFadeController;
        [SerializeField] private BossBattlePresentation presentation;
        [SerializeField] private SB.Scripts.Bounty.BountyPursuitController pursuit;
        private bool pursuitEntering;
        [SerializeField, Min(.01f), Tooltip("보스 포커싱 시 체력바가 차오르는 시간") ]
        private float introductionFillSeconds = 1.8f;
        private Coroutine introductionFill;
        private bool isRevealing;
        private VisualElement hud, fill;
        private EntityHealth health;

        private void OnEnable()
        {
            if (document == null || presentation == null)
            {
                Debug.LogError("BossHealthToolkit의 Document와 Presentation을 연결하세요.", this);
                return;
            }
            hud = document.rootVisualElement.Q("bossHealthHud");
            fill = document.rootVisualElement.Q("bossHealthFill");
            if (hud == null || fill == null) return;
            presentation.BossChanged += OnBossChanged;
            if (pursuit != null) pursuit.Changed += OnPursuitChanged;
            OnBossChanged(presentation.CurrentBoss);
        }

        private void OnDisable()
        {
            if (presentation != null) presentation.BossChanged -= OnBossChanged;
            if (pursuit != null) pursuit.Changed -= OnPursuitChanged;
            pursuitEntering = false;
            entryFadeController?.Cancel();
            UnbindHealth();
            if (hud != null) hud.style.display = DisplayStyle.None;
            hud = fill = null;
        }

        private void OnBossChanged(Enemy boss)
        {
            UnbindHealth();
            if (hud == null || fill == null) return;
            health = boss != null ? boss.GetCompo<EntityHealth>() : null;
            if (health == null) { hud.style.display = DisplayStyle.None; return; }
            health.OnHealthChanged += OnHealthChanged;
            isRevealing = true;
            hud.style.display = DisplayStyle.Flex;
            fill.style.width = Length.Percent(0f);
            introductionFill = StartCoroutine(RevealHealth());
            entryFadeController?.Play();
        }

        private void OnHealthChanged(float current, float maximum)
        {
            if (hud == null || fill == null) return;
            if (isRevealing && current > 0f) return;
            hud.style.display = current > 0f ? DisplayStyle.Flex : DisplayStyle.None;
            fill.style.width = Length.Percent(maximum > 0f ? Mathf.Clamp01(current / maximum) * 100f : 0f);
        }

        private System.Collections.IEnumerator RevealHealth()
        {
            // BossChanged is raised immediately before the introduction begins.
            yield return null;
            while (presentation.IsIntroductionPlaying && presentation.IntroBossFocusWeight < .9f)
                yield return null;
            float elapsed = 0f;
            while (health != null && health.CurrentHealth > 0f &&
                   presentation.IsIntroductionPlaying && elapsed < introductionFillSeconds)
            {
                hud.style.display = DisplayStyle.Flex;
                elapsed += Time.deltaTime;
                float progress = Mathf.Clamp01(elapsed / introductionFillSeconds);
                float eased = 1f - (1f - progress) * (1f - progress);
                fill.style.width = Length.Percent(eased * Mathf.Clamp01(health.CurrentHealth / health.MaxHealth) * 100f);
                yield return null;
            }
            isRevealing = false;
            introductionFill = null;
            if (health != null) OnHealthChanged(health.CurrentHealth, health.MaxHealth);
        }

        private void OnPursuitChanged()
        {
            bool entering = pursuit.State == SB.Scripts.Bounty.PursuitState.Entering;
            if (entering && !pursuitEntering) entryFadeController?.Play();
            pursuitEntering = entering;
            if (!pursuit.IsActive) entryFadeController?.Cancel();
        }

        private void UnbindHealth()
        {
            if (introductionFill != null) StopCoroutine(introductionFill);
            introductionFill = null;
            isRevealing = false;
            if (health != null) health.OnHealthChanged -= OnHealthChanged;
            health = null;
        }
    }
}
