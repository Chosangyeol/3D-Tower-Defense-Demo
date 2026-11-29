using System.Globalization;
using TowerDefense.Economy;
using TowerDefense.Grid;
using UnityEngine;

namespace TowerDefense.Buildings
{
    /// <summary>
    /// 자원을 주기마다 생산하는 건물. 세 가지 방식이 있다.
    /// 지을 노드를 정하면 그 노드 위에 지어 노드의 자원을 생산하고, 셀 노드를 정하면 빈 칸에 지어 주변에 있는 노드의
    /// 수만큼 그 자원을 생산한다. 둘 다 비우면 빈 칸에 지어 정한 자원을 정한 양만큼 생산한다.
    /// 설명을 비우면 생산량과 주기로 자동으로 만든다.
    /// </summary>
    [CreateAssetMenu(menuName = "Tower Defense/Production Building Definition", fileName = "ProductionBuilding")]
    public class ProductionBuildingDefinition : BuildingDefinition
    {
        [Header("생산")]
        [Tooltip("이 노드 위에만 지을 수 있고, 이 노드의 자원을 생산한다")]
        [SerializeField] private ResourceNodeDefinition buildOn;
        [Tooltip("빈 칸에 짓고, 주변에 있는 이 노드의 수만큼 이 노드의 자원을 생산한다. 노드 하나는 한 시설만 센다")]
        [SerializeField] private ResourceNodeDefinition harvest;
        [Tooltip("노드를 세는 반지름(칸)")]
        [SerializeField, Min(1)] private int harvestRadius = 3;
        [Tooltip("세는 노드의 최대 수")]
        [SerializeField, Min(1)] private int harvestLimit = 6;
        [Tooltip("두 노드를 모두 비웠을 때 생산하는 자원")]
        [SerializeField] private ResourceDefinition product;
        [Tooltip("생산 주기(초)")]
        [SerializeField, Min(0.5f)] private float interval = 10f;
        [Tooltip("한 번에 생산하는 양. 주변의 노드를 세는 시설은 노드 하나당. 1레벨부터 순서대로 적고, "
                 + "레벨보다 적게 적으면 마지막 값을 쓴다")]
        [SerializeField] private float[] amountPerLevel = { 1f };

        public ResourceNodeDefinition BuildOn => buildOn;
        public ResourceNodeDefinition Harvest => harvest;
        /// <summary>주변의 노드를 세어 생산하는지 여부.</summary>
        public bool Harvests => harvest != null;
        public int HarvestRadius => harvestRadius;
        public int HarvestLimit => harvestLimit;
        public ResourceDefinition Resource =>
            buildOn != null ? buildOn.Resource : harvest != null ? harvest.Resource : product;
        public override ResourceDefinition JobProduct => Resource;
        public float Interval => interval;

        public override string PlacementHint => buildOn != null ? $"{buildOn.DisplayName} 위에 설치" : "";

        /// <summary>
        /// 효과를 적용하기 전에, 그 레벨에서 한 번에 생산하는 양. 주변의 노드를 세는 시설은 노드 하나당.
        /// </summary>
        public float GetAmount(int level)
        {
            return amountPerLevel.Length > 0 ? amountPerLevel[Mathf.Clamp(level, 1, amountPerLevel.Length) - 1] : 0f;
        }

        /// <summary>그 칸에 지은 시설의 채집 범위에 칸이 드는지 확인한다.</summary>
        public bool Reaches(Vector2Int center, Vector2Int cell)
        {
            return (cell - center).sqrMagnitude <= harvestRadius * harvestRadius;
        }

        public override bool FitsCell(BuildGrid grid, Vector2Int cell)
        {
            if (buildOn == null) return base.FitsCell(grid, cell);

            return grid.TryGetVacantSite(cell, out GameObject site)
                   && site.TryGetComponent(out ResourceNode node) && node.Definition == buildOn;
        }

        /// <summary>그 레벨의 설명을 데이터에 직접 적었는지 여부.</summary>
        public bool HasWrittenDescription(int level)
        {
            return !string.IsNullOrWhiteSpace(base.GetDescription(level));
        }

        public override string GetDescription(int level)
        {
            if (HasWrittenDescription(level)) return base.GetDescription(level);

            string text = DescribeProduction(GetAmount(level), interval);
            return Harvests ? $"주변의 {harvest.DisplayName} 하나당 {text} (최대 {harvestLimit}곳)" : text;
        }

        /// <summary>"10초마다 목재 3 생산" 형태의 글자.</summary>
        public string DescribeProduction(float amount, float seconds)
        {
            string resource = Resource != null ? Resource.DisplayName : "자원";
            return $"{Format(seconds)}초마다 {resource} {Format(amount)} 생산";
        }

        private static string Format(float value)
        {
            return value.ToString("0.##", CultureInfo.InvariantCulture);
        }
    }
}
