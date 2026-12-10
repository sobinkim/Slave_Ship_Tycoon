using UnityEngine;

namespace SB.Scripts.Bounty
{
    [DisallowMultipleComponent, DefaultExecutionOrder(400)]
    public sealed class PursuitRushWindEffect : MonoBehaviour
    {
        [Header("Scene references")]
        [SerializeField] private BountyPursuitController pursuit;
        [SerializeField] private SeaCreatureSurvivalDirector voyage;
        [SerializeField, Tooltip("보스 입장의 아군 질주에서도 같은 바람을 사용합니다. 명시적으로 연결합니다.")]
        private SB.Scripts.Visual.BossBattlePresentation bossPresentation;
        [SerializeField] private Camera gameplayCamera;
        [SerializeField] private MeshFilter windMeshFilter;
        [SerializeField] private MeshRenderer windRenderer;

        [Header("Distance and speed response")]
        [SerializeField, Range(0f, .95f), Tooltip("순항→적 급가속 속도 구간에서 바람이 시작되는 비율입니다. 현재 0.2는 실제 속도 4.36부터입니다.")]
        private float windStartSpeedProgress = .2f;
        [SerializeField, Range(.01f, 1f), Tooltip("속도에 따른 바람 강도가 최대가 되는 비율입니다. 현재 0.65는 실제 속도 약 5.4입니다.")]
        private float windFullSpeedProgress = .65f;
        [SerializeField, Min(.01f), Tooltip("최소 추종 거리보다 이만큼 더 벌어지면 바람 밀도가 최대가 됩니다.")]
        private float additionalGapForFullWind = 3.5f;
        [SerializeField, Range(0f, 1f), Tooltip("적에게 따라붙은 상태에서 빠르게 달릴 때 남기는 바람의 비율입니다.")]
        private float closeRangeStrength = .12f;
        [SerializeField, Min(.01f)] private float fadeInSeconds = .6f;
        [SerializeField, Min(.01f)] private float fadeOutSeconds = .35f;
        [SerializeField, Range(0f, 1f), Tooltip("Wind strength at normal voyage cruise speed.")]
        private float voyageWindStrength = .5f;

        [Header("Wind appearance")]
        [SerializeField, Tooltip("게임 카메라 기준 0~1 좌표입니다. 전투 영역 안에서만 바람을 표시합니다.")]
        private Rect viewportArea = new Rect(0f, .44f, 1f, .4f);
        [SerializeField, Range(1, Capacity)] private int maximumStreaks = 16;
        [SerializeField] private Color windTint = new Color(.68f, .82f, .86f, .48f);
        [SerializeField, Tooltip("화면 너비를 기준으로 한 바람 줄기의 최소·최대 길이입니다.")]
        private Vector2 lengthViewport = new Vector2(.12f, .28f);
        [SerializeField, Tooltip("화면 높이를 기준으로 한 바람 줄기의 최소·최대 두께입니다.")]
        private Vector2 thicknessViewport = new Vector2(.0007f, .0015f);
        [SerializeField, Min(.01f), Tooltip("순항 속도 기준으로 1초에 지나가는 화면 너비입니다. 실제 아군 속도 비율이 곱해집니다.")]
        private float viewportWidthsPerSecond = 2.025f;
        [SerializeField, Range(0f, 1f), Tooltip("함선과 포탄을 읽기 쉽도록 화면 중앙의 바람을 옅게 합니다.")]
        private float centerOpacity = .45f;
        [SerializeField, Min(.31f)] private float cameraDistance = 9f;

        private const int Capacity = 24;
        private const int Stations = 5;
        private readonly System.Random windRandom = new System.Random();
        private readonly Streak[] streaks = new Streak[Capacity];
        private Vector3[] vertices;
        private Color32[] colors;
        private Mesh windMesh;
        private float strength;

        private struct Streak
        {
            public bool Active;
            public float X, Y, Length, Thickness, Speed, Bend, Age;
        }

        public float Strength => strength;
        public int VisibleStreakCount { get; private set; }

