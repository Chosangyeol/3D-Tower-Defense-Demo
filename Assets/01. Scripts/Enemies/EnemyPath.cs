using System.Collections.Generic;
using UnityEngine;

namespace TowerDefense.Enemies
{
    /// <summary>
    /// 입구 하나에서 기지까지의 길. 적은 이 길의 지점을 차례로 따라간다. EnemyPathNetwork가 맵 데이터로 만든다.
    /// </summary>
    public class EnemyPath
    {
        private readonly List<Vector3> points;
        private readonly List<Vector2Int> cells;

        public EnemyPath(string name, List<Vector3> points, List<Vector2Int> cells, float goalRadius)
        {
            Name = name;
            this.points = points;
            this.cells = cells;
            GoalRadius = goalRadius;
            for (int i = 1; i < points.Count; i++) Length += Vector3.Distance(points[i - 1], points[i]);
        }

        /// <summary>입구 이름.</summary>
        public string Name { get; }
        public int PointCount => points.Count;
        /// <summary>시작점부터 끝점까지의 길이.</summary>
        public float Length { get; }
        /// <summary>끝에 놓인 기지의 반지름. 적은 이 앞에서 멈춘다.</summary>
        public float GoalRadius { get; }
        /// <summary>길이 지나는 칸. 입구부터 순서대로이며 중복은 없다.</summary>
        public IReadOnlyList<Vector2Int> Cells => cells;

        public Vector3 GetPoint(int index)
        {
            return points[index];
        }
    }
}
