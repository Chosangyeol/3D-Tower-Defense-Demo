using System.Collections.Generic;
using TowerDefense.Enemies;

namespace TowerDefense.Waves
{
    /// <summary>한 곳에서 나올 적의 종류와 수.</summary>
    public class SpawnForecast
    {
        public readonly struct Entry
        {
            public Entry(EnemyDefinition enemy, int count)
            {
                Enemy = enemy;
                Count = count;
            }

            public EnemyDefinition Enemy { get; }
            public int Count { get; }
        }

        private readonly List<Entry> entries = new List<Entry>();

        public SpawnForecast(SpawnPoint spawn)
        {
            Spawn = spawn;
        }

        public SpawnPoint Spawn { get; }
        /// <summary>처음 나오는 순서. 같은 적은 합친다.</summary>
        public IReadOnlyList<Entry> Entries => entries;

        public bool HasBoss => entries.Exists(entry => entry.Enemy.IsBoss);
        public bool HasGround => entries.Exists(entry => !entry.Enemy.Flying);
        public bool HasFlying => entries.Exists(entry => entry.Enemy.Flying);

        public void Add(EnemyDefinition enemy, int count)
        {
            int index = entries.FindIndex(entry => entry.Enemy == enemy);
            if (index < 0) entries.Add(new Entry(enemy, count));
            else entries[index] = new Entry(enemy, entries[index].Count + count);
        }

        /// <summary>"일반 11, 탱커 2" 형태의 글자.</summary>
        public string DescribeEnemies()
        {
            var parts = new List<string>();
            foreach (Entry entry in entries)
            {
                parts.Add(entry.Enemy.IsBoss
                    ? $"보스 {entry.Enemy.DisplayName}"
                    : $"{entry.Enemy.DisplayName} {entry.Count}");
            }
            return string.Join(", ", parts);
        }
    }
}
