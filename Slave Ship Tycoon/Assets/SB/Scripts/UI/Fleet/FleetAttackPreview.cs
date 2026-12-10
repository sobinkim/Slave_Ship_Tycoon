using System.Text;
using SB.Scripts.AttackCompo;
using SB.Scripts.Fleet;
using TMPro;
using UnityEngine;

namespace SB.Scripts.UI.Fleet
{
    public sealed class FleetAttackPreview : MonoBehaviour
    {
        [SerializeField] private TMP_Text shipNameText;
        [SerializeField] private TMP_Text attackInfoText;
        [SerializeField] private TMP_Text targetSummaryText;
        [SerializeField, Tooltip("전열, 중열, 후열 순서")]
        private UnityEngine.UI.Image[] enemyColumns = new UnityEngine.UI.Image[3];
        [SerializeField] private Color idleColor = new Color(.13f, .17f, .21f);
        [SerializeField] private Color priorityColor = new Color(.60f, .29f, .12f);

        public void Refresh(EscortShipData shipData, int slotIndex)
        {
            for (int i = 0; i < enemyColumns.Length; i++)
                if (enemyColumns[i] != null) enemyColumns[i].color = idleColor;
            if (shipData == null || shipData.ShipPrefab == null)
            {
                shipNameText.text = slotIndex >= 0 ? "빈 슬롯" : "함선을 선택하세요";
                attackInfoText.text = slotIndex >= 0
                    ? "아래 보유 함선을 누르면 이 슬롯에 배치됩니다."
                    : "배치된 함선을 누르면 공격 우선순위를 확인할 수 있습니다.";
                targetSummaryText.text = "공격 대상";
                return;
            }
            string position = slotIndex >= 0
                ? " · " + PlayerFleetLoadout.GetFormationPositionLabel(slotIndex) : "";
            shipNameText.text = shipData.DisplayName + position;
            var healingAttack = shipData.ShipPrefab.GetComponentInChildren<HealingProjectileAttackCompo>(true);
            if (healingAttack != null)
            {
                targetSummaryText.text = "아군 전열 → 중열 → 후열";
                string healDescription = healingAttack.HealByMaxHealth
                    ? $"최대 체력의 {healingAttack.MaxHealthHealRatio * 100f:0.#}%"
                    : $"HP {healingAttack.HealAmount:0.#}";
                attackInfoText.text = $"회복 캡슐 · 적중 시 {healDescription} 회복\n" +
                                      "피해 입은 아군 회복 · 회복선 제외\n" +
                                      $"기본 함선 대비 발사 간격 {healingAttack.AttackIntervalMultiplier:0.#}배";
                return;
            }
            var selector = shipData.ShipPrefab.GetComponentInChildren<TargetSelector>(true);
            var violin = shipData.ShipPrefab.GetComponentInChildren<ViolinShipAttackCompo>(true);
            if (violin != null)
            {
                targetSummaryText.text = "바로 앞 열 아군 전체";
                attackInfoText.text = $"음표 도착 시 {violin.BuffDuration:0.#}초간 공격 속도 +{(violin.AttackSpeedMultiplier - 1f) * 100f:0.#}%";
                return;
            }
            var rules = selector != null ? selector.TargetRules : null;
            TargetLine primary = rules != null && rules.Count > 0 ? rules[0].Line : TargetLine.Any;
            for (int i = 0; i < enemyColumns.Length; i++)
                if (enemyColumns[i] != null && (primary == TargetLine.Any || (int)primary == i))
                    enemyColumns[i].color = priorityColor;
            targetSummaryText.text = primary == TargetLine.Any ? "전열 제한 없음" : $"{LineName(primary)} 우선 공격";
            var text = new StringBuilder();
            bool hasCannon = shipData.ShipPrefab.GetComponentInChildren<ArcProjectileAttackCompo>(true) != null;
            text.AppendLine(hasCannon ? "단일 대상 · 포탄 공격" : "공격 대상 우선순위");
            if (rules == null || rules.Count == 0)
                text.Append(selector != null && selector.SelectionMode == TargetSelectionMode.HighestCurrentHealth
                    ? "전열 제한 없이 생존 적을 선택합니다." : "전열 제한 없이 생존 적에게 화력을 분산합니다.");
            else
            {
                for (int i = 0; i < rules.Count; i++)
                {
                    if (i > 0) text.Append(" → ");
                    text.Append(LineName(rules[i].Line));
                    if (rules[i].Role != ShipRole.None) text.Append(" / " + RoleName(rules[i].Role));
                }
                text.Append("\n조건에 맞는 적이 없으면 다른 생존 적을 공격합니다.");
            }
            if (selector != null && selector.SelectionMode == TargetSelectionMode.HighestCurrentHealth)
            {
                string priorityLabel = primary != TargetLine.Any ? LineName(primary) + " · " : "";
                if (rules != null && rules.Count > 0 && rules[0].Role == ShipRole.Tanker)
                    priorityLabel += "방어함 · ";
                targetSummaryText.text = priorityLabel + "고체력 우선";
                text.Append("\n각 조건에서 현재 체력이 높은 함선을 선택합니다. 동률이면 가까운 함선을 공격합니다.");
            }
            attackInfoText.text = text.ToString();
        }

        private static string LineName(TargetLine line) => line switch
        {
            TargetLine.Front => "전열", TargetLine.Middle => "중열",
            TargetLine.Back => "후열", _ => "전체 전열"
        };

        private static string RoleName(ShipRole role)
        {
            return role.ToString().Replace("Tanker", "방어형").Replace("Dealer", "공격형")
                .Replace("Support", "지원형").Replace("Speedster", "속공형")
                .Replace("AoE", "범위형").Replace("Piercer", "관통형");
        }
    }
}
