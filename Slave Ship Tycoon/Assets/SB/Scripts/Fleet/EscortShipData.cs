using UnityEngine;

namespace SB.Scripts.Fleet
{
    public enum EscortShipGrade
    {
        Common,
        Uncommon,
        Rare,
        Epic,
        Legendary
    }

    [CreateAssetMenu(fileName = "EscortShipData", menuName = "SB/Fleet/Escort Ship Data")]
    public sealed class EscortShipData : ScriptableObject
    {
        [SerializeField] private string _stableId;
        [SerializeField] private string _displayName;
        [SerializeField] private Sprite _icon;
        [SerializeField] private EscortShipGrade _grade;
        [SerializeField] private Ship _shipPrefab;
        [SerializeField, Tooltip("지정하면 이 함선을 합성 결과로 사용합니다. 반드시 카탈로그에 등록된 바로 다음 등급이어야 합니다. 비우면 기존 카탈로그 순서 규칙을 사용합니다.")]
        private EscortShipData mergeResult;

        public string StableId => _stableId;
        public string DisplayName => _displayName;
        public Sprite Icon => _icon;
        public EscortShipGrade Grade => _grade;
        public Ship ShipPrefab => _shipPrefab;
        public EscortShipData MergeResult => mergeResult;

        public bool IsConfigured =>
            string.IsNullOrWhiteSpace(_stableId) == false &&
            string.IsNullOrWhiteSpace(_displayName) == false &&
            _shipPrefab != null;
    }
}
