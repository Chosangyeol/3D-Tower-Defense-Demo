using System;
using System.Collections.Generic;
using TowerDefense.Game;
using TowerDefense.Grid;
using TowerDefense.Structures;
using TowerDefense.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace TowerDefense.Enemies
{
    /// <summary>
    /// 적의 길찾기. 맵 데이터로 적이 나오는 곳을 정하고, 기지를 놓은 뒤에는 설치물이 바뀔 때마다 길을 다시 계산한다.
    /// 나오는 곳과 예상 경로를 바닥에 표시한다.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class EnemyNavigation : MonoBehaviour
    {
        // 바닥 표시의 종류. 순서는 머티리얼 목록과 같고, 값이 클수록 겹치는 칸에서 우선한다
        private enum Mark
        {
            Spawn, // 다음 웨이브에 적이 나오지 않는 곳
            Route, // 다음 웨이브의 적이 지날 길
            Break, // 그 길에서 부수고 지나갈 설치물
            Flight // 다음 웨이브의 비행하는 적이 지날 직선
        }

        private static readonly int MarkCount = System.Enum.GetValues(typeof(Mark)).Length;

        [SerializeField] private BuildGrid grid;
        [SerializeField] private GameSetup setup;
        [SerializeField] private TerrainMap terrain;
        [Tooltip("바닥 표시의 높이. 물과 늪보다 높아야 보인다")]
        [SerializeField] private float heightOffset = 0.08f;
        [SerializeField, Range(0.1f, 1f)] private float tileFill = 0.9f;
        [Tooltip("기지의 반지름. 적은 이 앞에서 멈춘다")]
        [SerializeField, Min(0f)] private float goalRadius = 0.9f;
        [Tooltip("길의 칸을 작게 그리는 비율")]
        [SerializeField, Range(0.1f, 1f)] private float routeFill = 0.45f;
        [Header("바닥 표시 색")]
        [SerializeField] private Material spawnMaterial;
        [SerializeField] private Material routeMaterial;
        [SerializeField] private Material breakMaterial;
        [SerializeField] private Material flightMaterial;
        [Tooltip("비행 경로의 점 크기 (칸에 대한 비율)")]
        [SerializeField, Range(0.05f, 1f)] private float flightFill = 0.25f;

        private readonly List<SpawnPoint> spawns = new List<SpawnPoint>();
        private readonly List<SpawnPoint> shown = new List<SpawnPoint>();
        private readonly List<SpawnPoint> shownFlying = new List<SpawnPoint>();
        private FlowField field;
        // 기지를 놓기 전에 자리를 확인할 때 쓴다
        private FlowField probe;
        private int fieldVersion = -1;
        private int shownVersion = -1;
        private Mesh mesh;

        /// <summary>맵 데이터의 순서와 같은, 적이 나오는 곳.</summary>
        public IReadOnlyList<SpawnPoint> Spawns => spawns;
        public BuildGrid Grid => grid;
        public TerrainMap Terrain => terrain;
        /// <summary>기지를 놓았는지 여부. 놓기 전에는 웨이브가 시작하지 않는다.</summary>
        public bool HasBase { get; private set; }
        public Vector2Int BaseCell { get; private set; }
        /// <summary>기지를 놓을 수 있는 구역.</summary>
        public RectInt BaseArea => MapLayout.GetBaseArea(setup.Map, grid.Width, grid.Height);
        /// <summary>기지의 위치.</summary>
        public Vector3 Goal => grid.CellToWorld(BaseCell);
        public float GoalRadius => goalRadius;

        /// <summary>기지를 놓은 순간 한 번 호출된다.</summary>
        public event Action BasePlaced;

        /// <summary>
        /// 그 칸에 기지를 놓을 수 있는지 확인한다. 구역 안의 빈 평지이고, 적이 나오는 모든 곳에서 걸어올 수 있어야 한다.
        /// </summary>
        public bool CanPlaceBase(Vector2Int cell)
        {
            if (HasBase || !BaseArea.Contains(cell) || !grid.IsFree(cell)) return false;

            probe.Compute(cell, GetCost, GetLength);
            foreach (SpawnPoint spawn in spawns)
            {
                if (!probe.IsOpen(spawn.Cell)) return false;
            }
            return true;
        }

        public bool TryPlaceBase(Vector2Int cell)
        {
            if (!CanPlaceBase(cell) || !grid.Block(cell)) return false;

            BaseCell = cell;
            HasBase = true;
            BasePlaced?.Invoke();
            return true;
        }

        /// <summary>지금의 설치물을 반영한 길. 기지를 놓기 전에는 길이 없다.</summary>
        public FlowField Field
        {
            get
            {
                if (HasBase && fieldVersion != grid.Version)
                {
                    fieldVersion = grid.Version;
                    field.Compute(BaseCell, GetCost, GetLength);
                }
                return field;
            }
        }

        /// <summary>그 이름의 나오는 곳. 이름을 비우거나 없는 이름이면 첫 번째.</summary>
        public SpawnPoint Find(string spawnName)
        {
            if (spawns.Count == 0) return null;

            return spawns[Mathf.Max(setup.Map.FindSpawn(spawnName), 0)];
        }

        /// <summary>칸에 설치된 것. 없으면 null.</summary>
        public Structure GetStructure(Vector2Int cell)
        {
            return grid.TryGetOccupant(cell, out GameObject occupant) && occupant.TryGetComponent(out Structure result)
                ? result
                : null;
        }

        /// <summary>그곳에서 기지까지 지나는 칸. 시작 칸은 넣고 기지 칸은 뺀다.</summary>
        public List<Vector2Int> GetRoute(Vector2Int from)
        {
            var route = new List<Vector2Int>();
            if (!HasBase) return route;

            Vector2Int cell = from;
            FlowField current = Field;
            // 길이 이어지지 않는 경우에도 멈추도록 칸 수만큼만 따라간다
            for (int i = 0; i < grid.Width * grid.Height && cell != BaseCell; i++)
            {
                route.Add(cell);
                if (!current.TryGetNext(cell, out cell)) break;
            }
            return route;
        }

        /// <summary>
        /// 그곳들에서 나온 적이 지날 길을 표시한다. flying의 곳에서는 기지까지의 직선도 표시한다.
        /// 나머지 나오는 곳은 칸만 표시한다.
        /// </summary>
        public void ShowRoutes(IReadOnlyList<SpawnPoint> next, IReadOnlyList<SpawnPoint> flying)
        {
            if (shownVersion == grid.Version && Matches(shown, next) && Matches(shownFlying, flying)) return;

            shown.Clear();
            shown.AddRange(next);
            shownFlying.Clear();
            shownFlying.AddRange(flying);
            shownVersion = grid.Version;
            DrawMarks();
        }

        private static bool Matches(List<SpawnPoint> a, IReadOnlyList<SpawnPoint> b)
        {
            if (a.Count != b.Count) return false;

            for (int i = 0; i < a.Count; i++)
            {
                if (a[i] != b[i]) return false;
            }
            return true;
        }

        private void Awake()
        {
            field = new FlowField(grid.Width, grid.Height);
            probe = new FlowField(grid.Width, grid.Height);
            foreach (SpawnData data in setup.Map.Spawns)
            {
                if (!grid.Reserve(data.cell))
                {
                    Debug.LogError($"적이 나오는 곳 {data.name}의 칸을 쓸 수 없습니다: {data.cell}", this);
                }
                spawns.Add(new SpawnPoint(data.name, data.cell, grid.CellToWorld(data.cell)));
            }
            if (spawns.Count == 0) Debug.LogError("맵에 적이 나오는 곳이 없습니다.", this);

            var meshRenderer = GetComponent<MeshRenderer>();
            meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            meshRenderer.sharedMaterials = new[] { spawnMaterial, routeMaterial, breakMaterial, flightMaterial };
            mesh = new Mesh { name = "EnemyRoutes" };
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }

        private void Start()
        {
            DrawMarks();
        }

        private void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
        }

        // 느린 지형일수록 길게 친다
        private float GetLength(Vector2Int cell)
        {
            return 1f / terrain.GetSpeed(cell);
        }

        // 빈 칸은 0, 설치물은 남은 체력, 지나갈 수 없는 칸은 음수
        private float GetCost(Vector2Int cell)
        {
            if (grid.IsImpassable(cell)) return -1f;

            Structure structure = GetStructure(cell);
            return structure != null ? Mathf.Max(structure.Health.Current, 1f) : 0f;
        }

        private void DrawMarks()
        {
            var marks = new Dictionary<Vector2Int, Mark>();
            foreach (SpawnPoint spawn in spawns) marks[spawn.Cell] = Mark.Spawn;
            foreach (SpawnPoint spawn in shown)
            {
                foreach (Vector2Int cell in GetRoute(spawn.Cell))
                {
                    marks[cell] = GetStructure(cell) != null ? Mark.Break : Mark.Route;
                }
            }

            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>[MarkCount];
            for (int m = 0; m < triangles.Length; m++) triangles[m] = new List<int>();
            var spawnCells = new HashSet<Vector2Int>();
            foreach (SpawnPoint spawn in spawns) spawnCells.Add(spawn.Cell);

            foreach (KeyValuePair<Vector2Int, Mark> mark in marks)
            {
                // 부술 칸은 설치물 위에 보이도록 띄운다. 위에 타워가 있으면 그 높이만큼 더 띄운다
                float lift = heightOffset;
                if (mark.Value == Mark.Break)
                {
                    Structure broken = GetStructure(mark.Key);
                    lift = 2.4f + (broken.Rider != null ? broken.Definition.MountHeight : 0f);
                }
                float fill = spawnCells.Contains(mark.Key) || mark.Value == Mark.Break ? tileFill : routeFill;
                AddTile(grid.CellToWorld(mark.Key) + Vector3.up * lift, fill, triangles[(int)mark.Value]);
            }
            if (HasBase)
            {
                foreach (SpawnPoint spawn in shownFlying) AddFlight(spawn.Position, triangles[(int)Mark.Flight]);
            }

            void AddTile(Vector3 center, float fill, List<int> target)
            {
                float half = grid.CellSize * fill * 0.5f;
                int v = vertices.Count;
                vertices.Add(transform.InverseTransformPoint(center + new Vector3(-half, 0f, -half)));
                vertices.Add(transform.InverseTransformPoint(center + new Vector3(-half, 0f, half)));
                vertices.Add(transform.InverseTransformPoint(center + new Vector3(half, 0f, half)));
                vertices.Add(transform.InverseTransformPoint(center + new Vector3(half, 0f, -half)));
                for (int n = 0; n < 4; n++) normals.Add(Vector3.up);
                target.AddRange(new[] { v, v + 1, v + 2, v, v + 2, v + 3 });
            }

            // 지상의 길 위에 겹쳐도 보이게 조금 더 높이, 일정한 간격의 점으로 그린다
            void AddFlight(Vector3 from, List<int> target)
            {
                float length = Vector3.Distance(from, Goal);
                for (float d = grid.CellSize; d < length - grid.CellSize * 0.5f; d += grid.CellSize)
                {
                    AddTile(Vector3.Lerp(from, Goal, d / length) + Vector3.up * (heightOffset + 0.03f), flightFill, target);
                }
            }

            mesh.Clear();
            mesh.subMeshCount = MarkCount;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            for (int m = 0; m < triangles.Length; m++) mesh.SetTriangles(triangles[m], m);
        }

        private void OnDrawGizmos()
        {
            if (grid == null || setup == null || setup.Map == null) return;

            Gizmos.color = new Color(1f, 0.5f, 0.1f);
            foreach (SpawnData data in setup.Map.Spawns)
            {
                Gizmos.DrawWireCube(grid.CellToWorld(data.cell), new Vector3(grid.CellSize, 0.2f, grid.CellSize));
            }
        }
    }
}
