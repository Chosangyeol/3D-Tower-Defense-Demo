using System.Collections.Generic;
using TowerDefense.Game;
using TowerDefense.Grid;
using UnityEngine;
using UnityEngine.Rendering;

namespace TowerDefense.Enemies
{
    /// <summary>길을 바닥에 보여주는 방법. 값이 클수록 겹치는 칸에서 우선한다.</summary>
    public enum PathStyle
    {
        Unused, // 아직 적이 나온 적 없는 길
        Used,
        Next    // 다음 웨이브의 적이 올 길
    }

    /// <summary>
    /// 맵의 적 경로 전체. 꺾이는 지점은 맵 데이터의 그리드 칸 좌표를 쓴다. (가로·세로 직선만)
    /// 경로가 지나는 칸은 건설 금지로 만들고 바닥에 길을 표시한다. 여러 경로가 함께 쓰는 칸은 한 번만 만든다.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class EnemyPathNetwork : MonoBehaviour
    {
        private static readonly int StyleCount = System.Enum.GetValues(typeof(PathStyle)).Length;

        [SerializeField] private BuildGrid grid;
        [SerializeField] private GameSetup setup;
        [SerializeField] private float heightOffset = 0.01f;
        [SerializeField, Range(0.1f, 1f)] private float tileFill = 0.9f;
        [Tooltip("경로 끝에 놓인 기지의 반지름. 적은 이 앞에서 멈춘다")]
        [SerializeField, Min(0f)] private float goalRadius = 0.9f;
        [Header("길 색")]
        [SerializeField] private Material unusedMaterial;
        [SerializeField] private Material usedMaterial;
        [SerializeField] private Material nextMaterial;

        private readonly List<EnemyPath> paths = new List<EnemyPath>();
        private readonly List<Vector2Int> cells = new List<Vector2Int>();
        private PathStyle[] styles = new PathStyle[0];
        private Mesh mesh;

        /// <summary>맵 데이터의 순서와 같은 경로 목록.</summary>
        public IReadOnlyList<EnemyPath> Paths => paths;
        /// <summary>모든 경로가 끝나는 기지의 위치.</summary>
        public Vector3 Goal => paths.Count > 0 ? paths[0].GetPoint(paths[0].PointCount - 1) : transform.position;

        /// <summary>그 입구의 경로. 이름을 비우거나 없는 이름이면 첫 번째.</summary>
        public EnemyPath Find(string pathName)
        {
            if (paths.Count == 0) return null;

            int index = setup.Map.FindPath(pathName);
            return paths[Mathf.Max(index, 0)];
        }

        public PathStyle GetStyle(int index)
        {
            return styles[index];
        }

        /// <summary>경로마다 보여줄 방법을 정한다. 순서는 Paths와 같다.</summary>
        public void Show(IReadOnlyList<PathStyle> next)
        {
            bool changed = false;
            for (int i = 0; i < styles.Length && i < next.Count; i++)
            {
                changed |= styles[i] != next[i];
                styles[i] = next[i];
            }
            if (changed) ApplyStyles();
        }

        private void Awake()
        {
            var used = new HashSet<Vector2Int>();
            Vector2Int? goal = null;
            foreach (PathData data in setup.Map.Paths)
            {
                if (data.waypoints.Length < 2)
                {
                    Debug.LogError($"경로 {data.name}에는 지점이 2개 이상 필요합니다.", this);
                    continue;
                }

                Vector2Int end = data.waypoints[data.waypoints.Length - 1];
                if (goal == null) goal = end;
                else if (goal != end) Debug.LogError($"경로 {data.name}의 끝 {end}이 기지 칸 {goal}과 다릅니다.", this);

                List<Vector2Int> passed = GetCells(data);
                var points = new List<Vector3>();
                foreach (Vector2Int waypoint in data.waypoints) points.Add(grid.CellToWorld(waypoint));
                paths.Add(new EnemyPath(data.name, points, passed, goalRadius));

                foreach (Vector2Int cell in passed)
                {
                    if (!used.Add(cell)) continue;

                    cells.Add(cell);
                    if (!grid.Block(cell)) Debug.LogError($"경로 칸을 막을 수 없습니다: {cell}", this);
                }
            }
            if (paths.Count == 0) Debug.LogError("맵에 적 경로가 없습니다.", this);
            styles = new PathStyle[paths.Count];

            var meshRenderer = GetComponent<MeshRenderer>();
            meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            // 순서는 PathStyle의 값과 같다
            meshRenderer.sharedMaterials = new[] { unusedMaterial, usedMaterial, nextMaterial };
            mesh = BuildMesh();
            ApplyStyles();
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }

        private void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
        }

