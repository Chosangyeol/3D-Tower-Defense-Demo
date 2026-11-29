using System;
using System.Collections.Generic;
using UnityEngine;

namespace TowerDefense.Enemies
{
    /// <summary>
    /// 모든 칸에서 목표 칸으로 가는 길. 상하좌우와 대각선으로 이어진다.
    /// 돌아가는 길과 설치물을 부수고 가는 길 중, 걷는 길이에 부수는 수고를 길이로 바꿔 더한 값이 작은 쪽을 고른다.
    /// 느린 지형은 그만큼 먼 길로 친다. 대각선은 네 칸이 모두 비어 있을 때만 지나므로,
    /// 모서리만 맞닿은 두 설치물 사이는 지나가지 못한다.
    /// 부수는 수고가 같은 적은 한 번 계산한 것을 함께 쓴다.
    /// </summary>
    public class FlowField
    {
        private static readonly Vector2Int[] Directions =
        {
            new Vector2Int(0, 1), new Vector2Int(1, 0), new Vector2Int(0, -1), new Vector2Int(-1, 0),
            new Vector2Int(1, 1), new Vector2Int(1, -1), new Vector2Int(-1, -1), new Vector2Int(-1, 1)
        };

        private const float Diagonal = 1.41421356f;

        private struct Node
        {
            public float Cost;
            public int Index;
        }

        private readonly int width;
        private readonly int height;
        private readonly int[] next;
        private readonly float[] costs;
        private readonly float[] distances;
        private readonly bool[] breaks;
        private readonly bool[] done;
        // 계산하는 동안 칸마다 한 번만 물어본 값
        private readonly float[] healths;
        private readonly float[] lengths;
        // 값이 가장 작은 것이 먼저 나오는 힙
        private readonly List<Node> open = new List<Node>();

        public FlowField(int width, int height)
        {
            this.width = width;
            this.height = height;
            next = new int[width * height];
            costs = new float[width * height];
            distances = new float[width * height];
            breaks = new bool[width * height];
            done = new bool[width * height];
            healths = new float[width * height];
            lengths = new float[width * height];
            Clear();
        }

        /// <param name="goal">모든 길이 향하는 칸</param>
        /// <param name="health">칸에 들어가려면 부숴야 하는 체력. 빈 칸은 0, 지나갈 수 없는 칸은 음수</param>
        /// <param name="breakWeight">체력 1을 부수는 수고를 몇 칸을 걷는 것으로 칠지</param>
        /// <param name="length">칸 하나를 지나는 길이. 평지는 1. 비우면 모두 1</param>
        public void Compute(Vector2Int goal, Func<Vector2Int, float> health, float breakWeight,
            Func<Vector2Int, float> length = null)
        {
            Clear();
            for (int i = 0; i < next.Length; i++)
            {
                var each = new Vector2Int(i % width, i / width);
                healths[i] = health(each);
                lengths[i] = length != null ? length(each) : 1f;
            }

            int start = Index(goal);
            costs[start] = 0f;
            distances[start] = 0f;
            Push(new Node { Cost = 0f, Index = start });

            while (open.Count > 0)
            {
                int current = Pop().Index;
                if (done[current]) continue;

                done[current] = true;
                var cell = new Vector2Int(current % width, current / width);
                // 이웃에서 이 칸으로 들어오려면 이 칸에 있는 것을 부숴야 한다
                float inside = current == start ? 0f : Mathf.Max(healths[current], 0f);
                for (int i = 0; i < Directions.Length; i++)
                {
                    Vector2Int neighbour = cell + Directions[i];
                    if (!Contains(neighbour)) continue;

                    int index = Index(neighbour);
                    if (done[index]) continue;

                    float own = healths[index];
                    if (own < 0f) continue;

                    bool diagonal = i >= 4;
                    if (diagonal && (inside > 0f || own > 0f
                                     || healths[neighbour.y * width + cell.x] != 0f
                                     || healths[cell.y * width + neighbour.x] != 0f)) continue;

                    // 두 칸의 가운데 사이를 가므로 반씩 지난다
                    float step = (lengths[current] + lengths[index]) * 0.5f;
                    if (diagonal) step *= Diagonal;
                    float total = costs[current] + step + inside * breakWeight;
                    // 계산 오차로 같은 길이 다시 열리지 않게 조금이라도 작을 때만 바꾼다
                    if (total >= costs[index] - 0.0001f) continue;

                    costs[index] = total;
                    distances[index] = distances[current] + step;
                    breaks[index] = breaks[current] || inside > 0f;
                    next[index] = current;
                    Push(new Node { Cost = total, Index = index });
                }
            }
        }

        // 계산하기 전에는 어디에서도 갈 수 없다
        private void Clear()
        {
            open.Clear();
            for (int i = 0; i < next.Length; i++)
            {
                next[i] = -1;
                costs[i] = float.MaxValue;
                distances[i] = -1f;
                breaks[i] = false;
                done[i] = false;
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

        /// <summary>고른 길을 따라 목표까지의 길이 (평지의 칸 수). 길이 없으면 -1.</summary>
        public float GetDistance(Vector2Int cell)
        {
            return Contains(cell) ? distances[Index(cell)] : -1f;
        }

        /// <summary>고른 길이 설치물을 부수지 않고 목표까지 이어지는지 여부.</summary>
        public bool IsOpen(Vector2Int cell)
        {
            return Contains(cell) && distances[Index(cell)] >= 0f && !breaks[Index(cell)];
        }

        private bool Contains(Vector2Int cell)
        {
            return cell.x >= 0 && cell.y >= 0 && cell.x < width && cell.y < height;
        }

        private int Index(Vector2Int cell)
        {
            return cell.y * width + cell.x;
        }

        // 값이 같으면 번호가 작은 것이 먼저 나와, 같은 배치에서 항상 같은 길이 나온다
        private static bool IsBefore(Node a, Node b)
        {
            return a.Cost < b.Cost || (a.Cost == b.Cost && a.Index < b.Index);
        }

        private void Push(Node node)
        {
            open.Add(node);
            int child = open.Count - 1;
            while (child > 0)
            {
                int parent = (child - 1) / 2;
                if (!IsBefore(node, open[parent])) break;

                open[child] = open[parent];
                child = parent;
            }
            open[child] = node;
        }

        private Node Pop()
        {
            Node first = open[0];
            Node last = open[open.Count - 1];
            open.RemoveAt(open.Count - 1);
            if (open.Count == 0) return first;

            int parent = 0;
            while (true)
            {
                int child = parent * 2 + 1;
                if (child >= open.Count) break;
                if (child + 1 < open.Count && IsBefore(open[child + 1], open[child])) child++;
                if (!IsBefore(open[child], last)) break;

                open[parent] = open[child];
                parent = child;
            }
            open[parent] = last;
            return first;
        }
    }
}