        private void Awake()
        {
            if ((pursuit == null && bossPresentation == null && voyage == null) || gameplayCamera == null || windMeshFilter == null ||
                windRenderer == null || windRenderer.sharedMaterial == null)
            {
                Debug.LogError("추적 질주 바람의 컨트롤러·카메라·메시·재질 참조를 연결하세요.", this);
                enabled = false;
                return;
            }

            vertices = new Vector3[Capacity * Stations * 2];
            colors = new Color32[vertices.Length];
            var uvs = new Vector2[vertices.Length];
            var triangles = new int[Capacity * (Stations - 1) * 6];
            int triangle = 0;
            for (int i = 0; i < Capacity; i++)
            {
                int first = i * Stations * 2;
                for (int station = 0; station < Stations; station++)
                {
                    int vertex = first + station * 2;
                    float u = station / (float)(Stations - 1);
                    uvs[vertex] = new Vector2(u, 0f);
                    uvs[vertex + 1] = new Vector2(u, 1f);
                    if (station == Stations - 1) continue;
                    triangles[triangle++] = vertex;
                    triangles[triangle++] = vertex + 1;
                    triangles[triangle++] = vertex + 2;
                    triangles[triangle++] = vertex + 2;
                    triangles[triangle++] = vertex + 1;
                    triangles[triangle++] = vertex + 3;
                }
            }
            windMesh = new Mesh { name = "Pursuit Rush Wind (Runtime)" };
            windMesh.MarkDynamic();
            windMesh.vertices = vertices;
            windMesh.colors32 = colors;
            windMesh.uv = uvs;
            windMesh.triangles = triangles;
            windMeshFilter.sharedMesh = windMesh;
            ClearWind();
        }

        private void LateUpdate()
        {
            if (windMesh == null) return;
            bool bossRush = bossPresentation != null && bossPresentation.IsIntroductionPlaying;
            bool pursuitRunning = pursuit != null && pursuit.State != PursuitState.Inactive &&
                pursuit.State != PursuitState.Entering;
            bool voyageRunning = voyage != null && voyage.IsRunning;
            if (!bossRush && !pursuitRunning && !voyageRunning)
            {
                ClearWind();
                return;
            }
            float deltaTime = Time.deltaTime;
            if (deltaTime <= 0f) return;

            BountyPursuitMotor motor = pursuit != null ? pursuit.Motor : null;
            BountyPursuitDefinition definition = pursuit != null ? pursuit.Definition : null;
            float target = 0f;
            float speedRatio = pursuitRunning && definition != null && motor != null
                ? motor.PlayerSpeed / definition.CruiseSpeed : 1f;
            if (bossRush)
            {
                target = bossPresentation.IntroWindStrength;
                speedRatio = bossPresentation.IntroWindSpeedRatio;
            }
            else if (pursuit != null && pursuit.State == PursuitState.Chasing && motor != null && motor.IsRunning && definition != null)
            {
                float speedProgress = Mathf.InverseLerp(definition.CruiseSpeed, definition.BurstSpeed, motor.PlayerSpeed);
                float speed = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(windStartSpeedProgress,
                    Mathf.Max(windStartSpeedProgress + .01f, windFullSpeedProgress), speedProgress));
                float distance = Mathf.InverseLerp(motor.FollowDistance,
                    motor.FollowDistance + additionalGapForFullWind, motor.Gap);
                target = speed * Mathf.Lerp(closeRangeStrength, 1f, Mathf.SmoothStep(0f, 1f, distance));
            }
            else if (!pursuitRunning && voyageRunning)
            {
                float speedProgress = Mathf.Clamp01(voyage.SailingSpeed / voyage.CruiseSpeed);
                speedRatio = Mathf.Lerp(.65f, 1.15f, speedProgress);
                if (voyage.IsSailing)
                    target = voyageWindStrength * Mathf.SmoothStep(0f, 1f, speedProgress);
            }
            strength = Mathf.MoveTowards(strength, target,
                deltaTime / Mathf.Max(.01f, target > strength ? fadeInSeconds : fadeOutSeconds));
            if (strength <= .001f)
            {
                ClearWind();
                return;
            }

