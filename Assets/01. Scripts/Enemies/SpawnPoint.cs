using System.Collections.Generic;
using UnityEngine;

namespace TowerDefense.Enemies
{
    /// <summary>적이 나오는 곳 하나. 맵의 한쪽 가장자리 전체이며, EnemyNavigation이 맵 데이터로 만든다.</summary>
    public class SpawnPoint
    {
        public SpawnPoint(string name, IReadOnlyList<Vector2Int> cells, Vector2Int center, Vector3 position)
        {
            Name = name;
            Cells = cells;
            Cell = center;
            Position = position;
        }

        public string Name { get; }
        /// <summary>적이 나올 수 있는 칸.</summary>
        public IReadOnlyList<Vector2Int> Cells { get; }
        /// <summary>가장자리의 가운데 칸. 예상 경로와 글자의 기준이다.</summary>
        public Vector2Int Cell { get; }
        public Vector3 Position { get; }
    }

    /// <summary>바닥에 표시할 예상 경로 하나: 나오는 곳과 그곳에서 나올 적의 종류.</summary>
    public readonly struct RouteRequest
    {
        public RouteRequest(SpawnPoint spawn, EnemyDefinition enemy)
        {
            Spawn = spawn;
            Enemy = enemy;
        }

        public SpawnPoint Spawn { get; }
        public EnemyDefinition Enemy { get; }
    }
}
