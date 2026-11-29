using System.Collections.Generic;
using TowerDefense.CameraSystem;
using TowerDefense.Enemies;
using TowerDefense.Game;
using TowerDefense.Grid;
using UnityEngine;
using UnityEngine.Rendering;

namespace TowerDefense.Base
{
    /// <summary>
    /// 판을 시작할 때 기지를 놓을 자리를 고른다. 놓기 전에는 플레이어가 없고 전투 모드로 바꿀 수 없다.
    /// 놓으면 플레이어를 기지 옆에 세우고 카메라를 기지로 옮긴다. 클릭은 PlacementController가 전달한다.
    /// </summary>
    public class BaseSelector : MonoBehaviour
    {
        // 플레이어를 세울 칸을 가까운 곳부터 찾는 거리
        private const int PlayerSearch = 4;
        private const float AreaHeight = 0.07f;

        [SerializeField] private EnemyNavigation navigation;
        [SerializeField] private BuildGrid grid;
        [SerializeField] private GameModeController modeController;
        [SerializeField] private TopDownCameraController cameraRig;
        [SerializeField] private Transform player;
        [Header("표시")]
        [Tooltip("고를 때 가리킨 칸에 보여주는 기지 모형")]
        [SerializeField] private Renderer ghost;
        [SerializeField] private Material validMaterial;
        [SerializeField] private Material invalidMaterial;
        [Tooltip("기지를 놓을 수 있는 구역을 보여주는 바닥")]
        [SerializeField] private MeshFilter area;

        private Mesh mesh;

        /// <summary>아직 기지를 놓지 않았는지 여부.</summary>
        public bool IsSelecting => !navigation.HasBase;

        /// <summary>가리킨 칸에 미리보기를 보여주고, 누르면 놓는다.</summary>
        public void Point(bool onGrid, Vector2Int cell, bool pressed)
        {
            if (!IsSelecting) return;

            ghost.gameObject.SetActive(onGrid);
            if (!onGrid) return;

            bool valid = navigation.CanPlaceBase(cell);
            Vector3 position = grid.CellToWorld(cell);
            ghost.transform.position = new Vector3(position.x, ghost.transform.position.y, position.z);
            ghost.sharedMaterial = valid ? validMaterial : invalidMaterial;
            if (pressed && valid) TryPlace(cell);
        }

        public void Hide()
        {
            ghost.gameObject.SetActive(false);
        }

        public bool TryPlace(Vector2Int cell)
        {
            if (!navigation.TryPlaceBase(cell)) return false;

            ghost.gameObject.SetActive(false);
            area.gameObject.SetActive(false);
            modeController.CombatLocked = false;
            PlacePlayer(cell);
            cameraRig.Focus(grid.CellToWorld(cell));
            return true;
        }

        private void Awake()
        {
            modeController.CombatLocked = true;
            player.gameObject.SetActive(false);
            ghost.gameObject.SetActive(false);
        }

        // 지형과 노드가 만들어진 뒤에 빈 칸만 표시한다
        private void Start()
        {
            mesh = BuildArea();
            area.sharedMesh = mesh;
            var areaRenderer = area.GetComponent<MeshRenderer>();
            areaRenderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        private void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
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
            Vector3 position = grid.CellToWorld(spot);
            player.position = new Vector3(position.x, player.position.y, position.z);
            player.gameObject.SetActive(true);
        }

        private Mesh BuildArea()
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            float half = grid.CellSize * 0.42f;
            foreach (Vector2Int cell in navigation.BaseArea.allPositionsWithin)
            {
                if (!grid.IsFree(cell)) continue;

                Vector3 center = grid.CellToWorld(cell) + Vector3.up * AreaHeight;
                int v = vertices.Count;
                vertices.Add(area.transform.InverseTransformPoint(center + new Vector3(-half, 0f, -half)));
                vertices.Add(area.transform.InverseTransformPoint(center + new Vector3(-half, 0f, half)));
                vertices.Add(area.transform.InverseTransformPoint(center + new Vector3(half, 0f, half)));
                vertices.Add(area.transform.InverseTransformPoint(center + new Vector3(half, 0f, -half)));
                triangles.AddRange(new[] { v, v + 1, v + 2, v, v + 2, v + 3 });
            }

            var result = new Mesh { name = "BaseArea" };
            result.SetVertices(vertices);
            result.SetTriangles(triangles, 0);
            result.RecalculateNormals();
            return result;
        }
    }
}
