using System.Collections;
using SB.Core.EventBus;
using SB.Scripts.Currency;
using SB.Scripts.Progression;
using UnityEngine;
using UnityEngine.UIElements;

namespace SB.UI.InGame
{
    [DisallowMultipleComponent]
    public sealed class PlayerProgressionToolkitHud : MonoBehaviour
    {
        [SerializeField] private UIDocument document;
        [SerializeField] private PlayerProgressionManager playerProgression;
        [Header("Voyage presentation")]
        [SerializeField, Min(0.05f), Tooltip("경험치를 얻을 때 배가 다음 위치까지 이동하는 시간")]
        private float sailingSeconds = 0.4f;
        [SerializeField, Min(0f), Tooltip("레벨업 시 항로 끝에 도착한 뒤 다음 항로로 출발하기 전 머무는 시간")]
        private float arrivalHoldSeconds = 0.08f;
        [SerializeField, Min(0.1f)] private float levelNoticeSeconds = 1.4f;

        private VisualElement bar;
        private VisualElement fill;
        private VisualElement course;
        private VisualElement ship;
        private Label levelLabel;
        private Label experienceLabel;
        private Label notice;
        private IVisualElementScheduledItem hideNotice;
        private Coroutine sailingRoutine;
        private int displayedLevel;
        private int targetLevel;
        private float displayedProgress;
        private float targetProgress;

        private void OnEnable()
        {
            if (document == null || playerProgression == null)
            {
                Debug.LogError("PlayerProgressionToolkitHud의 Document와 Player Progression을 연결하세요.", this);
                return;
            }
            VisualElement root = document.rootVisualElement;
            bar = root.Q("playerLevelBar");
            fill = root.Q("experienceFill");
            course = root.Q("experienceCourse");
            ship = root.Q("experienceShip");
            levelLabel = root.Q<Label>("playerLevel");
            experienceLabel = root.Q<Label>("playerExperience");
            notice = root.Q<Label>("levelNotice");
            if (course == null || ship == null || fill == null)
            {
                Debug.LogError("경험치 항로와 함선 UI 요소를 확인하세요.", this);
                return;
            }
            course.RegisterCallback<GeometryChangedEvent>(OnCourseGeometryChanged);
            Bus<PlayerProgressionChangedEvent>.OnEvent += OnProgressionChanged;
            Refresh(true);
        }

        private void Start() => Refresh(true);

        private void OnDisable()
        {
            Bus<PlayerProgressionChangedEvent>.OnEvent -= OnProgressionChanged;
            hideNotice?.Pause();
            hideNotice = null;
            StopSailing();
            course?.UnregisterCallback<GeometryChangedEvent>(OnCourseGeometryChanged);
            notice?.AddToClassList("hidden");
        }

        private void OnProgressionChanged(PlayerProgressionChangedEvent evt)
        {
            Refresh(false);
            if (evt.LevelsGained <= 0 || notice == null) return;
            notice.text = $"레벨 업!  +{evt.LevelsGained} 포인트";
            notice.RemoveFromClassList("hidden");
            hideNotice?.Pause();
            hideNotice = notice.schedule.Execute(() => notice.AddToClassList("hidden"))
                .StartingIn((long)(levelNoticeSeconds * 1000f));
        }

        private void Refresh(bool snap)
        {
            if (bar == null || fill == null || levelLabel == null || experienceLabel == null || playerProgression == null) return;
            levelLabel.text = $"Lv. {playerProgression.Level}";
            experienceLabel.text = $"{CurrencyTextFormatter.Format(playerProgression.Experience)} / {CurrencyTextFormatter.Format(playerProgression.RequiredExperience)}";
            targetLevel = playerProgression.Level;
            targetProgress = (float)((double)playerProgression.Experience / playerProgression.RequiredExperience);
            if (snap || displayedLevel > targetLevel)
            {
                StopSailing();
                displayedLevel = targetLevel;
                displayedProgress = targetProgress;
                DrawVoyage();
            }
            else if (sailingRoutine == null && (displayedLevel < targetLevel || displayedProgress != targetProgress))
                sailingRoutine = StartCoroutine(Sail());
            bar.tooltip = $"경험치 {playerProgression.Experience:N0} / {playerProgression.RequiredExperience:N0} · 보유 스탯 포인트 {playerProgression.AvailablePoints:N0}";
        }

        private IEnumerator Sail()
        {
            yield return null;
            ship.AddToClassList("is-sailing");
            while (displayedLevel < targetLevel || Mathf.Abs(displayedProgress - targetProgress) > 0.00001f)
            {
                bool arriving = displayedLevel < targetLevel;
                float from = displayedProgress;
                float destination = arriving ? 1f : targetProgress;
                float elapsed = 0f;
                while (elapsed < sailingSeconds)
                {
                    elapsed += Time.unscaledDeltaTime;
                    displayedProgress = Mathf.Lerp(from, destination, Mathf.SmoothStep(0f, 1f, elapsed / sailingSeconds));
                    DrawVoyage();
                    yield return null;
                }
                displayedProgress = destination;
                DrawVoyage();
                if (arriving)
                {
                    if (arrivalHoldSeconds > 0f) yield return new WaitForSecondsRealtime(arrivalHoldSeconds);
                    displayedLevel = targetLevel;
                    displayedProgress = 0f;
                    DrawVoyage();
                }
            }
            displayedProgress = targetProgress;
            DrawVoyage();
            ship.RemoveFromClassList("is-sailing");
            sailingRoutine = null;
        }

        private void OnCourseGeometryChanged(GeometryChangedEvent evt) => DrawVoyage();

        private void DrawVoyage()
        {
            if (course == null || ship == null || fill == null) return;
            float progress = Mathf.Clamp01(displayedProgress);
            fill.style.width = Length.Percent(progress * 100f);
            float width = course.resolvedStyle.width;
            if (!float.IsNaN(width) && width > 0f)
                ship.style.left = Mathf.Round(width * progress / 2f) * 2f;
        }

        private void StopSailing()
        {
            if (sailingRoutine != null) StopCoroutine(sailingRoutine);
            sailingRoutine = null;
            ship?.RemoveFromClassList("is-sailing");
        }
    }
}
