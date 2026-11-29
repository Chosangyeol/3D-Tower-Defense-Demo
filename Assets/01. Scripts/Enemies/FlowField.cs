using System;
using System.Collections.Generic;
using UnityEngine;

namespace TowerDefense.Enemies
{
    /// <summary>
    /// 모든 칸에서 목표 칸으로 가는 길. 상하좌우로만 움직인다.
    /// 설치물을 부수지 않고 갈 수 있으면 가장 빨리 가는 길을, 길이 완전히 막혔으면 부숴야 하는 체력이 가장 적은 길을 고른다.
    /// 느린 지형은 그만큼 먼 길로 친다.
    /// 한 번 계산하면 적이 몇이든 함께 쓴다.
    /// </summary>
    public class FlowField
    {
        private static readonly Vector2Int[] Directions =
            { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

        private struct Node
        {
            public float Break;
            public float Distance;
            public int Index;
        }

        // 부수는 양이 적은 것이 먼저, 같으면 가까운 것이 먼저
        private class NodeOrder : IComparer<Node>
        {
            public int Compare(Node a, Node b)
            {
                int order = a.Break.CompareTo(b.Break);
                if (order == 0) order = a.Distance.CompareTo(b.Distance);
                return order != 0 ? order : a.Index.CompareTo(b.Index);
            }
        }

        private readonly int width;
        private readonly int height;
        private readonly int[] next;
        private readonly float[] distances;
        private readonly float[] breakCost;

        public FlowField(int width, int height)
        {
            this.width = width;
            this.height = height;
            next = new int[width * height];
            distances = new float[width * height];
            breakCost = new float[width * height];
            Clear();
        }

        /// <param name="goal">모든 길이 향하는 칸</param>
        /// <param name="cost">칸에 들어가려면 부숴야 하는 양. 빈 칸은 0, 지나갈 수 없는 칸은 음수</param>
        /// <param name="length">칸 하나를 지나는 길이. 평지는 1. 비우면 모두 1</param>
        public void Compute(Vector2Int goal, Func<Vector2Int, float> cost, Func<Vector2Int, float> length = null)
        {
            Clear();

            var open = new SortedSet<Node>(new NodeOrder());
            var done = new bool[next.Length];
            int start = Index(goal);
            distances[start] = 0f;
            breakCost[start] = 0f;
            open.Add(new Node { Break = 0f, Distance = 0f, Index = start });

            while (open.Count > 0)
            {
                Node node = open.Min;
                open.Remove(node);
                if (done[node.Index]) continue;

                done[node.Index] = true;
                var cell = new Vector2Int(node.Index % width, node.Index / width);
                // 이웃에서 이 칸으로 들어오려면 이 칸에 있는 것을 부숴야 한다
                float enter = node.Index == start ? 0f : Mathf.Max(cost(cell), 0f);
                foreach (Vector2Int direction in Directions)
                {
                    Vector2Int neighbour = cell + direction;
                    if (!Contains(neighbour)) continue;

                    int index = Index(neighbour);
                    if (done[index] || cost(neighbour) < 0f) continue;

                    float total = node.Break + enter;
                    // 두 칸의 가운데 사이를 가므로 반씩 지난다
                    float step = length != null ? (length(cell) + length(neighbour)) * 0.5f : 1f;
                    float distance = node.Distance + step;
                    if (total > breakCost[index]) continue;
                    // 계산 오차로 같은 길이 다시 열리지 않게 조금이라도 짧을 때만 바꾼다
                    if (total == breakCost[index] && distance >= distances[index] - 0.0001f) continue;

                    if (distances[index] >= 0f)
                    {
                        open.Remove(new Node { Break = breakCost[index], Distance = distances[index], Index = index });
                    }
                    breakCost[index] = total;
                    distances[index] = distance;
                    next[index] = node.Index;
                    open.Add(new Node { Break = total, Distance = distance, Index = index });
                }
            }
        }

        // 계산하기 전에는 어디에서도 갈 수 없다
        private void Clear()
        {
            for (int i = 0; i < next.Length; i++)
            {
                next[i] = -1;
                distances[i] = -1f;
                breakCost[i] = float.MaxValue;
            }
        }

        /// <summary>목표로 가는 다음 칸. 길이 없거나 목표 칸이면 false.</summary>
        public bool TryGetNext(Vector2Int cell, out Vector2Int result)
        {
            result = default;
            if (!Contains(cell) || next[Index(cell)] < 0) return false;

            int index = next[Index(cell)];
            result = new Vector2Int(index % width, index / width);
            return true;
        }

        /// <summary>목표까지의 길이 (평지의 칸 수). 길이 없으면 -1.</summary>
        public float GetDistance(Vector2Int cell)
        {
            return Contains(cell) ? distances[Index(cell)] : -1f;
        }

        /// <summary>목표까지 설치물을 부수지 않고 갈 수 있는지 여부.</summary>
        public bool IsOpen(Vector2Int cell)
        {
            return Contains(cell) && distances[Index(cell)] >= 0f && breakCost[Index(cell)] <= 0f;
        }

        private bool Contains(Vector2Int cell)
        {
            return cell.x >= 0 && cell.y >= 0 && cell.x < width && cell.y < height;
        }

        private int Index(Vector2Int cell)
        {
            return cell.y * width + cell.x;
        }
    }
}
