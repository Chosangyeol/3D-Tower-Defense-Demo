using TowerDefense.CameraSystem;
using TowerDefense.Enemies;
using TowerDefense.Grid;
using TowerDefense.World;
using UnityEngine;

namespace TowerDefense.Base
{
    /// <summary>
    /// 판이 시작할 때 기지를 맵 가운데에 놓고, 플레이어를 기지 옆에 세우고, 카메라가 기지를 보게 한다.
    /// </summary>
    public class BaseStarter : MonoBehaviour
    {
        // 플레이어를 세울 칸을 가까운 곳부터 찾는 거리
        private const int PlayerSearch = 4;

        [SerializeField] private EnemyNavigation navigation;
        [SerializeField] private BuildGrid grid;
        [SerializeField] private TopDownCameraController cameraRig;
        [SerializeField] private Transform player;

        // 지형과 노드가 만들어지고 다른 컴포넌트가 기지를 기다리기 시작한 뒤에 놓는다
        private void Start()
        {
            Vector2Int cell = MapLayout.GetCenter(grid.Width, grid.Height);
            if (!navigation.TryPlaceBase(cell))
            {
                Debug.LogError($"맵 가운데에 기지를 놓을 수 없습니다: {cell}", this);
                return;
            }

            PlacePlayer(cell);
            cameraRig.Focus(grid.CellToWorld(cell));
        }

        // 기지의 남쪽부터, 가까운 빈 평지에 세운다
        private void PlacePlayer(Vector2Int baseCell)
        {
            Vector2Int[] directions = { Vector2Int.down, Vector2Int.right, Vector2Int.left, Vector2Int.up };
            Vector2Int spot = baseCell + Vector2Int.down;
            bool found = false;
            for (int distance = 1; !found && distance <= PlayerSearch; distance++)
            {
                foreach (Vector2Int direction in directions)
                {
                    if (!grid.IsFree(baseCell + direction * distance)) continue;

                    spot = baseCell + direction * distance;
                    found = true;
                    break;
                }
            }
            // CharacterController가 켜져 있으면 위치를 바로 바꿀 수 없다
            bool active = player.gameObject.activeSelf;
            player.gameObject.SetActive(false);
            Vector3 position = grid.CellToWorld(spot);
            player.position = new Vector3(position.x, player.position.y, position.z);
            player.gameObject.SetActive(active);
        }
    }
}
