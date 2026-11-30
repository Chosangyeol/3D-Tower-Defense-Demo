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
    /// 적의 이동. 맵 데이터로 적이 나오는 가장자리를 정하고, 기지를 놓은 뒤에는 설치물이 바뀔 때마다 길을 다시 계산한다.
    /// 적은 칸에 상관없이 움직이며, 여기의 칸은 길을 찾고 부딪히는 것을 확인하는 데만 쓴다.
    /// 지형·자원 노드·설치물에 몸이 겹치지 않게 막고, 지상의 적끼리는 서로 밀어낸다.
    /// 나오는 가장자리와 예상 경로를 바닥에 표시한다.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class EnemyNavigation : MonoBehaviour
    {
        // 바닥 표시의 종류. 순서는 머티리얼 목록과 같고, 값이 클수록 겹치는 칸에서 우선한다
        private enum Mark
        {
            Spawn, // 예상하는 적이 나오는 가장자리
            Route, // 그 적이 지날 길
            Break, // 그 길에서 부수고 지나갈 설치물
            Flight // 비행하는 적이 지날 직선
        }

        private static readonly int MarkCount = System.Enum.GetValues(typeof(Mark)).Length;

        // 설치물이 다치면 부수고 가는 길이 달라질 수 있어, 이 간격(게임 시간)으로 확인한다
        private const float HealthCheckSeconds = 1f;
        // 길을 따라 다음 칸에서 이만큼 더 앞의 칸까지, 곧장 갈 수 있으면 그곳을 향한다
        private const int LookAhead = 5;
        // 곧장 갈 수 있는지 확인하는 간격
        private const float SampleStep = 0.4f;

        // 지키는 적이 플레이어나 돌아갈 곳으로 가는 길 하나
        private class Trail
        {
            public FlowField Field;
            public Vector2Int Goal;
            public int Cells = -1;
            public float ComputedAt;
        }

        // 쫓는 길은 목표가 계속 움직이므로 이 간격(게임 시간)보다 자주 다시 계산하지 않는다
        private const float ChaseRefreshSeconds = 0.5f;
        // 이보다 가까운 곳은 곧장 갈 수 있는지 먼저 확인한다
        private const float DirectDistance = 24f;
        // 쫓는 길을 돌아가는 길과 구분하는 값
        private static readonly Vector2Int ChaseKey = new Vector2Int(-1, -1);

        private class FieldEntry
        {
            public FlowField Field;
            // 계산할 때의 칸 상태와 길의 상태
            public int Cells = -1;
            public int Revision = -1;
        }

        [SerializeField] private BuildGrid grid;
        [SerializeField] private GameSetup setup;
        [SerializeField] private TerrainMap terrain;
        [Tooltip("바닥 표시의 높이. 물과 늪보다 높아야 보인다")]
        [SerializeField] private float heightOffset = 0.08f;
        [SerializeField, Range(0.1f, 1f)] private float tileFill = 0.9f;
        [Tooltip("기지의 반지름. 비행하는 적은 이 앞에서 멈춘다")]
        [SerializeField, Min(0f)] private float goalRadius = 0.9f;
        [Tooltip("길의 칸을 작게 그리는 비율")]
        [SerializeField, Range(0.1f, 1f)] private float routeFill = 0.45f;
        [Header("바닥 표시 색")]
        [SerializeField] private Material spawnMaterial;
        [SerializeField] private Material routeMaterial;
        [SerializeField] private Material breakMaterial;
        [SerializeField] private Material flightMaterial;
        [Tooltip("비행 경로와 나오는 가장자리의 점 크기 (칸에 대한 비율)")]
        [SerializeField, Range(0.05f, 1f)] private float flightFill = 0.25f;

        private readonly List<SpawnPoint> spawns = new List<SpawnPoint>();
        private readonly List<RouteRequest> shown = new List<RouteRequest>();
        // 앞의 칸을 살펴볼 때 쓴다
        private readonly Vector2Int[] ahead = new Vector2Int[LookAhead];
        // 부수는 수고가 같은 적은 같은 길을 쓴다
        private readonly Dictionary<float, FieldEntry> fields = new Dictionary<float, FieldEntry>();
        // 칸의 상태. 그리드가 바뀌면 다시 읽는다
        private Structure[] structures;
        private bool[] impassable;
        private int cellsVersion = -1;
        // 길을 다시 계산해야 할 때마다 늘어난다
        private int revision;
        // 체력만 달라진 길을 다시 계산한 프레임, 그리고 지금까지 계산한 횟수
        private int refreshedFrame = -1;
        private int computes;
        private float healthSum;
        private readonly Dictionary<(Vector2Int key, float weight), Trail> trails
            = new Dictionary<(Vector2Int, float), Trail>();
        // 길 하나를 계산한 프레임. 여러 길의 계산이 한 프레임에 몰리지 않게 한다
        private int trailFrame = -1;
        private float nextHealthCheck;
        private (int revision, int computes) shownState = (-1, -1);
        private EnemyCrowd crowd;
        private Mesh mesh;

        /// <summary>맵 데이터의 순서와 같은, 적이 나오는 곳.</summary>
        public IReadOnlyList<SpawnPoint> Spawns => spawns;
        public BuildGrid Grid => grid;
        public TerrainMap Terrain => terrain;
        /// <summary>기지를 놓았는지 여부. 판이 시작할 때 놓는다.</summary>
        public bool HasBase { get; private set; }
        public Vector2Int BaseCell { get; private set; }
        /// <summary>기지의 위치.</summary>
        public Vector3 Goal => grid.CellToWorld(BaseCell);
        public float GoalRadius => goalRadius;
        /// <summary>적이 지나가다가 이만큼 가까운 타워와 건물은 멈춰서 부순다. 몸의 가장자리에서 잰 거리.</summary>
        public float NearAttackRange => setup.Map.NearAttackRange;

        /// <summary>지상의 적이 몸에 닿으면 공격하는 플레이어. 없으면 null.</summary>
        public IEnemyTarget PlayerTarget { get; set; }

        /// <summary>기지를 놓은 순간 한 번 호출된다.</summary>
        public event Action BasePlaced;

        /// <summary>빈 칸에 기지를 놓는다. 한 번만 놓을 수 있다.</summary>
        public bool TryPlaceBase(Vector2Int cell)
        {
            if (HasBase || !grid.IsFree(cell) || !grid.Block(cell)) return false;

            BaseCell = cell;
            HasBase = true;
            BasePlaced?.Invoke();
            return true;
        }

        /// <summary>
        /// 그 종류의 적이 따르는, 지금의 설치물을 반영한 길. 빠르고 약한 적일수록 멀리 돌아가고,
        /// 느리고 강한 적일수록 부수고 지나간다. 기지를 놓기 전에는 길이 없다.
        /// 설치물이 놓이거나 치워지면 바로 다시 계산하고, 설치물의 체력만 달라진 경우에는 여러 길의 계산이
        /// 한 프레임에 몰리지 않게 프레임마다 하나씩 다시 계산한다.
        /// </summary>
        public FlowField GetField(EnemyDefinition enemy)
        {
            RefreshCells();
            float weight = GetBreakWeight(enemy);
            if (!fields.TryGetValue(weight, out FieldEntry entry))
            {
                entry = new FieldEntry { Field = new FlowField(grid.Width, grid.Height) };
                fields.Add(weight, entry);
            }
            if (!HasBase || entry.Revision == revision) return entry.Field;

            if (entry.Cells == cellsVersion)
            {
                if (refreshedFrame == Time.frameCount) return entry.Field;

                refreshedFrame = Time.frameCount;
            }
            entry.Cells = cellsVersion;
            entry.Revision = revision;
            entry.Field.Compute(BaseCell, GetBreakHealth, weight, GetLength);
            computes++;
            return entry.Field;
        }

        /// <summary>그 이름의 나오는 곳. 이름을 비우거나 없는 이름이면 첫 번째.</summary>
        public SpawnPoint Find(string spawnName)
        {
            if (spawns.Count == 0) return null;

            return spawns[Mathf.Max(setup.Map.FindSpawn(spawnName), 0)];
        }

        /// <summary>
        /// 그 가장자리에서 width칸 길이의 구간을 무작위로 골라, 나오는 곳을 만든다. width가 0이거나 가장자리보다
        /// 길면 가장자리 전체를 그대로 돌려준다.
        /// </summary>
        public SpawnPoint CreateSegment(SpawnPoint spawn, int width)
        {
            bool horizontal = spawn.Side == MapSide.North || spawn.Side == MapSide.South;
            int first = int.MaxValue;
            int last = int.MinValue;
            foreach (Vector2Int cell in spawn.Cells)
            {
                int along = horizontal ? cell.x : cell.y;
                first = Mathf.Min(first, along);
                last = Mathf.Max(last, along);
            }
            if (width <= 0 || width >= last - first + 1) return spawn;

            int start = UnityEngine.Random.Range(first, last - width + 2);
            var cells = new List<Vector2Int>();
            foreach (Vector2Int cell in spawn.Cells)
            {
                int along = horizontal ? cell.x : cell.y;
                if (along >= start && along < start + width) cells.Add(cell);
            }
            Vector2Int center = spawn.Cell;
            if (horizontal) center.x = start + width / 2;
            else center.y = start + width / 2;
            return new SpawnPoint(spawn.Name, spawn.Side, cells, center, grid.CellToWorld(center), true);
        }

        /// <summary>그 가장자리에서 적이 나올 위치를 무작위로 고른다.</summary>
        public Vector3 GetSpawnPosition(SpawnPoint spawn, float radius)
        {
            Vector2Int cell = spawn.Cells[UnityEngine.Random.Range(0, spawn.Cells.Count)];
            float jitter = grid.CellSize * 0.4f;
            Vector3 position = grid.CellToWorld(cell) + new Vector3(
                UnityEngine.Random.Range(-jitter, jitter), 0f, UnityEngine.Random.Range(-jitter, jitter));
            return Resolve(position, radius);
        }

        /// <summary>칸에 설치된 것. 없으면 null.</summary>
        public Structure GetStructure(Vector2Int cell)
        {
            RefreshCells();
            return grid.Contains(cell) ? structures[Index(cell)] : null;
        }

        /// <summary>지상의 적이 몸을 넣을 수 없는 칸인지 확인한다. 맵 밖도 그렇다.</summary>
        public bool IsSolid(Vector2Int cell)
        {
            RefreshCells();
            if (!grid.Contains(cell)) return true;

            int index = Index(cell);
            return impassable[index] || structures[index] != null;
        }

        /// <summary>
        /// 몸이 지형·자원 노드·기지·설치물에 겹치면 가장 가까운 바깥으로 밀어낸 위치. 맵 밖으로도 나가지 않는다.
        /// </summary>
        public Vector3 Resolve(Vector3 position, float radius)
        {
            float half = grid.CellSize * 0.5f;
            // 모서리에서는 한 번 밀린 곳이 옆 칸에 겹칠 수 있어 다시 확인한다
            for (int pass = 0; pass < 2; pass++)
            {
                Vector2Int min = grid.WorldToCell(position - new Vector3(radius, 0f, radius));
                Vector2Int max = grid.WorldToCell(position + new Vector3(radius, 0f, radius));
                for (int y = min.y; y <= max.y; y++)
                {
                    for (int x = min.x; x <= max.x; x++)
                    {
                        var cell = new Vector2Int(x, y);
                        if (!grid.Contains(cell) || !IsSolid(cell)) continue;

                        Vector3 center = grid.CellToWorld(cell);
                        float nearX = Mathf.Clamp(position.x, center.x - half, center.x + half);
                        float nearZ = Mathf.Clamp(position.z, center.z - half, center.z + half);
                        var offset = new Vector2(position.x - nearX, position.z - nearZ);
                        float distance = offset.magnitude;
                        if (distance >= radius) continue;

                        if (distance > 0.0001f)
                        {
                            Vector2 push = offset / distance * (radius - distance);
                            position += new Vector3(push.x, 0f, push.y);
                        }
                        else
                        {
                            position = EscapeFrom(cell, position, radius);
                        }
                    }
                }
            }

            Vector3 origin = grid.Origin;
            position.x = Mathf.Clamp(position.x, origin.x + radius, origin.x + grid.Width * grid.CellSize - radius);
            position.z = Mathf.Clamp(position.z, origin.z + radius, origin.z + grid.Height * grid.CellSize - radius);
            return position;
        }

        /// <summary>길의 바로 다음 칸에 설치물이 있어, 부숴야 지나갈 수 있는지 확인한다.</summary>
        public bool TryGetBlocking(FlowField field, Vector3 position, out Structure blocking, out Vector2Int blockingCell)
        {
            blocking = field.TryGetNext(grid.WorldToCell(position), out blockingCell) ? GetStructure(blockingCell) : null;
            return blocking != null;
        }

        /// <summary>
        /// 길을 따라 지금 향할 위치. 길의 바로 다음 칸에 설치물이 있으면 그 칸이고,
        /// 아니면 몸이 걸리지 않고 곧장 갈 수 있는 가장 앞의 칸이다.
        /// </summary>
        public Vector3 GetWaypoint(FlowField field, Vector3 position, float radius)
        {
            return Follow(field, position, radius, Goal);
        }

        /// <summary>
        /// 지키는 적이 지금 향할 위치. 가까운 곳에 곧장 갈 수 있으면 그곳이고, 아니면 기지로 가는 길처럼
        /// 돌아가는 것과 부수고 가는 것 중 빠른 쪽을 따른다. 길의 바로 다음 칸에 설치물이 있으면 그것도 알려준다.
        /// </summary>
        /// <param name="destination">가려는 위치 (플레이어나 지키는 자리)</param>
        /// <param name="home">돌아갈 때 길이 향하는 칸. 쫓을 때는 쓰지 않는다</param>
        /// <param name="chase">움직이는 플레이어를 쫓는지 여부. 쫓는 적은 길 하나를 함께 쓴다</param>
        public Vector3 GetTrailWaypoint(EnemyDefinition enemy, Vector3 position, float radius, Vector3 destination,
            Vector2Int home, bool chase, out Structure blocking, out Vector2Int blockingCell)
        {
            blocking = null;
            blockingCell = default;
            destination = Level(destination, position.y);
            RefreshCells();
            if ((destination - position).sqrMagnitude <= DirectDistance * DirectDistance
                && IsClear(position, destination, radius, true)) return destination;

            Vector2Int goal = chase ? grid.WorldToCell(destination) : home;
            FlowField field = GetTrail(enemy, goal, chase);
            if (!field.TryGetNext(grid.WorldToCell(position), out Vector2Int next)) return destination;

            blocking = GetStructure(next);
            if (blocking != null)
            {
                blockingCell = next;
                return Level(grid.CellToWorld(next), position.y);
            }
            return Follow(field, position, radius, destination);
        }

        private FlowField GetTrail(EnemyDefinition enemy, Vector2Int goal, bool chase)
        {
            float weight = GetBreakWeight(enemy);
            (Vector2Int, float) key = (chase ? ChaseKey : goal, weight);
            if (!trails.TryGetValue(key, out Trail trail))
            {
                trail = new Trail { Field = new FlowField(grid.Width, grid.Height) };
                trails.Add(key, trail);
            }
            bool stale = trail.Cells != cellsVersion
                         || (trail.Goal != goal && Time.time >= trail.ComputedAt + ChaseRefreshSeconds);
            if (stale && trailFrame != Time.frameCount && grid.Contains(goal))
            {
                trailFrame = Time.frameCount;
                trail.Cells = cellsVersion;
                trail.Goal = goal;
                trail.ComputedAt = Time.time;
                trail.Field.Compute(goal, GetBreakHealth, weight, GetLength);
            }
            return trail.Field;
        }

        // 길을 따라 향할 위치. 길이 없거나 목표 칸이면 fallback
        private Vector3 Follow(FlowField field, Vector3 position, float radius, Vector3 fallback)
        {
            Vector2Int cell = grid.WorldToCell(position);
            if (!field.TryGetNext(cell, out Vector2Int next)) return Level(fallback, position.y);

            Vector3 nearest = Level(grid.CellToWorld(next), position.y);
            if (GetStructure(next) != null) return nearest;

            int count = 0;
            Vector2Int previous = next;
            while (count < ahead.Length && field.TryGetNext(previous, out Vector2Int further) && !IsSolid(further))
            {
                ahead[count++] = further;
                previous = further;
            }
            // 트인 곳에서는 가장 앞의 칸이 바로 되므로, 먼 것부터 확인한다
            bool inSlow = terrain.GetSpeed(cell) < 1f;
            for (int i = count - 1; i >= 0; i--)
            {
                Vector3 candidate = Level(grid.CellToWorld(ahead[i]), position.y);
                if (IsClear(position, candidate, radius, inSlow)) return candidate;
            }
            return nearest;
        }

        /// <summary>지금 칸에서 길을 따라 몇 칸 안에 그 칸이 있는지 확인한다.</summary>
        public bool IsOnPath(FlowField field, Vector3 position, Vector2Int target, int steps)
        {
            Vector2Int cell = grid.WorldToCell(position);
            for (int i = 0; i < steps && field.TryGetNext(cell, out cell); i++)
            {
                if (cell == target) return true;
            }
            return false;
        }

        /// <summary>몸의 가장자리에서 range 안에 있는, 가장 가까운 타워나 건물을 찾는다. 벽처럼 길만 막는 것은 뺀다.</summary>
        public bool TryFindNearby(Vector3 position, float radius, float range, out Structure result,
            out Vector2Int resultCell)
        {
            result = null;
            resultCell = default;
            float best = radius + range;
            Vector2Int min = grid.WorldToCell(position - new Vector3(best, 0f, best));
            Vector2Int max = grid.WorldToCell(position + new Vector3(best, 0f, best));
            for (int y = min.y; y <= max.y; y++)
            {
                for (int x = min.x; x <= max.x; x++)
                {
                    var cell = new Vector2Int(x, y);
                    Structure structure = GetStructure(cell);
                    if (structure == null || structure.Definition.IsBarrier) continue;

                    float distance = grid.DistanceToCell(cell, position);
                    if (distance > best) continue;

                    best = distance;
                    result = structure;
                    resultCell = cell;
                }
            }
            return result != null;
        }

        /// <summary>그곳에서 그 종류의 적이 기지까지 지나는 칸. 시작 칸은 넣고 기지 칸은 뺀다.</summary>
        public List<Vector2Int> GetRoute(Vector2Int from, EnemyDefinition enemy)
        {
            var route = new List<Vector2Int>();
            if (!HasBase) return route;

            Vector2Int cell = from;
            FlowField field = GetField(enemy);
            // 길이 이어지지 않는 경우에도 멈추도록 칸 수만큼만 따라간다
            for (int i = 0; i < grid.Width * grid.Height && cell != BaseCell; i++)
            {
                route.Add(cell);
                if (!field.TryGetNext(cell, out cell)) break;
            }
            return route;
        }

        /// <summary>
        /// 나올 적의 길을 표시한다. 비행하는 적은 기지까지의 직선을, 나머지는 길과 부수고 지나갈 곳을 표시한다.
        /// </summary>
        public void ShowRoutes(IReadOnlyList<RouteRequest> routes)
        {
            RefreshCells();
            if (shownState == (revision, computes) && Matches(routes)) return;

            shown.Clear();
            shown.AddRange(routes);
            // 그리면서 길을 계산했으면 다음에 다시 그려, 아직 계산하지 못했던 길까지 반영한다
            shownState = (revision, computes);
            DrawMarks();
        }

        private bool Matches(IReadOnlyList<RouteRequest> routes)
        {
            if (shown.Count != routes.Count) return false;

            for (int i = 0; i < shown.Count; i++)
            {
                if (shown[i].Spawn != routes[i].Spawn || shown[i].Enemy != routes[i].Enemy) return false;
            }
            return true;
        }

        private void Awake()
        {
            structures = new Structure[grid.Width * grid.Height];
            impassable = new bool[grid.Width * grid.Height];
            crowd = new EnemyCrowd(grid);
            CreateSpawns();

            var meshRenderer = GetComponent<MeshRenderer>();
            meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            meshRenderer.sharedMaterials = new[] { spawnMaterial, routeMaterial, breakMaterial, flightMaterial };
            mesh = new Mesh { name = "EnemyRoutes" };
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }

        // 가장자리의 띠에는 아무것도 지을 수 없게 해서, 적이 나올 자리를 남긴다
        private void CreateSpawns()
        {
            int band = setup.Map.SpawnMargin;
            foreach (Vector2Int cell in new RectInt(0, 0, grid.Width, grid.Height).allPositionsWithin)
            {
                if (MapLayout.IsSpawnBand(cell, grid.Width, grid.Height, band) && !grid.Reserve(cell))
                {
                    Debug.LogError($"적이 나오는 가장자리의 칸을 쓸 수 없습니다: {cell}", this);
                }
            }

            foreach (SpawnData data in setup.Map.Spawns)
            {
                List<Vector2Int> cells = MapLayout.GetSideCells(data.side, grid.Width, grid.Height, band);
                Vector2Int center = MapLayout.GetSideCenter(data.side, grid.Width, grid.Height);
                spawns.Add(new SpawnPoint(data.name, data.side, cells, center, grid.CellToWorld(center)));
            }
            if (spawns.Count == 0) Debug.LogError("맵에 적이 나오는 곳이 없습니다.", this);
        }

        private void Start()
        {
            DrawMarks();
        }

        private void Update()
        {
            if (!HasBase || Time.time < nextHealthCheck) return;

            nextHealthCheck = Time.time + HealthCheckSeconds;
            RefreshCells();
            float sum = 0f;
            foreach (Structure structure in structures)
            {
                if (structure != null) sum += structure.Health.Current;
            }
            if (Mathf.Approximately(sum, healthSum)) return;

            healthSum = sum;
            revision++;
        }

        // 모든 적이 움직인 뒤에 겹친 것을 벌린다
        private void LateUpdate()
        {
            crowd.Separate(Time.deltaTime);
        }

        private void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
        }

        private void RefreshCells()
        {
            if (cellsVersion == grid.Version) return;

            cellsVersion = grid.Version;
            revision++;
            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    var cell = new Vector2Int(x, y);
                    int index = Index(cell);
                    impassable[index] = grid.IsImpassable(cell);
                    structures[index] = grid.TryGetOccupant(cell, out GameObject occupant)
                                        && occupant.TryGetComponent(out Structure found)
                        ? found
                        : null;
                }
            }
        }

        private int Index(Vector2Int cell)
        {
            return cell.y * grid.Width + cell.x;
        }

        // 느린 지형일수록 길게 친다
        private float GetLength(Vector2Int cell)
        {
            return 1f / terrain.GetSpeed(cell);
        }

        // 빈 칸은 0, 설치물은 남은 체력, 지나갈 수 없는 칸은 음수
        private float GetBreakHealth(Vector2Int cell)
        {
            int index = Index(cell);
            if (impassable[index]) return -1f;

            Structure structure = structures[index];
            return structure != null ? Mathf.Max(structure.Health.Current, 1f) : 0f;
        }

        // 체력 1을 부수는 동안 걸을 수 있는 칸 수. 정한 수의 적이 함께 부순다고 본다
        private float GetBreakWeight(EnemyDefinition enemy)
        {
            float damagePerSecond = enemy.AttackDamage / enemy.AttackInterval * setup.Map.BreakAttackers;
            return enemy.MoveSpeed / (damagePerSecond * grid.CellSize);
        }

        // 몸이 칸 안 깊이 들어간 경우, 비어 있는 옆으로 가장 가까운 쪽으로 빼낸다
        private Vector3 EscapeFrom(Vector2Int cell, Vector3 position, float radius)
        {
            Vector3 center = grid.CellToWorld(cell);
            float reach = grid.CellSize * 0.5f + radius;
            Vector3 best = position;
            float bestDistance = float.MaxValue;
            Try(Vector2Int.left, new Vector3(center.x - reach, position.y, position.z));
            Try(Vector2Int.right, new Vector3(center.x + reach, position.y, position.z));
            Try(Vector2Int.down, new Vector3(position.x, position.y, center.z - reach));
            Try(Vector2Int.up, new Vector3(position.x, position.y, center.z + reach));
            return best;

            void Try(Vector2Int side, Vector3 candidate)
            {
                float distance = (candidate - position).sqrMagnitude;
                if (distance >= bestDistance || IsSolid(cell + side)) return;

                best = candidate;
                bestDistance = distance;
            }
        }

        // 몸이 걸리지 않고, 느린 지형을 새로 밟지 않고 곧장 갈 수 있는지 확인한다
        private bool IsClear(Vector3 from, Vector3 to, float radius, bool allowSlow)
        {
            float length = Vector3.Distance(from, to);
            int samples = Mathf.CeilToInt(length / SampleStep);
            float limit = radius - 0.01f;
            for (int i = 1; i <= samples; i++)
            {
                Vector3 point = Vector3.Lerp(from, to, (float)i / samples);
                if (!allowSlow && terrain.GetSpeed(grid.WorldToCell(point)) < 1f) return false;

                Vector2Int min = grid.WorldToCell(point - new Vector3(radius, 0f, radius));
                Vector2Int max = grid.WorldToCell(point + new Vector3(radius, 0f, radius));
                for (int y = min.y; y <= max.y; y++)
                {
                    for (int x = min.x; x <= max.x; x++)
                    {
                        var cell = new Vector2Int(x, y);
                        if (IsSolid(cell) && grid.DistanceToCell(cell, point) < limit) return false;
                    }
                }
            }
            return true;
        }

        private static Vector3 Level(Vector3 position, float height)
        {
            position.y = height;
            return position;
        }

        private void DrawMarks()
        {
            var marks = new Dictionary<Vector2Int, Mark>();
            var drawn = new HashSet<SpawnPoint>();
            // 대습격이 몰려나오는 구간은 점이 아니라 칸을 채워 눈에 띄게 한다
            var segments = new HashSet<Vector2Int>();
            foreach (RouteRequest request in shown)
            {
                // 같은 가장자리는 한 번만 표시한다
                if (drawn.Add(request.Spawn))
                {
                    if (request.Spawn.IsSegment) segments.UnionWith(request.Spawn.Cells);
                    foreach (Vector2Int cell in request.Spawn.Cells)
                    {
                        if (!marks.ContainsKey(cell)) marks[cell] = Mark.Spawn;
                    }
                }
                if (request.Enemy.Flying) continue;

                foreach (Vector2Int cell in GetRoute(request.Spawn.Cell, request.Enemy))
                {
                    if (GetStructure(cell) != null) marks[cell] = Mark.Break;
                    else if (!marks.TryGetValue(cell, out Mark current) || current < Mark.Route) marks[cell] = Mark.Route;
                }
            }

            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>[MarkCount];
            for (int m = 0; m < triangles.Length; m++) triangles[m] = new List<int>();

            foreach (KeyValuePair<Vector2Int, Mark> mark in marks)
            {
                // 부술 칸은 설치물 위에 보이도록 띄운다. 위에 타워가 있으면 그 높이만큼 더 띄운다
                float lift = heightOffset;
                float fill = routeFill;
                if (mark.Value == Mark.Break)
                {
                    Structure broken = GetStructure(mark.Key);
                    lift = 2.4f + (broken.Rider != null ? broken.Definition.MountHeight : 0f);
                    fill = tileFill;
                }
                else if (mark.Value == Mark.Spawn)
                {
                    fill = segments.Contains(mark.Key) ? tileFill : flightFill;
                }
                AddTile(grid.CellToWorld(mark.Key) + Vector3.up * lift, fill, triangles[(int)mark.Value]);
            }
            if (HasBase)
            {
                var flying = new HashSet<SpawnPoint>();
                foreach (RouteRequest request in shown)
                {
                    if (request.Enemy.Flying && flying.Add(request.Spawn))
                    {
                        AddFlight(request.Spawn.Position, triangles[(int)Mark.Flight]);
                    }
                }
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
            int band = setup.Map.SpawnMargin;
            foreach (SpawnData data in setup.Map.Spawns)
            {
                foreach (Vector2Int cell in MapLayout.GetSideCells(data.side, grid.Width, grid.Height, band))
                {
                    Gizmos.DrawWireCube(grid.CellToWorld(cell), new Vector3(grid.CellSize, 0.2f, grid.CellSize));
                }
            }
        }
    }
}
