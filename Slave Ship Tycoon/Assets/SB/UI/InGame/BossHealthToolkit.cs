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
        [SerializeField] private BattleManager battleManager;
        [SerializeField] private SB.Scripts.Bounty.BountyPursuitController pursuit;
        private bool pursuitEntering;
        [SerializeField, Min(.01f), Tooltip("보스 포커싱 시 체력바가 차오르는 시간") ]
        private float introductionFillSeconds = 1.8f;
        private Coroutine introductionFill;
        private bool isRevealing;
        private VisualElement hud, fill, damageTrail, timeFill;
        private Label title, timeValue;
        private float healthRatio, damageTrailRatio, damageTrailDelay;
        private int lastDisplayedSecond = -1;
        private EntityHealth health;
        private string defaultBossTitle;

        private void OnEnable()
        {
            if (document == null || presentation == null || battleManager == null)
            {
                Debug.LogError("BossHealthToolkit의 Document, Presentation, Battle Manager를 연결하세요.", this);
                return;
            }
            hud = document.rootVisualElement.Q("bossHealthHud");
            fill = document.rootVisualElement.Q("bossHealthFill");
            if (hud == null || fill == null) return;
            title = hud.Q<Label>("bossHealthTitle");
            defaultBossTitle = title?.text;
            damageTrail = hud.Q("bossHealthDamage");
            timeFill = hud.Q("bossTimeFill");
            timeValue = hud.Q<Label>("bossTimeRemaining");
            presentation.BossChanged += OnBossChanged;
            Bus<StageBattleEndedEvent>.OnEvent += OnBattleEnded;
            if (pursuit != null) pursuit.Changed += OnPursuitChanged;
            OnBossChanged(presentation.CurrentBoss);
        }

        private void OnDisable()
        {
            if (presentation != null) presentation.BossChanged -= OnBossChanged;
            Bus<StageBattleEndedEvent>.OnEvent -= OnBattleEnded;
            if (pursuit != null) pursuit.Changed -= OnPursuitChanged;
            pursuitEntering = false;
            entryFadeController?.Cancel();
            UnbindHealth();
            if (hud != null) hud.style.display = DisplayStyle.None;
            hud = fill = damageTrail = timeFill = null;
            title = timeValue = null;
        }

        private void LateUpdate()
        {
            if (hud == null || health == null) return;
            UpdateTime();
            if (isRevealing || damageTrail == null) return;
            damageTrailDelay = Mathf.Max(0f, damageTrailDelay - Time.deltaTime);
            if (damageTrailDelay <= 0f)
                damageTrailRatio = Mathf.MoveTowards(damageTrailRatio, healthRatio, Time.deltaTime / .6f);
            damageTrail.style.width = Length.Percent(damageTrailRatio * 100f);
        }

        private void UpdateTime()
        {
            if (battleManager == null) return;
            float remaining = battleManager.BossTimeRemaining;
            bool running = battleManager.IsBossCountdownRunning;
            bool urgent = running && remaining <= battleManager.BossTimeWarningSeconds;
            hud.EnableInClassList("is-time-urgent", urgent);
            int seconds = Mathf.CeilToInt(remaining);
            if (timeValue != null && seconds != lastDisplayedSecond)
            {
                timeValue.text = $"{seconds / 60:00}:{seconds % 60:00}";
                lastDisplayedSecond = seconds;
            }
            if (timeFill != null)
                timeFill.style.width = Length.Percent(battleManager.BossTimeLimitSeconds > 0f
                    ? Mathf.Clamp01(remaining / battleManager.BossTimeLimitSeconds) * 100f : 0f);
        }

        private void OnBattleEnded(StageBattleEndedEvent evt)
        {
            UnbindHealth();
            if (hud != null) hud.style.display = DisplayStyle.None;
        }

        private void OnBossChanged(Enemy boss)
        {
            UnbindHealth();
            if (hud == null || fill == null) return;
            health = boss != null ? boss.GetCompo<EntityHealth>() : null;
            if (title != null)
                title.text = boss is SB.Scripts.Boss.Kraken.KrakenPartEnemy ? boss.EntityName : defaultBossTitle;
            if (health == null) { hud.style.display = DisplayStyle.None; return; }
            health.OnHealthChanged += OnHealthChanged;
            isRevealing = true;
            lastDisplayedSecond = -1;
            healthRatio = damageTrailRatio = 0f;
            damageTrailDelay = 0f;
            hud.style.display = DisplayStyle.Flex;
            fill.style.width = Length.Percent(0f);
            if (damageTrail != null) damageTrail.style.width = Length.Percent(0f);
            UpdateTime();
            introductionFill = StartCoroutine(RevealHealth());
            entryFadeController?.Play();
        }

        private void OnHealthChanged(float current, float maximum)
        {
            if (hud == null || fill == null) return;
            if (isRevealing && current > 0f) return;
            hud.style.display = current > 0f ? DisplayStyle.Flex : DisplayStyle.None;
            float ratio = maximum > 0f ? Mathf.Clamp01(current / maximum) : 0f;
            if (ratio < healthRatio && damageTrailRatio <= healthRatio + .001f) damageTrailDelay = .25f;
            healthRatio = ratio;
            damageTrailRatio = Mathf.Max(damageTrailRatio, ratio);
            fill.style.width = Length.Percent(ratio * 100f);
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
                healthRatio = damageTrailRatio = eased * health.NormalizedHealth;
                fill.style.width = Length.Percent(healthRatio * 100f);
                if (damageTrail != null) damageTrail.style.width = Length.Percent(healthRatio * 100f);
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