            int count = Mathf.CeilToInt(Mathf.Clamp(maximumStreaks, 1, Capacity) * strength);
            float travel = viewportArea.width * viewportWidthsPerSecond * speedRatio * deltaTime;
            Vector3 origin = gameplayCamera.ViewportToWorldPoint(new Vector3(0f, 0f, cameraDistance));
            Vector3 right = gameplayCamera.ViewportToWorldPoint(new Vector3(1f, 0f, cameraDistance)) - origin;
            Vector3 up = gameplayCamera.ViewportToWorldPoint(new Vector3(0f, 1f, cameraDistance)) - origin;

            for (int i = 0; i < Capacity; i++)
            {
                if (i >= count)
                {
                    streaks[i].Active = false;
                    HideStreak(i);
                    continue;
                }
                if (!streaks[i].Active) SpawnStreak(i, true);
                Streak streak = streaks[i];
                streak.X -= travel * streak.Speed;
                streak.Age += deltaTime;
                if (streak.X + streak.Length < viewportArea.xMin)
                {
                    SpawnStreak(i, false);
                    streak = streaks[i];
                }
                streaks[i] = streak;
                DrawStreak(i, streak, origin, right, up);
            }
            VisibleStreakCount = count;
            windMesh.vertices = vertices;
            windMesh.colors32 = colors;
            windMesh.RecalculateBounds();
            windRenderer.enabled = true;
        }

        private void SpawnStreak(int index, bool scatter)
        {
            float length = RandomBetween(lengthViewport.x, lengthViewport.y);
            streaks[index] = new Streak {
                Active = true,
                X = scatter ? RandomBetween(viewportArea.xMin - length, viewportArea.xMax) : viewportArea.xMax,
                Y = RandomBetween(viewportArea.yMin, viewportArea.yMax),
                Length = length,
                Thickness = RandomBetween(thicknessViewport.x, thicknessViewport.y),
                Speed = RandomBetween(.8f, 1.2f),
                Bend = RandomBetween(-.0015f, .0015f)
            };
        }

        private void DrawStreak(int index, Streak streak, Vector3 origin, Vector3 right, Vector3 up)
        {
            float appear = Mathf.Clamp01(streak.Age / .12f);
            float leave = Mathf.Clamp01((streak.X + streak.Length - viewportArea.xMin) / streak.Length);
            Color tint = windTint;
            float edge = Mathf.Clamp01(Mathf.Abs(streak.X + streak.Length * .5f - .5f) * 2f);
            tint.a *= Mathf.Sqrt(strength) * appear * leave * Mathf.Lerp(centerOpacity, 1f, edge);
            int first = index * Stations * 2;
            for (int station = 0; station < Stations; station++)
            {
                float u = station / (float)(Stations - 1);
                float arc = Mathf.Sin(u * Mathf.PI);
                float halfWidth = streak.Thickness * .5f * Mathf.Sqrt(Mathf.Max(0f, arc));
                Vector3 center = origin + right * (streak.X + u * streak.Length) +
                    up * (streak.Y + arc * streak.Bend);
                int vertex = first + station * 2;
                vertices[vertex] = transform.InverseTransformPoint(center - up * halfWidth);
                vertices[vertex + 1] = transform.InverseTransformPoint(center + up * halfWidth);
                colors[vertex] = colors[vertex + 1] = tint;
            }
        }

        private void HideStreak(int index)
        {
            int first = index * Stations * 2;
            for (int i = first; i < first + Stations * 2; i++) colors[i] = new Color32(0, 0, 0, 0);
        }

        private float RandomBetween(float minimum, float maximum) =>
            Mathf.Lerp(minimum, maximum, (float)windRandom.NextDouble());

        private void ClearWind()
        {
            strength = 0f;
            VisibleStreakCount = 0;
            for (int i = 0; i < Capacity; i++) streaks[i].Active = false;
            if (windRenderer != null) windRenderer.enabled = false;
        }

        private void OnDisable() => ClearWind();

        private void OnDestroy()
        {
            if (windMeshFilter != null && windMeshFilter.sharedMesh == windMesh) windMeshFilter.sharedMesh = null;
            if (windMesh != null) Destroy(windMesh);
        }
    }
}
