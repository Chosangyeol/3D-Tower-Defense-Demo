using System.Collections.Generic;
using TowerDefense.Economy;
using TowerDefense.Effects;
using TowerDefense.Grid;
using TowerDefense.Structures;
using TowerDefense.World;
using UnityEngine;

namespace TowerDefense.Buildings
{
    /// <summary>
    /// 주변의 노드를 세어 생산하는 시설(벌목장, 채광장)에 노드를 나눠 준다. 노드 하나는 한 시설만 세며,
    /// 먼저 지은 시설부터 가까운 노드를 정한 수까지 가진다. 설치물이 바뀔 때마다 다시 나눈다.
    /// </summary>
    // 일손과 마력을 정하고 시설이 생산하기 전에 나눈다
    [DefaultExecutionOrder(-45)]
    public class HarvestSystem : MonoBehaviour
    {
        [SerializeField] private MapGenerator generator;
        [SerializeField] private BuildGrid grid;
        [SerializeField] private StructureRegistry registry;
        [SerializeField] private RunModifiers modifiers;

        // 칸마다 놓인 노드와, 그 노드를 세는 시설
        private Dictionary<Vector2Int, ResourceNodeDefinition> nodes;
        private readonly Dictionary<Vector2Int, ProductionBuilding> claims
            = new Dictionary<Vector2Int, ProductionBuilding>();
        private readonly List<Vector2Int> found = new List<Vector2Int>();
        // 마지막으로 나눈 상태
        private (int grid, int structures) assigned = (-1, -1);

        /// <summary>다시 나눌 때마다 늘어난다.</summary>
        public int Version { get; private set; }

        /// <summary>그 칸의 노드를 세는 시설. 없으면 null.</summary>
        public ProductionBuilding GetOwner(Vector2Int cell)
        {
            Refresh();
            return claims.TryGetValue(cell, out ProductionBuilding owner) ? owner : null;
        }

        /// <summary>그 칸에 그 노드가 있는지 확인한다.</summary>
        public bool HasNode(Vector2Int cell, ResourceNodeDefinition node)
        {
            Refresh();
            return nodes.TryGetValue(cell, out ResourceNodeDefinition placed) && placed == node;
        }

        /// <summary>그 칸에 시설을 지으면 세게 될 노드의 칸. 가까운 것부터이고 시설이 세는 수까지다.</summary>
        public void GetAvailable(ProductionBuildingDefinition definition, Vector2Int cell, List<Vector2Int> result)
        {
            Refresh();
            Find(definition, cell, result);
        }

        /// <summary>그 칸에 시설을 지으면 1레벨에서 한 번에 생산하는 양과, 세는 노드의 수.</summary>
        public float GetPreview(ProductionBuildingDefinition definition, Vector2Int cell, out int count)
        {
            GetAvailable(definition, cell, found);
            count = found.Count;
            return modifiers.Get(Stat.FacilityAmount, definition.GetAmount(1) * count, definition);
        }

        /// <summary>설치물이 바뀌었으면 노드를 다시 나눈다.</summary>
        public void Refresh()
        {
            if (nodes == null)
            {
                // 맵이 만들어지기 전에는 나눌 것이 없다
                nodes = new Dictionary<Vector2Int, ResourceNodeDefinition>();
                foreach (MapLayout.Node node in generator.Layout.Nodes) nodes[node.Cell] = node.Definition;
            }
            var state = (grid.Version, registry.Placed.Count);
            if (state == assigned) return;

            assigned = state;
            Assign();
            Version++;
        }

        private void Update()
        {
            Refresh();
        }

        private void Assign()
        {
            claims.Clear();
            foreach (Structure structure in registry.Placed)
            {
                if (!(structure is ProductionBuilding facility) || !facility.Definition.Harvests) continue;

                Find(facility.Definition, facility.Cell, found);
                foreach (Vector2Int cell in found) claims[cell] = facility;
                facility.SetNodeCount(found.Count);
            }
        }

        // 아직 아무도 세지 않는 노드를 가까운 것부터, 같은 거리면 아래 왼쪽부터 고른다
        private void Find(ProductionBuildingDefinition definition, Vector2Int center, List<Vector2Int> result)
        {
            result.Clear();
            if (!definition.Harvests) return;

            int radius = definition.HarvestRadius;
            for (int y = -radius; y <= radius; y++)
            {
                for (int x = -radius; x <= radius; x++)
                {
                    var cell = center + new Vector2Int(x, y);
                    if (!definition.Reaches(center, cell) || claims.ContainsKey(cell)
                        || !nodes.TryGetValue(cell, out ResourceNodeDefinition node) || node != definition.Harvest) continue;

                    result.Add(cell);
                }
            }
            result.Sort((a, b) =>
            {
                int order = (a - center).sqrMagnitude.CompareTo((b - center).sqrMagnitude);
                if (order != 0) return order;

                return a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x);
            });
            if (result.Count > definition.HarvestLimit)
            {
                result.RemoveRange(definition.HarvestLimit, result.Count - definition.HarvestLimit);
            }
        }
    }
}
