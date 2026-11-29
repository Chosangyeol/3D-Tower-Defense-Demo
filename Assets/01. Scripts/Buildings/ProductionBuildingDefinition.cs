using System.Globalization;
using TowerDefense.Economy;
using TowerDefense.Grid;
using UnityEngine;

namespace TowerDefense.Buildings
{
    /// <summary>
    /// 자원을 주기마다 생산하는 건물. 노드를 정하면 그 노드 위에 지어 노드의 자원을 생산하고(매장량은 쓰지 않아서
    /// 고갈돼도 생산한다), 정하지 않으면 빈 칸에 지어 정한 자원을 생산한다.
    /// 설명을 비우면 생산량과 주기로 자동으로 만든다.
    /// </summary>
    [CreateAssetMenu(menuName = "Tower Defense/Production Building Definition", fileName = "ProductionBuilding")]
    public class ProductionBuildingDefinition : BuildingDefinition
    {
        [Header("생산")]
        [Tooltip("이 노드 위에만 지을 수 있고, 이 노드의 자원을 생산한다. 비우면 빈 칸에 짓는다")]
        [SerializeField] private ResourceNodeDefinition buildOn;
        [Tooltip("노드를 비웠을 때 생산하는 자원")]
        [SerializeField] private ResourceDefinition product;
        [Tooltip("생산 주기(초)")]
        [SerializeField, Min(0.5f)] private float interval = 10f;
        [Tooltip("한 번에 생산하는 양. 1레벨부터 순서대로. 레벨보다 적게 적으면 마지막 값을 쓴다")]
        [SerializeField, Min(0)] private int[] amountPerLevel = { 1 };

        public ResourceNodeDefinition BuildOn => buildOn;
        public ResourceDefinition Resource => buildOn != null ? buildOn.Resource : product;
        public override ResourceDefinition JobProduct => Resource;
        public float Interval => interval;

        public override string PlacementHint => buildOn != null ? $"{buildOn.DisplayName} 위에 설치" : "";

        /// <summary>효과를 적용하기 전에, 그 레벨에서 한 번에 생산하는 양.</summary>
        public int GetAmount(int level)
        {
            return amountPerLevel.Length > 0 ? amountPerLevel[Mathf.Clamp(level, 1, amountPerLevel.Length) - 1] : 0;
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
            return HasWrittenDescription(level)
                ? base.GetDescription(level)
                : DescribeProduction(GetAmount(level), interval);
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
