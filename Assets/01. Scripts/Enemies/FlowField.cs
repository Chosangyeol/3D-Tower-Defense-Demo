using System;
using System.Collections.Generic;
using UnityEngine;

namespace TowerDefense.Enemies
{
    /// <summary>
    /// 모든 칸에서 목표 칸으로 가는 길. 상하좌우로만 움직인다.
    /// 설치물을 부수지 않고 갈 수 있으면 가장 짧은 길을, 길이 완전히 막혔으면 부숴야 하는 체력이 가장 적은 길을 고른다.
    /// 한 번 계산하면 적이 몇이든 함께 쓴다.
    /// </summary>
    public class FlowField
    {
        private static readonly Vector2Int[] Directions =
            { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

        private struct Node
        {
            public float Break;
            public int Steps;
            public int Index;
        }

        // 부수는 양이 적은 것이 먼저, 같으면 가까운 것이 먼저
        private class NodeOrder : IComparer<Node>
        {
            public int Compare(Node a, Node b)
            {
                int order = a.Break.CompareTo(b.Break);
                if (order == 0) order = a.Steps.CompareTo(b.Steps);
                return order != 0 ? order : a.Index.CompareTo(b.Index);
            }
        }

        private readonly int width;
        private readonly int height;
        private readonly int[] next;
        private readonly int[] steps;
        private readonly float[] breakCost;

        public FlowField(int width, int height)
        {
            this.width = width;
            this.height = height;
            next = new int[width * height];
            steps = new int[width * height];
            breakCost = new float[width * height];
        }

        /// <param name="goal">모든 길이 향하는 칸</param>
        /// <param name="cost">칸에 들어가려면 부숴야 하는 양. 빈 칸은 0, 지나갈 수 없는 칸은 음수</param>
        public void Compute(Vector2Int goal, Func<Vector2Int, float> cost)
        {
            for (int i = 0; i < next.Length; i++)
            {
                next[i] = -1;
                steps[i] = -1;
                breakCost[i] = float.MaxValue;
            }

            var open = new SortedSet<Node>(new NodeOrder());
            var done = new bool[next.Length];
            int start = Index(goal);
            steps[start] = 0;
            breakCost[start] = 0f;
            open.Add(new Node { Break = 0f, Steps = 0, Index = start });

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
                    int distance = node.Steps + 1;
                    if (total > breakCost[index] || (total == breakCost[index] && distance >= steps[index])) continue;

                    if (steps[index] >= 0)
                    {
                        open.Remove(new Node { Break = breakCost[index], Steps = steps[index], Index = index });
                    }
                    breakCost[index] = total;
                    steps[index] = distance;
                    next[index] = node.Index;
                    open.Add(new Node { Break = total, Steps = distance, Index = index });
                }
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

        /// <summary>목표까지 지나는 칸 수. 길이 없으면 -1.</summary>
        public int GetSteps(Vector2Int cell)
        {
            return Contains(cell) ? steps[Index(cell)] : -1;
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
