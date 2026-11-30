using TowerDefense.Augments;
using TowerDefense.Economy;
using TowerDefense.Game;
using TowerDefense.Grid;
using UnityEngine;

namespace TowerDefense.World
{
    /// <summary>
    /// 판을 시작할 때 지형과 자원 노드를 만들고 제단의 자리를 정한다. 맵 데이터의 번호가 0이면 판마다 무작위다.
    /// </summary>
    [DefaultExecutionOrder(-80)]
    public class MapGenerator : MonoBehaviour
    {
        [SerializeField] private GameSetup setup;
        [SerializeField] private BuildGrid grid;
        [SerializeField] private TerrainMap terrain;
        [Tooltip("만든 자원 노드를 담을 곳")]
        [SerializeField] private Transform nodeRoot;
        [SerializeField] private AugmentAltar altar;

        /// <summary>이번 맵의 번호.</summary>
        public int Seed { get; private set; }
        public MapLayout Layout { get; private set; }

        private void Awake()
        {
            MapDefinition map = setup.Map;
            // 이어하는 판은 같은 맵을 다시 만든다
            Seed = SceneStart.Resume != null ? SceneStart.Resume.seed
                : map.Seed != 0 ? map.Seed : Random.Range(1, 1000000);
            Layout = MapLayout.Generate(map, grid.Width, grid.Height, Seed);

            foreach (var pair in Layout.Terrain)
            {
                if (!terrain.Place(pair.Key, pair.Value)) Debug.LogError($"지형을 놓을 수 없습니다: {pair.Key}", this);
            }
            foreach (MapLayout.Node entry in Layout.Nodes)
            {
                if (entry.Definition.Prefab == null)
                {
                    Debug.LogError($"자원 노드의 모형이 없습니다: {entry.Definition.name}", entry.Definition);
                    continue;
                }
                ResourceNode node = Instantiate(entry.Definition.Prefab, nodeRoot);
                node.name = $"{entry.Definition.name} {entry.Cell}";
                node.Place(grid, entry.Cell);
            }
            // 제단은 켜져 있으면 스스로 칸을 막는다
            if (altar != null)
            {
                Vector3 position = grid.CellToWorld(Layout.Altar);
                altar.transform.position = new Vector3(position.x, altar.transform.position.y, position.z);
            }
        }
    }
}
