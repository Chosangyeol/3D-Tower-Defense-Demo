using System;
using System.Collections.Generic;
using TowerDefense.Game;
using TowerDefense.Grid;
using TowerDefense.Structures;
using TowerDefense.World;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Serialization;

namespace TowerDefense.Enemies
{
    /// <summary>
    /// 적의 이동. 맵 데이터로 적이 나오는 가장자리를 정하고 바닥에 표시한다.
    /// 지상의 적은 기지로 곧장 간다. 지나갈 수 없는 지형과 자원 노드만 돌아가며, 설치물은 돌아가지 않고 부순다.
    /// 적은 칸에 상관없이 움직이며, 여기의 칸은 길을 찾고 부딪히는 것을 확인하는 데만 쓴다.
    /// 지형·자원 노드·설치물에 몸이 겹치지 않게 막고, 지상의 적끼리는 서로 밀어낸다.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class EnemyNavigation : MonoBehaviour
    {
        // 길을 따라 다음 칸에서 이만큼 더 앞의 칸까지, 곧장 갈 수 있으면 그곳을 향한다
        private const int LookAhead = 5;
        // 곧장 갈 수 있는지 확인하는 간격
        private const float SampleStep = 0.4f;
        // 곧장 가는 적은 몸 앞의 이 거리에 설치물이 있으면 막힌 것으로 본다
        private const float BlockProbe = 0.3f;
        // 몸의 너비를 확인하는 위치 (반지름에 대한 비율)
        private const float BlockSide = 0.9f;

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

        [SerializeField] private BuildGrid grid;
        [SerializeField] private GameSetup setup;
        [SerializeField] private TerrainMap terrain;
        [Tooltip("바닥 표시의 높이. 물과 늪보다 높아야 보인다")]
        [SerializeField] private float heightOffset = 0.08f;
        [SerializeField, Range(0.1f, 1f)] private float tileFill = 0.9f;
        [Tooltip("기지의 반지름. 비행하는 적은 이 앞에서 멈춘다")]
        [SerializeField, Min(0f)] private float goalRadius = 0.9f;
        [Header("바닥 표시")]
        [SerializeField] private Material spawnMaterial;
        [Tooltip("나오는 가장자리의 점 크기 (칸에 대한 비율)")]
        [FormerlySerializedAs("flightFill")]
        [SerializeField, Range(0.05f, 1f)] private float spawnDotFill = 0.25f;

        private readonly List<SpawnPoint> spawns = new List<SpawnPoint>();
        private readonly List<SpawnPoint> shown = new List<SpawnPoint>();
        private readonly List<SpawnPoint> shownRaid = new List<SpawnPoint>();
        // 앞의 칸을 살펴볼 때 쓴다
        private readonly Vector2Int[] ahead = new Vector2Int[LookAhead];
        // 칸의 상태. 그리드가 바뀌면 다시 읽는다
        private Structure[] structures;
        private bool[] impassable;
        private int cellsVersion = -1;
        // 지상의 적이 지나갈 수 없는 것을 돌아가는 길
        private FlowField march;
        private int marchVersion = -1;
        // 칸마다 기지까지 지나갈 수 없는 것에 닿지 않고 곧장 갈 수 있는지. 지나갈 수 없는 칸이 바뀌면 다시 계산한다
        private bool[] straight;
        private bool straightStale = true;
        private readonly Dictionary<(Vector2Int key, float weight), Trail> trails
            = new Dictionary<(Vector2Int, float), Trail>();
        // 길 하나를 계산한 프레임. 여러 길의 계산이 한 프레임에 몰리지 않게 한다
        private int trailFrame = -1;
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
            return new SpawnPoint(spawn.Name, spawn.Side, cells, center, grid.CellToWorld(center));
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

        /// <summary>
        /// 지상의 적이 기지로 가려고 지금 향할 위치. 지나갈 수 없는 것에 닿지 않고 갈 수 있으면 기지로 곧장 가고,
        /// 아니면 가장 짧게 돌아가는 길을 따른다. 바로 앞을 설치물이 막고 있으면 그것도 알려주며, 위치는 그 칸이다.
        /// </summary>
        public Vector3 GetMarchWaypoint(Vector3 position, float radius, out Structure blocking,
            out Vector2Int blockingCell)
        {
            blocking = null;
            blockingCell = default;
            RefreshMarch();
            Vector2Int here = grid.WorldToCell(position);
            if (IsStraight(here))
            {
                Vector3 goal = Level(Goal, position.y);
                Vector3 forward = goal - position;
                if (forward.sqrMagnitude < 0.0001f) return goal;

                forward.Normalize();
                var side = new Vector3(-forward.z, 0f, forward.x) * (radius * BlockSide);
                Vector3 front = position + forward * (radius + BlockProbe);
                // 가운데를 먼저 보고, 몸의 양옆이 걸리는 것도 확인한다
                for (int i = 0; i < 3; i++)
                {
                    Vector3 probe = i == 0 ? front : i == 1 ? front + side : front - side;
                    blockingCell = grid.WorldToCell(probe);
                    blocking = GetStructure(blockingCell);
                    if (blocking != null) return Level(grid.CellToWorld(blockingCell), position.y);
                }
                return goal;
            }

            if (!march.TryGetNext(here, out Vector2Int next)) return Level(Goal, position.y);

            blocking = GetStructure(next);
            if (blocking != null)
            {
                blockingCell = next;
                return Level(grid.CellToWorld(next), position.y);
            }
            return Follow(march, position, radius, Goal, true);
        }

        /// <summary>그곳에서 기지까지 지상으로 남은 거리. 갈 길이 없으면 아주 큰 값.</summary>
        public float GetRemainingDistance(Vector3 position)
        {
            RefreshMarch();
            Vector2Int cell = grid.WorldToCell(position);
            if (IsStraight(cell)) return Vector3.Distance(position, Level(Goal, position.y));
            if (!march.TryGetNext(cell, out Vector2Int next)) return float.MaxValue;

            // 다음 칸에서의 길이에 그 칸까지의 거리를 더한다
            return march.GetDistance(next) * grid.CellSize
                   + Vector3.Distance(position, Level(grid.CellToWorld(next), position.y));
        }

        /// <summary>그 칸에서 지상의 적이 설치물을 부수면서 기지까지 갈 수 있는지 확인한다.</summary>
        public bool CanReachBase(Vector2Int cell)
        {
            RefreshMarch();
            return march.GetDistance(cell) >= 0f;
        }

        /// <summary>
        /// 지키는 적이 지금 향할 위치. 가까운 곳에 곧장 갈 수 있으면 그곳이고, 아니면 돌아가는 것과 부수고 가는 것 중
        /// 빠른 쪽을 따른다. 길의 바로 다음 칸에 설치물이 있으면 그것도 알려준다.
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
            return Follow(field, position, radius, destination, false);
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

        // 길을 따라 향할 위치. 길이 없거나 목표 칸이면 fallback. throughSlow가 아니면 느린 지형을 질러가지 않는다
        private Vector3 Follow(FlowField field, Vector3 position, float radius, Vector3 fallback, bool throughSlow)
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
            bool inSlow = throughSlow || terrain.GetSpeed(cell) < 1f;
            for (int i = count - 1; i >= 0; i--)
            {
                Vector3 candidate = Level(grid.CellToWorld(ahead[i]), position.y);
                if (IsClear(position, candidate, radius, inSlow)) return candidate;
            }
            return nearest;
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

        /// <summary>적이 나올 것으로 알리는 가장자리를 바닥에 표시한다.</summary>
        /// <param name="ambient">상시 습격의 가장자리</param>
        /// <param name="raid">대습격이 오는 가장자리. 눈에 띄게 칠한다</param>
        public void ShowSpawns(IReadOnlyList<SpawnPoint> ambient, IReadOnlyList<SpawnPoint> raid)
        {
            if (Same(shown, ambient) && Same(shownRaid, raid)) return;

            shown.Clear();
            shown.AddRange(ambient);
            shownRaid.Clear();
            shownRaid.AddRange(raid);
            DrawMarks();
        }

        private static bool Same(List<SpawnPoint> current, IReadOnlyList<SpawnPoint> places)
        {
            bool same = current.Count == places.Count;
            for (int i = 0; same && i < current.Count; i++) same = current[i] == places[i];
            return same;
        }

        private void Awake()
        {
            structures = new Structure[grid.Width * grid.Height];
            impassable = new bool[grid.Width * grid.Height];
            straight = new bool[grid.Width * grid.Height];
            march = new FlowField(grid.Width, grid.Height);
            crowd = new EnemyCrowd(grid);
            CreateSpawns();

            var meshRenderer = GetComponent<MeshRenderer>();
            meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            meshRenderer.sharedMaterial = spawnMaterial;
            mesh = new Mesh { name = "EnemySpawns" };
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
            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    var cell = new Vector2Int(x, y);
                    int index = Index(cell);
                    bool closed = grid.IsImpassable(cell);
                    straightStale |= impassable[index] != closed;
                    impassable[index] = closed;
                    structures[index] = grid.TryGetOccupant(cell, out GameObject occupant)
                                        && occupant.TryGetComponent(out Structure found)
                        ? found
                        : null;
                }
            }
        }

        // 설치물이 놓이거나 치워지면 돌아가는 길을 다시 계산한다. 설치물은 길이에 치지 않아 돌아가지 않는다
        private void RefreshMarch()
        {
            RefreshCells();
            if (!HasBase) return;

            if (marchVersion != cellsVersion)
            {
                marchVersion = cellsVersion;
                march.Compute(BaseCell, GetMarchHealth, 0f);
            }
            if (!straightStale) return;

            straightStale = false;
            bool[] near = GetNearImpassable();
            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    var cell = new Vector2Int(x, y);
                    straight[Index(cell)] = IsLineOpen(cell, near);
                }
            }
        }

        private bool IsStraight(Vector2Int cell)
        {
            return grid.Contains(cell) && straight[Index(cell)];
        }

        // 지나갈 수 없는 칸과 그 둘레의 칸. 곧장 가는 적의 몸이 걸리지 않게 둘레까지 피한다. 기지는 뺀다
        private bool[] GetNearImpassable()
        {
            var near = new bool[impassable.Length];
            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    var cell = new Vector2Int(x, y);
                    if (cell == BaseCell || !impassable[Index(cell)]) continue;

                    for (int dy = -1; dy <= 1; dy++)
                    {
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            var around = new Vector2Int(x + dx, y + dy);
                            if (grid.Contains(around)) near[Index(around)] = true;
                        }
                    }
                }
            }
            return near;
        }

        // 칸의 가운데에서 기지까지의 직선이 지나갈 수 없는 것의 둘레를 지나지 않는지 확인한다
        private bool IsLineOpen(Vector2Int from, bool[] near)
        {
            Vector3 start = grid.CellToWorld(from);
            Vector3 line = Goal - start;
            float length = line.magnitude;
            float step = grid.CellSize * 0.5f;
            // 기지에 닿는 마지막 부분은 확인하지 않는다
            for (float d = 0f; d < length - grid.CellSize * 1.5f; d += step)
            {
                Vector2Int cell = grid.WorldToCell(start + line * (d / length));
                if (near[Index(cell)]) return false;
            }
            return true;
        }

        // 지나갈 수 없는 칸은 음수, 설치물이 있는 칸은 양수. 모서리만 맞닿은 설치물 사이를 지나지 않게 구분한다
        private float GetMarchHealth(Vector2Int cell)
        {
            int index = Index(cell);
            return impassable[index] ? -1f : structures[index] != null ? 1f : 0f;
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
            var fills = new Dictionary<Vector2Int, float>();
            Mark(shown, spawnDotFill);
            // 대습격이 오는 가장자리는 점이 아니라 칸을 채워 눈에 띄게 한다
            Mark(shownRaid, tileFill);

            void Mark(List<SpawnPoint> places, float fill)
            {
                foreach (SpawnPoint place in places)
                {
                    foreach (Vector2Int cell in place.Cells)
                    {
                        if (!fills.TryGetValue(cell, out float current) || fill > current) fills[cell] = fill;
                    }
                }
            }

            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            foreach (KeyValuePair<Vector2Int, float> mark in fills)
            {
                Vector3 center = grid.CellToWorld(mark.Key) + Vector3.up * heightOffset;
                float half = grid.CellSize * mark.Value * 0.5f;
                int v = vertices.Count;
                vertices.Add(transform.InverseTransformPoint(center + new Vector3(-half, 0f, -half)));
                vertices.Add(transform.InverseTransformPoint(center + new Vector3(-half, 0f, half)));
                vertices.Add(transform.InverseTransformPoint(center + new Vector3(half, 0f, half)));
                vertices.Add(transform.InverseTransformPoint(center + new Vector3(half, 0f, -half)));
                for (int n = 0; n < 4; n++) normals.Add(Vector3.up);
                triangles.AddRange(new[] { v, v + 1, v + 2, v, v + 2, v + 3 });
            }

            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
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
