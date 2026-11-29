using UnityEngine;

namespace TowerDefense.Enemies
{
    /// <summary>적이 나오는 곳 하나. EnemyNavigation이 맵 데이터로 만든다.</summary>
    public class SpawnPoint
    {
        public SpawnPoint(string name, Vector2Int cell, Vector3 position)
        {
            Name = name;
            Cell = cell;
            Position = position;
        }

        public string Name { get; }
        public Vector2Int Cell { get; }
        public Vector3 Position { get; }
    }
}
