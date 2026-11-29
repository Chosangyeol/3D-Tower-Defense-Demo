using TowerDefense.Grid;
using UnityEngine;

namespace TowerDefense.Economy
{
    /// <summary>
    /// 맵에 놓인 자원 노드. 지나갈 수 없고 줄어들지 않는다. 노드가 놓인 칸은 부지라서 그 노드 위에 짓는 시설만
    /// 설치할 수 있다. 맵을 만들 때 Place로 놓는다.
    /// </summary>
    public class ResourceNode : MonoBehaviour
    {
        [SerializeField] private ResourceNodeDefinition definition;

        public ResourceNodeDefinition Definition => definition;

        /// <summary>칸에 놓고 그 칸을 부지로 만든다.</summary>
        public void Place(BuildGrid grid, Vector2Int cell)
        {
            Vector3 position = grid.CellToWorld(cell);
            transform.position = new Vector3(position.x, transform.position.y, position.z);
            if (!grid.AddSite(cell, gameObject)) Debug.LogError($"자원 노드의 칸을 부지로 만들 수 없습니다: {cell}", this);
        }
    }
}
