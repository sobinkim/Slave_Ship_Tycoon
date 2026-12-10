using SB.Scripts.Bounty;
using UnityEngine;
using UnityEngine.UIElements;

namespace SB.UI.Bounty
{
    [DisallowMultipleComponent, RequireComponent(typeof(UIDocument))]
    public sealed class BountyPursuitToolkitScreen : MonoBehaviour
    {
        [SerializeField] private UIDocument document;
        [SerializeField] private UIDocument entryDocument;
        [SerializeField] private BountyPursuitController pursuit;
        [Header("Route presentation")]
        [SerializeField, Range(0f, .2f), Tooltip("두 함대 표식을 구분하기 위해 확보하는 항로 비율입니다.")]
        private float minimumMarkerSeparation = .08f;
        private VisualElement root;
        private VisualElement mainRoot;
        private VisualElement hud;
        private VisualElement fill;
        private VisualElement route;
        private VisualElement gap;
        private VisualElement enemyFleetMarker;
        private VisualElement playerFleetMarker;
        private Label hint;
        private Button entry;
        private Button retreat;
        private bool wasActive;
        private float availableAt;
        private DisplayStyle previousBossDisplay;
        private DisplayStyle previousBountyDisplay;

        private void OnEnable()
        {
            if (document == null || entryDocument == null || pursuit == null)
            { Debug.LogError("현상금 UI의 Document, Entry Document, Pursuit를 연결하세요.", this); return; }
            root = document.rootVisualElement;
            mainRoot = entryDocument.rootVisualElement;
            root.Q("pursuitRoot").pickingMode = PickingMode.Ignore;
            root.Q("pursuitRoot").parent.pickingMode = PickingMode.Ignore;
            hud = root.Q("pursuitHud");
            fill = root.Q("escapeFill");
            route = root.Q("pursuitRoute");
            gap = root.Q("fleetGap");
            enemyFleetMarker = root.Q("enemyFleetMarker");
            playerFleetMarker = root.Q("playerFleetMarker");
            if (fill == null || route == null || gap == null || enemyFleetMarker == null || playerFleetMarker == null)
            { Debug.LogError("현상금 프로그레스바의 함대 위치 표식을 확인하세요.", this); root = null; return; }
            hint = root.Q<Label>("pursuitHint");
            if (hint == null)
            { Debug.LogError("현상금 HUD의 결과 안내 요소를 확인하세요.", this); root = null; return; }
            entry = mainRoot.Q<Button>("bountyButton");
            retreat = root.Q<Button>("pursuitRetreat");
            availableAt = Time.unscaledTime + .35f;
            entry.clicked += Enter;
            retreat.clicked += pursuit.Retreat;
            pursuit.Changed += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            if (root == null) return;
            pursuit.Changed -= Refresh;
            entry.clicked -= Enter;
            retreat.clicked -= pursuit.Retreat;
            RestoreEntries();
            root = null;
        }

        private void Enter() { if (Time.unscaledTime >= availableAt) pursuit.EnterDefault(); }

        private void RestoreEntries()
        {
            if (!wasActive) return;
            mainRoot.Q("bossEntry").style.display = previousBossDisplay;
            mainRoot.Q("bountyEntry").style.display = previousBountyDisplay;
            wasActive = false;
        }

        private void Refresh()
        {
            if (root == null) return;
            bool active = pursuit.IsActive;
            if (active && !wasActive)
            {
                previousBossDisplay = mainRoot.Q("bossEntry").resolvedStyle.display;
                previousBountyDisplay = mainRoot.Q("bountyEntry").resolvedStyle.display;
                mainRoot.Q("bossEntry").style.display = DisplayStyle.None;
                mainRoot.Q("bountyEntry").style.display = DisplayStyle.None;
                wasActive = true;
            }
            if (!active) RestoreEntries();
            root.Q("pursuitRoot").EnableInClassList("pursuit-hidden", !active);
            retreat.SetEnabled(active);
            if (active) RefreshProgress();
        }

        private void Update()
        {
            if (root == null) return;
            entry.SetEnabled(pursuit.CanEnter);
            if (pursuit.IsActive) RefreshProgress();
        }

        private void RefreshProgress()
        {
            RefreshFleetPositions();
            bool entering = pursuit.State == PursuitState.Entering;
            bool result = pursuit.State == PursuitState.Result;
            bool chasing = pursuit.State == PursuitState.Chasing;
            hud.EnableInClassList("is-in-range", chasing && pursuit.Motor.IsInAttackRange);
            hud.EnableInClassList("is-out-of-range", chasing && !pursuit.Motor.IsInAttackRange);
            hint.EnableInClassList("pursuit-hidden", !result);
            hud.EnableInClassList("is-bursting", chasing && pursuit.Motor.IsEnemyBursting);
            hud.EnableInClassList("is-success", result && pursuit.Result == PursuitResult.Success);
            hud.EnableInClassList("is-failed", result && pursuit.Result != PursuitResult.Success);
            if (result)
            {
                bool won = pursuit.Result == PursuitResult.Success;
                hint.text = won ? $"추적 성공 · 다이아 {pursuit.Definition.DiamondReward:N0} 획득"
                    : pursuit.Result == PursuitResult.Escaped ? "추적 실패 · 해적선 도주"
                    : "추적 실패 · 아군 함대 전멸";
                hint.tooltip = string.Empty;
                hud.tooltip = "원래 해역으로 복귀합니다";
                return;
            }
            if (entering)
            {
                hud.tooltip = "목적지 도착 전에 메인 해적선을 격침하세요";
                return;
            }
            var motor = pursuit.Motor;
            string range = motor.IsInAttackRange ? "교전 중" : "사거리 이탈";
            string burst = motor.IsEnemyBursting ? "급가속 · " : string.Empty;
            hud.tooltip = burst + range;
        }

        private void RefreshFleetPositions()
        {
            var definition = pursuit.Definition;
            var motor = pursuit.Motor;
            if (definition == null || motor == null) return;
            // Both traveled distances increase. The remaining route uses the enemy's
            // maximum speed, so this denominator cannot grow as the deadline approaches.
            // Both markers therefore move forward, and the enemy reaches 100% at timeout.
            float enemyDistance = definition.InitialGap + motor.EnemyTravelDistance;
            float courseDistance = Mathf.Max(.01f, enemyDistance + pursuit.RemainingSeconds * definition.BurstSpeed);
            float separation = Mathf.Clamp(minimumMarkerSeparation, 0f, .2f);
            float travelScale = 1f - separation;
            float enemyProgress = separation + travelScale * Mathf.Clamp01(enemyDistance / courseDistance);
            float playerProgress = travelScale * Mathf.Clamp01(motor.PlayerTravelDistance / courseDistance);
            fill.style.width = Length.Percent(enemyProgress * 100f);
            gap.style.left = Length.Percent(playerProgress * 100f);
            gap.style.width = Length.Percent(Mathf.Max(0f, enemyProgress - playerProgress) * 100f);
            enemyFleetMarker.style.left = Length.Percent(enemyProgress * 100f);
            playerFleetMarker.style.left = Length.Percent(playerProgress * 100f);
        }
    }
}
