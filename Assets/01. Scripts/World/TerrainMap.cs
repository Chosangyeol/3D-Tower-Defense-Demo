using System.Collections.Generic;
using TowerDefense.Grid;
using UnityEngine;

namespace TowerDefense.World
{
    /// <summary>
    /// 이번 판의 지형. 지형이 없는 칸은 평지다. 지형을 놓으면 그리드의 칸도 함께 막거나 예약한다.
    /// </summary>
    public class TerrainMap : MonoBehaviour
    {
        [SerializeField] private BuildGrid grid;

        private readonly Dictionary<Vector2Int, TerrainDefinition> cells = new Dictionary<Vector2Int, TerrainDefinition>();

        public int Count => cells.Count;
        /// <summary>지형이 놓인 그리드.</summary>
        public BuildGrid Grid => grid;

        /// <summary>칸의 지형. 평지면 null.</summary>
        public TerrainDefinition Get(Vector2Int cell)
        {
            return cells.TryGetValue(cell, out TerrainDefinition terrain) ? terrain : null;
        }

        /// <summary>칸을 지나는 동안의 이동 속도 비율.</summary>
        public float GetSpeed(Vector2Int cell)
        {
            TerrainDefinition terrain = Get(cell);
            return terrain != null ? terrain.Speed : 1f;
        }

        public float GetSpeedAt(Vector3 position)
        {
            return GetSpeed(grid.WorldToCell(position));
        }

        /// <summary>빈 칸에 지형을 놓는다.</summary>
        public bool Place(Vector2Int cell, TerrainDefinition terrain)
        {
            if (terrain == null || !(terrain.Passable ? grid.Reserve(cell) : grid.Block(cell))) return false;

            cells.Add(cell, terrain);
            if (terrain.Prefab == null) return true;

            TerrainBlock block = Instantiate(terrain.Prefab, grid.CellToWorld(cell), Quaternion.identity, transform);
            block.name = $"{terrain.name} {cell}";
            block.Initialize(terrain);
            if (terrain.HeightVariation > 0f)
            {
                float scale = 1f + Random.Range(-terrain.HeightVariation, terrain.HeightVariation);
                block.transform.localScale = new Vector3(1f, scale, 1f);
            }
            return true;
        }
    }
}
