using System;
using System.Collections.Generic;
using TowerDefense.Economy;
using TowerDefense.Game;
using TowerDefense.Nests;
using UnityEngine;

namespace TowerDefense.World
{
    /// <summary>
    /// 무작위로 정한 지형과 자원 노드의 배치. 같은 번호(시드)면 같은 배치가 나온다.
    /// 적이 나오는 가장자리의 띠, 기지의 바로 둘레, 둥지의 둘레에는 지형과 노드를 놓지 않으며,
    /// 띠와 둥지는 지형과 노드만으로는 기지와 막히지 않는다. 둥지는 방향마다 나눠 놓고, 자원 노드는 덩어리로 놓는다.
    /// </summary>
    public class MapLayout
    {
        private const int Attempts = 30;
        private const int NodeTries = 300;
        // 기지를 놓는 구역에는 지형이 덜 생긴다
        private const double AreaChance = 0.5;
        // 기지 둘레의 구역에서 걸어 다닐 수 있는 평지가 차지해야 하는 비율
        private const float OpenAreaRatio = 0.4f;

        private static readonly Vector2Int[] Directions =
            { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

        public readonly struct Node
        {
            public Node(ResourceNodeDefinition definition, Vector2Int cell)
            {
                Definition = definition;
                Cell = cell;
            }

            public ResourceNodeDefinition Definition { get; }
            public Vector2Int Cell { get; }
        }

        public readonly struct NestSite
        {
            public NestSite(int spawn, Vector2Int cell)
            {
                Spawn = spawn;
                Cell = cell;
            }

            /// <summary>속한 방향. 맵 데이터의 나오는 곳 번호.</summary>
            public int Spawn { get; }
            /// <summary>둥지의 가운데 칸.</summary>
            public Vector2Int Cell { get; }
        }

        private readonly List<NestSite> nests = new List<NestSite>();
        private readonly Dictionary<Vector2Int, TerrainDefinition> terrain = new Dictionary<Vector2Int, TerrainDefinition>();
        private readonly List<Node> nodes = new List<Node>();
        private readonly HashSet<Vector2Int> nodeCells = new HashSet<Vector2Int>();
        private readonly HashSet<Vector2Int> kept = new HashSet<Vector2Int>();
        private readonly MapDefinition map;
        private readonly int width;
        private readonly int height;

        public IReadOnlyDictionary<Vector2Int, TerrainDefinition> Terrain => terrain;
        public IReadOnlyList<Node> Nodes => nodes;
        public IReadOnlyList<NestSite> Nests => nests;
        /// <summary>제단을 놓을 칸.</summary>
        public Vector2Int Altar { get; private set; }

        private MapLayout(MapDefinition map, int width, int height)
        {
            this.map = map;
            this.width = width;
            this.height = height;
        }

        /// <summary>기지를 놓는 칸. 맵의 가운데.</summary>
        public static Vector2Int GetCenter(int width, int height)
        {
            return new Vector2Int(width / 2, height / 2);
        }

        /// <summary>기지 둘레의, 지형이 덜 생기는 구역.</summary>
        public static RectInt GetBaseArea(MapDefinition map, int width, int height)
        {
            int size = Mathf.Min(map.BaseAreaSize, width, height);
            return new RectInt((width - size) / 2, (height - size) / 2, size, size);
        }

        /// <summary>가장자리에서 band칸 안의, 적이 나오는 띠에 속하는 칸인지 확인한다.</summary>
        public static bool IsSpawnBand(Vector2Int cell, int width, int height, int band)
        {
            return Mathf.Min(Mathf.Min(cell.x, cell.y), Mathf.Min(width - 1 - cell.x, height - 1 - cell.y)) < band;
        }

        /// <summary>그 가장자리의 가운데 칸.</summary>
        public static Vector2Int GetSideCenter(MapSide side, int width, int height)
        {
            switch (side)
            {
                case MapSide.North: return new Vector2Int(width / 2, height - 1);
                case MapSide.East: return new Vector2Int(width - 1, height / 2);
                case MapSide.South: return new Vector2Int(width / 2, 0);
                default: return new Vector2Int(0, height / 2);
            }
        }

        /// <summary>그 가장자리의 띠에 속하는 칸. 두 가장자리가 겹치는 모서리는 뺀다.</summary>
        public static List<Vector2Int> GetSideCells(MapSide side, int width, int height, int band)
        {
            var cells = new List<Vector2Int>();
            bool horizontal = side == MapSide.North || side == MapSide.South;
            int length = horizontal ? width : height;
            for (int depth = 0; depth < band; depth++)
            {
                for (int i = band; i < length - band; i++)
                {
                    if (side == MapSide.North) cells.Add(new Vector2Int(i, height - 1 - depth));
                    else if (side == MapSide.South) cells.Add(new Vector2Int(i, depth));
                    else if (side == MapSide.East) cells.Add(new Vector2Int(width - 1 - depth, i));
                    else cells.Add(new Vector2Int(depth, i));
                }
            }
            return cells;
        }

        public static MapLayout Generate(MapDefinition map, int width, int height, int seed)
        {
            MapLayout layout = null;
            for (int attempt = 0; attempt < Attempts; attempt++)
            {
                layout = new MapLayout(map, width, height);
                var random = new System.Random(unchecked(seed + attempt * 7919));
                layout.PlaceNests(random);
                layout.PlaceTerrain(random);
                if (!layout.IsOpen())
                {
                    // 마지막 시도에서도 막히면 길을 뚫는다
                    if (attempt < Attempts - 1) continue;
                    layout.Carve();
                }
                layout.PlaceAltar(random);
                layout.PlaceNodes(random);
                return layout;
            }
            return layout;
        }

        private RectInt Area => GetBaseArea(map, width, height);

        private bool Contains(Vector2Int cell)
        {
            return cell.x >= 0 && cell.y >= 0 && cell.x < width && cell.y < height;
        }

        private static int Distance(Vector2Int a, Vector2Int b)
        {
            return Mathf.Max(Mathf.Abs(a.x - b.x), Mathf.Abs(a.y - b.y));
        }

        private bool IsPlain(Vector2Int cell)
        {
            return Contains(cell) && !terrain.ContainsKey(cell) && !nodeCells.Contains(cell)
                   && !kept.Contains(cell) && !IsSpawnBand(cell, width, height, map.SpawnMargin)
                   && !IsNearBase(cell) && !IsNearNest(cell, map.NestClearRadius);
        }

        private bool IsNearNest(Vector2Int cell, int radius)
        {
            foreach (NestSite nest in nests)
            {
                if (Distance(nest.Cell, cell) <= radius) return true;
            }
            return false;
        }

        // 나오는 곳의 방향마다 그 쪽의 부채꼴을 둥지 수로 나눠, 한 곳에 몰리지 않게 놓는다
        private void PlaceNests(System.Random random)
        {
            if (map.Nest == null || map.NestsPerSide <= 0) return;

            Vector2Int center = GetCenter(width, height);
            for (int spawn = 0; spawn < map.Spawns.Count; spawn++)
            {
                Vector2Int toSide = SideCenter(map.Spawns[spawn]) - center;
                double middle = Math.Atan2(toSide.y, toSide.x);
                double slice = Math.PI * 0.5 / map.NestsPerSide;
                for (int i = 0; i < map.NestsPerSide; i++)
                {
                    bool placed = false;
                    for (int tries = 0; tries < NodeTries && !placed; tries++)
                    {
                        // 처음에는 맡은 조각 안에서 찾고, 자리가 없으면 그 방향 전체에서 찾는다
                        double from = tries < NodeTries / 2 ? middle - Math.PI * 0.25 + slice * i : middle - Math.PI * 0.25;
                        double span = tries < NodeTries / 2 ? slice : Math.PI * 0.5;
                        double angle = from + span * (0.1 + random.NextDouble() * 0.8);
                        double distance = map.NestNearDistance
                                          + random.NextDouble() * (map.NestFarDistance - map.NestNearDistance);
                        var cell = center + new Vector2Int((int)Math.Round(Math.Cos(angle) * distance),
                            (int)Math.Round(Math.Sin(angle) * distance));
                        if (!CanHoldNest(cell)) continue;

                        nests.Add(new NestSite(spawn, cell));
                        placed = true;
                    }
                    if (!placed) Debug.LogWarning($"[맵 생성] 둥지를 놓을 자리가 없습니다: {map.Spawns[spawn].name}");
                }
            }
        }

        private bool CanHoldNest(Vector2Int cell)
        {
            int clear = map.NestClearRadius;
            int band = map.SpawnMargin;
            if (cell.x - clear < band || cell.y - clear < band
                || cell.x + clear > width - 1 - band || cell.y + clear > height - 1 - band) return false;
            if (Vector2Int.Distance(cell, GetCenter(width, height)) < map.NestNearDistance) return false;

            foreach (NestSite nest in nests)
            {
                if (Vector2Int.Distance(nest.Cell, cell) < map.NestSpacing) return false;
            }
            return true;
        }

        private bool IsNearBase(Vector2Int cell)
        {
            int radius = map.BaseClearRadius;
            return (cell - GetCenter(width, height)).sqrMagnitude <= radius * radius;
        }

        private bool IsPassable(Vector2Int cell)
        {
            return Contains(cell) && !nodeCells.Contains(cell) && !kept.Contains(cell)
                   && !IsNearNest(cell, Nest.HalfSize)
                   && (!terrain.TryGetValue(cell, out TerrainDefinition found) || found.Passable);
        }

        // 제단은 기지 둘레 구역의 평지 중, 길을 끊지 않는 곳에 둔다
        private void PlaceAltar(System.Random random)
        {
            RectInt area = Area;
            for (int tries = 0; tries < NodeTries; tries++)
            {
                var cell = new Vector2Int(random.Next(area.xMin, area.xMax), random.Next(area.yMin, area.yMax));
                if (!IsPlain(cell)) continue;

                kept.Add(cell);
                if (IsOpen())
                {
                    Altar = cell;
                    return;
                }
                kept.Remove(cell);
            }
            Debug.LogWarning("[맵 생성] 제단을 놓을 칸을 찾지 못했습니다");
        }

        // 지형마다 정해진 비율만큼, 덩어리로 놓는다
        private void PlaceTerrain(System.Random random)
        {
            RectInt area = Area;
            foreach (TerrainPlacement entry in map.Terrains)
            {
                if (entry.terrain == null) continue;

                int target = Mathf.RoundToInt(entry.coverage * width * height);
                int placed = 0;
                for (int tries = 0; placed < target && tries < target * 4; tries++)
                {
                    var frontier = new List<Vector2Int> { new Vector2Int(random.Next(width), random.Next(height)) };
                    int size = random.Next(entry.minSize, Mathf.Max(entry.minSize, entry.maxSize) + 1);
                    while (size > 0 && placed < target && frontier.Count > 0)
                    {
                        int index = random.Next(frontier.Count);
                        Vector2Int cell = frontier[index];
                        frontier.RemoveAt(index);
                        if (!IsPlain(cell) || (area.Contains(cell) && random.NextDouble() > AreaChance)) continue;

                        terrain.Add(cell, entry.terrain);
                        placed++;
                        size--;
                        foreach (Vector2Int direction in Directions) frontier.Add(cell + direction);
                    }
                }
            }
        }

        private Vector2Int SideCenter(SpawnData spawn)
        {
            return GetSideCenter(spawn.side, width, height);
        }

        // 첫 번째 나오는 곳에서 걸어서 갈 수 있는 칸
        private HashSet<Vector2Int> GetReachable()
        {
            var reached = new HashSet<Vector2Int>();
            if (map.Spawns.Count == 0) return reached;

            var open = new Queue<Vector2Int>();
            open.Enqueue(SideCenter(map.Spawns[0]));
            reached.Add(SideCenter(map.Spawns[0]));
            while (open.Count > 0)
            {
                Vector2Int cell = open.Dequeue();
                foreach (Vector2Int direction in Directions)
                {
                    Vector2Int next = cell + direction;
                    if (IsPassable(next) && reached.Add(next)) open.Enqueue(next);
                }
            }
            return reached;
        }

        // 모든 나오는 곳과 기지가 이어지고, 기지 둘레에 평지가 충분히 남아 있는지 확인한다
        private bool IsOpen()
        {
            HashSet<Vector2Int> reached = GetReachable();
            foreach (SpawnData spawn in map.Spawns)
            {
                if (!reached.Contains(SideCenter(spawn))) return false;
            }
            if (!reached.Contains(GetCenter(width, height))) return false;
            foreach (NestSite nest in nests)
            {
                if (!reached.Contains(GetNestFront(nest.Cell))) return false;
            }

            RectInt area = Area;
            int open = 0;
            foreach (Vector2Int cell in area.allPositionsWithin)
            {
                if (reached.Contains(cell) && !terrain.ContainsKey(cell)) open++;
            }
            return open >= area.width * area.height * OpenAreaRatio;
        }

        // 둥지의 가운데 쪽 바로 바깥 칸
        private Vector2Int GetNestFront(Vector2Int nest)
        {
            Vector2Int toCenter = GetCenter(width, height) - nest;
            Vector2Int step = Math.Abs(toCenter.x) > Math.Abs(toCenter.y)
                ? new Vector2Int(Math.Sign(toCenter.x), 0)
                : new Vector2Int(0, Math.Sign(toCenter.y));
            return nest + step * (Nest.HalfSize + 1);
        }

        // 각 나오는 곳과 둥지에서 가운데까지 막는 지형을 걷어 낸다
        private void Carve()
        {
            Vector2Int center = GetCenter(width, height);
            var starts = new List<Vector2Int>();
            foreach (SpawnData spawn in map.Spawns) starts.Add(SideCenter(spawn));
            foreach (NestSite nest in nests) starts.Add(GetNestFront(nest.Cell));
            foreach (Vector2Int start in starts)
            {
                Vector2Int cell = start;
                while (cell != center)
                {
                    if (cell.x != center.x) cell.x += Math.Sign(center.x - cell.x);
                    else cell.y += Math.Sign(center.y - cell.y);
                    terrain.Remove(cell);
                }
            }
            RectInt area = Area;
            foreach (Vector2Int position in area.allPositionsWithin) terrain.Remove(position);
        }

        // 기지 가까이에 놓을 것을 먼저 놓고, 나머지는 먼 곳에 놓는다
        private void PlaceNodes(System.Random random)
        {
            foreach (NodePlacement entry in map.Nodes)
            {
                if (entry.node == null) continue;

                int near = Mathf.Min(entry.nearCount, entry.count);
                int missing = PlaceNear(random, entry, near) + PlaceFar(random, entry, entry.count - near);
                if (missing > 0)
                {
                    Debug.LogWarning($"[맵 생성] {entry.node.DisplayName}을(를) 놓을 자리가 모자랍니다: {missing}곳");
                }
            }
        }

        // 덩어리마다 방향을 나눠 한쪽에 몰리지 않게 한다. 놓지 못한 수를 돌려준다
        private int PlaceNear(System.Random random, NodePlacement entry, int total)
        {
            if (total <= 0) return 0;

            int groups = Mathf.CeilToInt((float)total / Mathf.Max(entry.clusterMax, 1));
            double start = random.NextDouble() * Math.PI * 2.0;
            Vector2Int center = GetCenter(width, height);
            int missing = 0;
            for (int i = 0; i < groups; i++)
            {
                int size = total / groups + (i < total % groups ? 1 : 0);
                bool placed = false;
                for (int tries = 0; tries < NodeTries && !placed; tries++)
                {
                    // 처음에는 맡은 방향에서 찾고, 자리가 없으면 넓혀 찾는다
                    double spread = Math.PI / groups * (tries < NodeTries / 2 ? 0.5 : 2.0);
                    double angle = start + Math.PI * 2.0 * i / groups + (random.NextDouble() * 2.0 - 1.0) * spread;
                    double distance = entry.nearFrom + random.NextDouble() * (entry.nearTo - entry.nearFrom);
                    var seed = center + new Vector2Int((int)Math.Round(Math.Cos(angle) * distance),
                        (int)Math.Round(Math.Sin(angle) * distance));
                    placed = TryAddCluster(random, entry, seed, size, entry.nearFrom, entry.nearTo);
                }
                if (!placed) missing += size;
            }
            return missing;
        }

        private int PlaceFar(System.Random random, NodePlacement entry, int total)
        {
            int remaining = total;
            for (int failed = 0; remaining > 0 && failed < NodeTries * 4;)
            {
                int size = Mathf.Min(remaining,
                    random.Next(entry.clusterMin, Mathf.Max(entry.clusterMin, entry.clusterMax) + 1));
                var seed = new Vector2Int(random.Next(width), random.Next(height));
                if (TryAddCluster(random, entry, seed, size, entry.farFrom, int.MaxValue)) remaining -= size;
                else failed++;
            }
            return remaining;
        }

        // 한 칸에서 상하좌우로 넓혀 가며 덩어리를 만든다. 다 채우지 못하거나 길이 끊기면 놓지 않는다
        private bool TryAddCluster(System.Random random, NodePlacement entry, Vector2Int seed, int size, int from, int to)
        {
            if (!CanHoldNode(seed, entry.spacing, from, to)) return false;

            var cluster = new List<Vector2Int>();
            var frontier = new List<Vector2Int> { seed };
            var seen = new HashSet<Vector2Int> { seed };
            while (cluster.Count < size && frontier.Count > 0)
            {
                int index = random.Next(frontier.Count);
                Vector2Int cell = frontier[index];
                frontier.RemoveAt(index);
                if (!CanHoldNode(cell, entry.spacing, from, to)) continue;

                cluster.Add(cell);
                foreach (Vector2Int direction in Directions)
                {
                    if (seen.Add(cell + direction)) frontier.Add(cell + direction);
                }
            }
            if (cluster.Count < size) return false;

            foreach (Vector2Int cell in cluster)
            {
                nodeCells.Add(cell);
                nodes.Add(new Node(entry.node, cell));
            }
            if (IsOpen()) return true;

            foreach (Vector2Int cell in cluster) nodeCells.Remove(cell);
            nodes.RemoveRange(nodes.Count - cluster.Count, cluster.Count);
            return false;
        }

        private bool CanHoldNode(Vector2Int cell, int spacing, int from, int to)
        {
            if (!IsPlain(cell)) return false;

            float distance = Vector2Int.Distance(cell, GetCenter(width, height));
            if (distance < from || distance > to) return false;

            foreach (Node node in nodes)
            {
                if (Distance(node.Cell, cell) <= spacing) return false;
            }
            return true;
        }
    }
}