        // 지점 사이의 칸까지 입구부터 순서대로 모은다
        private List<Vector2Int> GetCells(PathData data)
        {
            var result = new List<Vector2Int>();
            var visited = new HashSet<Vector2Int>();
            Vector2Int[] waypoints = data.waypoints;

            for (int i = 0; i < waypoints.Length; i++)
            {
                Vector2Int cell = waypoints[i];
                if (visited.Add(cell)) result.Add(cell);
                if (i == waypoints.Length - 1) break;

                Vector2Int next = waypoints[i + 1];
                if (cell.x != next.x && cell.y != next.y)
                {
                    Debug.LogError($"경로 {data.name}의 {i}번과 {i + 1}번 지점이 직선이 아닙니다: {cell} → {next}", this);
                    continue;
                }

                var step = new Vector2Int(System.Math.Sign(next.x - cell.x), System.Math.Sign(next.y - cell.y));
                while (cell != next)
                {
                    cell += step;
                    if (visited.Add(cell)) result.Add(cell);
                }
            }
            return result;
        }

        private Mesh BuildMesh()
        {
            var vertices = new Vector3[cells.Count * 4];
            var normals = new Vector3[cells.Count * 4];
            float half = grid.CellSize * tileFill * 0.5f;

            for (int i = 0; i < cells.Count; i++)
            {
                Vector3 center = grid.CellToWorld(cells[i]) + Vector3.up * heightOffset;
                int v = i * 4;
                vertices[v] = transform.InverseTransformPoint(center + new Vector3(-half, 0f, -half));
                vertices[v + 1] = transform.InverseTransformPoint(center + new Vector3(-half, 0f, half));
                vertices[v + 2] = transform.InverseTransformPoint(center + new Vector3(half, 0f, half));
                vertices[v + 3] = transform.InverseTransformPoint(center + new Vector3(half, 0f, -half));
                for (int n = 0; n < 4; n++) normals[v + n] = Vector3.up;
            }

            var result = new Mesh { name = "PathTiles", subMeshCount = StyleCount };
            result.vertices = vertices;
            result.normals = normals;
            return result;
        }

        // 칸마다 그 칸을 지나는 경로 중 가장 눈에 띄는 방법으로 칠한다
        private void ApplyStyles()
        {
            var cellStyles = new Dictionary<Vector2Int, PathStyle>();
            for (int i = 0; i < paths.Count; i++)
            {
                foreach (Vector2Int cell in paths[i].Cells)
                {
                    if (!cellStyles.TryGetValue(cell, out PathStyle current) || styles[i] > current)
                    {
                        cellStyles[cell] = styles[i];
                    }
                }
            }

            var triangles = new List<int>[StyleCount];
            for (int s = 0; s < triangles.Length; s++) triangles[s] = new List<int>();
            for (int i = 0; i < cells.Count; i++)
            {
                int v = i * 4;
                triangles[(int)cellStyles[cells[i]]].AddRange(new[] { v, v + 1, v + 2, v, v + 2, v + 3 });
            }
            for (int s = 0; s < triangles.Length; s++) mesh.SetTriangles(triangles[s], s);
        }

        private void OnDrawGizmos()
        {
            if (grid == null || setup == null || setup.Map == null) return;

            Gizmos.color = new Color(1f, 0.5f, 0.1f);
            foreach (PathData data in setup.Map.Paths)
            {
                for (int i = 0; i + 1 < data.waypoints.Length; i++)
                {
                    Gizmos.DrawLine(grid.CellToWorld(data.waypoints[i]) + Vector3.up * 0.2f,
                        grid.CellToWorld(data.waypoints[i + 1]) + Vector3.up * 0.2f);
                }
            }
        }
    }
}
