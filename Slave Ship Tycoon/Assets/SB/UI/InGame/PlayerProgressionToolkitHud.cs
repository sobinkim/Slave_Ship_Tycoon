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

        [Header("Experience shimmer")]
        [SerializeField, Min(0.1f), Tooltip("빛이 경험치 바를 가로지르는 시간")]
        private float shimmerTravelSeconds = 1.8f;
        [SerializeField, Min(0f), Tooltip("빛이 지나간 뒤 다음 빛이 나타날 때까지의 시간")]
        private float shimmerPauseSeconds = 1.2f;

        private static readonly Color EndpointLight = new Color32(173, 224, 205, 185);
        private static readonly Color ShimmerLight = new Color32(149, 207, 189, 105);

        private VisualElement bar;
        private VisualElement fill;
        private VisualElement course;
        private VisualElement ship;
        private Label levelLabel;
        private Label experienceLabel;
        private Label notice;
        private IVisualElementScheduledItem hideNotice;
        private IVisualElementScheduledItem shimmerUpdate;
        private Coroutine sailingRoutine;
        private float shimmerProgress;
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
            fill.generateVisualContent += DrawExperienceLight;
            shimmerProgress = 0f;
            shimmerUpdate = fill.schedule.Execute(UpdateShimmer).Every(16);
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
            shimmerUpdate?.Pause();
            shimmerUpdate = null;
            if (fill != null) fill.generateVisualContent -= DrawExperienceLight;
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

        private void UpdateShimmer()
        {
            if (displayedProgress <= 0f) return;

            float cycle = shimmerTravelSeconds + shimmerPauseSeconds;
            float nextProgress = Mathf.Clamp01(Mathf.Repeat(Time.unscaledTime, cycle) / shimmerTravelSeconds);
            if (shimmerProgress == nextProgress) return;

            shimmerProgress = nextProgress;
            fill.MarkDirtyRepaint();
        }

        private void DrawExperienceLight(MeshGenerationContext context)
        {
            Rect bounds = fill.contentRect;
            if (bounds.width <= 0f || bounds.height <= 0f) return;

            float halfWidth = bounds.width * 0.23f;
            float center = Mathf.Lerp(bounds.xMin - halfWidth, bounds.xMax + halfWidth, shimmerProgress);
            DrawLightGradient(context, bounds, center - halfWidth, center, ShimmerLight, 0f, 1f);
            DrawLightGradient(context, bounds, center, center + halfWidth, ShimmerLight, 1f, 0f);

            float endpointWidth = Mathf.Min(bounds.width, Mathf.Clamp(bounds.width * 0.045f, 8f, 32f));
            DrawLightGradient(context, bounds, bounds.xMax - endpointWidth, bounds.xMax, EndpointLight, 0f, 1f);
        }

        private static void DrawLightGradient(MeshGenerationContext context, Rect bounds, float from, float to,
            Color tint, float fromOpacity, float toOpacity)
        {
            float left = Mathf.Max(from, bounds.xMin);
            float right = Mathf.Min(to, bounds.xMax);
            if (left >= right) return;

            Color leftColor = tint;
            Color rightColor = tint;
            leftColor.a *= Mathf.Lerp(fromOpacity, toOpacity, Mathf.InverseLerp(from, to, left));
            rightColor.a *= Mathf.Lerp(fromOpacity, toOpacity, Mathf.InverseLerp(from, to, right));

            MeshWriteData mesh = context.Allocate(4, 6);
            mesh.SetNextVertex(new Vertex { position = new Vector3(left, bounds.yMin, Vertex.nearZ), tint = leftColor });
            mesh.SetNextVertex(new Vertex { position = new Vector3(right, bounds.yMin, Vertex.nearZ), tint = rightColor });
            mesh.SetNextVertex(new Vertex { position = new Vector3(right, bounds.yMax, Vertex.nearZ), tint = rightColor });
            mesh.SetNextVertex(new Vertex { position = new Vector3(left, bounds.yMax, Vertex.nearZ), tint = leftColor });
            mesh.SetNextIndex(0);
            mesh.SetNextIndex(1);
            mesh.SetNextIndex(2);
            mesh.SetNextIndex(0);
            mesh.SetNextIndex(2);
            mesh.SetNextIndex(3);
        }

        private void StopSailing()
        {
            if (sailingRoutine != null) StopCoroutine(sailingRoutine);
            sailingRoutine = null;
            ship?.RemoveFromClassList("is-sailing");
        }
    }
}
