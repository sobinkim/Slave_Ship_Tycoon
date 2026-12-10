using UnityEngine;

namespace SB.Scripts
{
    [CreateAssetMenu(fileName = "ChapterEnvironment", menuName = "SB/Stage/Environment Profile")]
    public sealed class ChapterEnvironmentProfile : ScriptableObject
    {
        [SerializeField, Tooltip("기존 타일과 같은 월드 크기·피벗으로 제작합니다. 비우면 기본 그림을 사용합니다.")]
        private Sprite skySprite;
        [SerializeField] private Color skyTint = Color.white;
        [SerializeField, Tooltip("기존 원경 타일과 같은 월드 크기·피벗으로 제작합니다.")]
        private Sprite distantSprite;
        [SerializeField] private Color distantTint = Color.white;
        [SerializeField, Tooltip("기존 바다 셰이더와 같은 이동 속성(_TravelOffset)을 지원하는 재질을 연결합니다.")]
        private Material seaMaterial;

        [SerializeField] private Sprite swarmerSprite;
        [SerializeField] private Sprite chargerSprite;
        [Header("Sea encounter roster")]
        [SerializeField] private SeaCreatureEnemy[] seaCreaturePrefabs = System.Array.Empty<SeaCreatureEnemy>();
        [SerializeField] private SeaCreatureEnemy aerialCreaturePrefab;

        public Sprite SwarmerSprite => swarmerSprite;
        public Sprite ChargerSprite => chargerSprite;
        public System.Collections.Generic.IReadOnlyList<SeaCreatureEnemy> SeaCreaturePrefabs => seaCreaturePrefabs;
        public SeaCreatureEnemy AerialCreaturePrefab => aerialCreaturePrefab;
        public Sprite SkySprite => skySprite;
        public Color SkyTint => skyTint;
        public Sprite DistantSprite => distantSprite;
        public Color DistantTint => distantTint;
        public Material SeaMaterial => seaMaterial;
    }
}
