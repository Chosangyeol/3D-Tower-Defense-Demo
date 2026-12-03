using TowerDefense.CameraSystem;
using TowerDefense.Enemies;
using TowerDefense.Grid;
using TowerDefense.Options;
using TowerDefense.Player;
using TowerDefense.World;
using UnityEngine;

namespace TowerDefense.Base
{
    /// <summary>
    /// 판이 시작할 때 기지를 맵 가운데에 놓고, 플레이어를 기지 옆에 세우고, 카메라가 기지를 보게 한다.
    /// </summary>
    public class BaseStarter : MonoBehaviour
    {
        // 기지의 상하좌우에서 플레이어를 세울 칸을 먼저 찾는 거리
        private const int PlayerSearch = 4;
        // 플레이어의 발을 바닥에서 이만큼 띄워 세운다
        private const float FloorHeight = 0.1f;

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

            MovePlayerToBase();
            cameraRig.Focus(grid.CellToWorld(cell));
        }

        /// <summary>플레이어를 기지의 남쪽부터, 가까운 빈 평지에 기지를 등지고 세운다.</summary>
        public void MovePlayerToBase()
        {
            Vector2Int baseCell = navigation.BaseCell;
            Vector2Int spot = FindPlayerSpot(baseCell);
            // CharacterController가 켜져 있으면 위치를 바로 바꿀 수 없다
            bool hasController = player.TryGetComponent(out CharacterController controller);
            bool enabledBefore = hasController && controller.enabled;
            if (enabledBefore) controller.enabled = false;
            Vector3 position = grid.CellToWorld(spot);
            // 뛰어오른 채 옮겨도 바닥에 서게 한다
            player.position = new Vector3(position.x, grid.transform.position.y + FloorHeight, position.z);
            if (enabledBefore) controller.enabled = true;
            // 바로 앞의 기지가 화면을 가리지 않게 등지고 선다. 3인칭은 카메라가 등 뒤에 있어, 등지면 기지가 몸을
            // 가리므로 기지를 옆에 두고 선다
            if (player.TryGetComponent(out FirstPersonController movement))
            {
                Vector3 away = position - grid.CellToWorld(baseCell);
                movement.Face(UserSettings.FirstPerson ? away : Vector3.Cross(Vector3.up, away));
            }
        }

        // 기지의 상하좌우를 가까운 곳부터 보고, 모두 찼으면 맵에서 기지에 가장 가까운 빈 칸을 고른다
        private Vector2Int FindPlayerSpot(Vector2Int baseCell)
        {
            Vector2Int[] directions = { Vector2Int.down, Vector2Int.right, Vector2Int.left, Vector2Int.up };
            for (int distance = 1; distance <= PlayerSearch; distance++)
            {
                foreach (Vector2Int direction in directions)
                {
                    if (grid.IsFree(baseCell + direction * distance)) return baseCell + direction * distance;
                }
            }

            Vector2Int nearest = baseCell + Vector2Int.down;
            int best = int.MaxValue;
            foreach (Vector2Int cell in new RectInt(0, 0, grid.Width, grid.Height).allPositionsWithin)
            {
                int away = (cell - baseCell).sqrMagnitude;
                if (away >= best || !grid.IsFree(cell)) continue;

                nearest = cell;
                best = away;
            }
            return nearest;
        }
    }
}
