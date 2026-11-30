using System.Collections.Generic;
using TowerDefense.Game;
using TowerDefense.Grid;
using TowerDefense.Placement;
using TowerDefense.Power;
using TowerDefense.Structures;
using UnityEngine;
using UnityEngine.Rendering;

namespace TowerDefense.UI
{
    /// <summary>
    /// 마력 범위 표시. 마력과 관계있는 것을 설치하거나 선택하면 바닥에 마력이 닿는 칸을 칠하고,
    /// 마력탑은 그 탑의 범위를 다른 색으로 보여준다. 마력이 닿지 않는 설치물의 알림은 StructureMarkers가 맡는다.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class PowerView : MonoBehaviour
    {
        // 바닥 칠의 종류. 순서는 머티리얼 목록과 같다
        private enum Area
        {
            Covered, // 지금 마력이 닿는 칸
            Added,   // 고른 마력탑이 넓히는 칸
            Off      // 연결되지 않은 마력탑의 범위
        }

        [SerializeField] private PowerGrid power;
        [SerializeField] private BuildGrid grid;
        [SerializeField] private PlacementController placement;
        [SerializeField] private GameModeController modeController;
        [Tooltip("바닥 칠의 높이. 물과 늪보다 높고 경로 표시보다 낮아야 한다")]
        [SerializeField] private float heightOffset = 0.07f;
        [SerializeField, Range(0.1f, 1f)] private float tileFill = 0.86f;
        [Header("바닥 색")]
        [SerializeField] private Material coveredMaterial;
        [SerializeField] private Material addedMaterial;
        [SerializeField] private Material offMaterial;

        // 지금 칠한 것을 만든 상태. 달라지면 다시 칠한다
        private (int version, bool shown, int range, Vector2Int cell) drawn = (-1, false, 0, default);
        private Mesh mesh;

        /// <summary>바닥에 마력이 닿는 칸을 칠하고 있는지 여부.</summary>
        public bool IsShowingArea => drawn.shown;

        private void Awake()
        {
            var meshRenderer = GetComponent<MeshRenderer>();
            meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            meshRenderer.sharedMaterials = new[] { coveredMaterial, addedMaterial, offMaterial };
            mesh = new Mesh { name = "PowerArea" };
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }

        private void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
        }

        // 설치 모드와 선택이 정해진 뒤에 칠한다
        private void LateUpdate()
        {
            bool shown = false;
            int range = 0;
            Vector2Int cell = default;
            if (modeController.CurrentMode == GameMode.Build)
            {
                StructureDefinition placing = placement.Placing;
                Structure selected = placement.Selected;
                if (placing != null)
                {
                    shown = IsRelated(placing, 1);
                    if (placing.GetPowerSupply(1) > 0 && placement.PreviewCell != null)
                    {
                        range = placing.GetPowerRange(1);
                        cell = placement.PreviewCell.Value;
                    }
                }
                else if (selected != null)
                {
                    shown = IsRelated(selected.Definition, selected.Level);
                    if (selected.Definition.GetPowerSupply(selected.Level) > 0)
                    {
                        range = selected.Definition.GetPowerRange(selected.Level);
                        cell = selected.Cell;
                    }
                }
            }

            var state = (power.Version, shown, range, cell);
            if (state == drawn) return;

            drawn = state;
            Draw(shown, range, cell);
        }

        private static bool IsRelated(StructureDefinition definition, int level)
        {
            return definition.GetPowerUse(level) > 0 || definition.GetPowerSupply(level) > 0;
        }

        private void Draw(bool shown, int range, Vector2Int center)
        {
            var vertices = new List<Vector3>();
            var triangles = new[] { new List<int>(), new List<int>(), new List<int>() };
            if (shown)
            {
                // 고른 마력탑이 있으면 그 범위. 연결되는 자리면 넓어지는 칸만 다른 색으로 칠한다
                var own = new PowerSource(center, range, 0);
                bool connected = range > 0 && power.IsCovered(center);
                foreach (Vector2Int cell in new RectInt(0, 0, grid.Width, grid.Height).allPositionsWithin)
                {
                    bool covered = power.IsCovered(cell);
                    bool inside = range > 0 && own.Covers(cell);
                    if (inside && !connected) AddTile(cell, triangles[(int)Area.Off]);
                    else if (inside && connected && !covered) AddTile(cell, triangles[(int)Area.Added]);
                    else if (covered) AddTile(cell, triangles[(int)Area.Covered]);
                }
            }

            mesh.Clear();
            mesh.subMeshCount = triangles.Length;
            mesh.SetVertices(vertices);
            for (int m = 0; m < triangles.Length; m++) mesh.SetTriangles(triangles[m], m);
            mesh.RecalculateNormals();

            void AddTile(Vector2Int cell, List<int> target)
            {
                Vector3 middle = grid.CellToWorld(cell) + Vector3.up * heightOffset;
                float half = grid.CellSize * tileFill * 0.5f;
                int v = vertices.Count;
                vertices.Add(transform.InverseTransformPoint(middle + new Vector3(-half, 0f, -half)));
                vertices.Add(transform.InverseTransformPoint(middle + new Vector3(-half, 0f, half)));
                vertices.Add(transform.InverseTransformPoint(middle + new Vector3(half, 0f, half)));
                vertices.Add(transform.InverseTransformPoint(middle + new Vector3(half, 0f, -half)));
                target.AddRange(new[] { v, v + 1, v + 2, v, v + 2, v + 3 });
            }
        }
    }
}
