using System;
using System.Collections.Generic;
using TowerDefense.Economy;
using TowerDefense.Game;
using UnityEngine;

namespace TowerDefense.World
{
    /// <summary>
    /// 무작위로 정한 지형과 자원 노드의 배치. 같은 번호(시드)면 같은 배치가 나온다.
    /// 적이 나오는 가장자리의 띠에는 아무것도 놓지 않으며, 띠는 지형과 노드만으로는 기지를 놓는 구역과 막히지 않는다.
    /// </summary>
    public class MapLayout
    {
        private const int Attempts = 30;
        private const int NodeTries = 300;
        // 기지를 놓는 구역에는 지형이 덜 생긴다
        private const double AreaChance = 0.5;
        // 기지를 놓을 수 있는 칸이 구역에서 차지해야 하는 비율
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

        private readonly Dictionary<Vector2Int, TerrainDefinition> terrain = new Dictionary<Vector2Int, TerrainDefinition>();
        private readonly List<Node> nodes = new List<Node>();
        private readonly HashSet<Vector2Int> nodeCells = new HashSet<Vector2Int>();
        private readonly HashSet<Vector2Int> kept = new HashSet<Vector2Int>();
        private readonly MapDefinition map;
        private readonly int width;
        private readonly int height;

        public IReadOnlyDictionary<Vector2Int, TerrainDefinition> Terrain => terrain;
        public IReadOnlyList<Node> Nodes => nodes;
        /// <summary>제단을 놓을 칸.</summary>
        public Vector2Int Altar { get; private set; }

        private MapLayout(MapDefinition map, int width, int height)
        {
            this.map = map;
            this.width = width;
            this.height = height;
        }

        /// <summary>기지를 놓을 수 있는 구역. 맵의 가운데.</summary>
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
                   && !kept.Contains(cell) && !IsSpawnBand(cell, width, height, map.SpawnMargin);
        }

        private bool IsPassable(Vector2Int cell)
        {
            return Contains(cell) && !nodeCells.Contains(cell) && !kept.Contains(cell)
                   && (!terrain.TryGetValue(cell, out TerrainDefinition found) || found.Passable);
        }

        // 제단은 기지를 놓는 구역의 평지 중, 길을 끊지 않는 곳에 둔다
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

        private Vector2Int Center(SpawnData spawn)
        {
            return GetSideCenter(spawn.side, width, height);
        }

        // 첫 번째 나오는 곳에서 걸어서 갈 수 있는 칸
        private HashSet<Vector2Int> GetReachable()
        {
            var reached = new HashSet<Vector2Int>();
            if (map.Spawns.Count == 0) return reached;

            var open = new Queue<Vector2Int>();
            open.Enqueue(Center(map.Spawns[0]));
            reached.Add(Center(map.Spawns[0]));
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

        // 모든 나오는 곳이 이어지고, 기지를 놓을 평지가 구역에 충분히 남아 있는지 확인한다
        private bool IsOpen()
        {
            HashSet<Vector2Int> reached = GetReachable();
            foreach (SpawnData spawn in map.Spawns)
            {
                if (!reached.Contains(Center(spawn))) return false;
            }

            RectInt area = Area;
            int open = 0;
            foreach (Vector2Int cell in area.allPositionsWithin)
            {
                if (reached.Contains(cell) && !terrain.ContainsKey(cell)) open++;
            }
            return open >= area.width * area.height * OpenAreaRatio;
        }

        // 각 나오는 곳에서 가운데까지 막는 지형을 걷어 낸다
        private void Carve()
        {
            var center = new Vector2Int(width / 2, height / 2);
            foreach (SpawnData spawn in map.Spawns)
            {
                Vector2Int cell = Center(spawn);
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

        private void PlaceNodes(System.Random random)
        {
            var center = new Vector2Int(width / 2, height / 2);
            foreach (NodePlacement entry in map.Nodes)
            {
                if (entry.node == null) continue;

                // 가까이 둘 수를 먼저 채우고, 나머지는 바깥에 놓는다
                for (int i = 0; i < entry.count; i++)
                {
                    bool near = i < entry.nearCount;
                    for (int tries = 0; tries < NodeTries; tries++)
                    {
                        var cell = new Vector2Int(random.Next(width), random.Next(height));
                        if ((Distance(cell, center) <= map.NearRadius) != near || !TryAddNode(entry.node, cell)) continue;

                        break;
                    }
                }
            }
        }

        private bool TryAddNode(ResourceNodeDefinition definition, Vector2Int cell)
        {
            if (!IsPlain(cell)) return false;
            foreach (Node node in nodes)
            {
                // 사이를 지나갈 수 있게 붙여 놓지 않는다
                if (Distance(node.Cell, cell) < 2) return false;
            }

            nodeCells.Add(cell);
            nodes.Add(new Node(definition, cell));
            // 새 노드 때문에 길이 끊기거나 먼저 놓은 노드에 다가갈 수 없게 되면 놓지 않는다
            if (!IsOpen() || !AreNodesReachable())
            {
                nodeCells.Remove(cell);
                nodes.RemoveAt(nodes.Count - 1);
                return false;
            }
            return true;
        }

        // 모든 노드는 다가가서 채집할 수 있어야 한다
        private bool AreNodesReachable()
        {
            HashSet<Vector2Int> reached = GetReachable();
            foreach (Node node in nodes)
            {
                bool beside = false;
                foreach (Vector2Int direction in Directions) beside |= reached.Contains(node.Cell + direction);
                if (!beside) return false;
            }
            return true;
        }
    }
}
