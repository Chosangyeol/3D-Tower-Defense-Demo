using System.Collections.Generic;
using TowerDefense.Grid;
using UnityEngine;

namespace TowerDefense.Enemies
{
    /// <summary>
    /// 지상의 적끼리 서로 밀어내 겹치지 않게 한다. 몸이 크거나 공격 중인 적은 덜 밀린다.
    /// 비행하는 적은 서로 밀지 않는다.
    /// </summary>
    public class EnemyCrowd
    {
        // 겹친 만큼을 밀어내는 빠르기. 클수록 겹침이 빨리 풀린다
        private const float Rate = 20f;
        // 한 프레임에 벌리는 것을 되풀이하는 횟수
        private const int Passes = 3;
        // 공격 중인 적이 밀리는 정도. 자리를 잡은 적을 뒤에서 밀어내기 어렵게 한다
        private const float AnchoredMobility = 0.2f;

        private readonly BuildGrid grid;
        // 칸마다 그 칸에 있는 적의 번호
        private readonly List<int>[] buckets;
        private readonly List<int> used = new List<int>();
        private readonly List<Enemy> enemies = new List<Enemy>();
        private readonly List<Vector2> offsets = new List<Vector2>();

        public EnemyCrowd(BuildGrid grid)
        {
            this.grid = grid;
            buckets = new List<int>[grid.Width * grid.Height];
        }

        public void Separate(float deltaTime)
        {
            if (deltaTime <= 0f) return;

            float fraction = 1f - Mathf.Exp(-Rate * deltaTime);
            // 뒤에서 계속 밀려드는 곳은 한 번으로는 많이 겹쳐서 나누어 되풀이한다
            for (int pass = 0; pass < Passes; pass++) SeparateOnce(fraction);
        }

        private void SeparateOnce(float fraction)
        {
            Collect();
            for (int i = 0; i < enemies.Count; i++)
            {
                Vector2Int cell = grid.WorldToCell(enemies[i].transform.position);
                // 두 몸의 반지름을 더해도 칸 하나를 넘지 않으므로 둘레의 칸만 본다
                for (int y = cell.y - 1; y <= cell.y + 1; y++)
                {
                    for (int x = cell.x - 1; x <= cell.x + 1; x++)
                    {
                        if (!grid.Contains(new Vector2Int(x, y))) continue;

                        List<int> bucket = buckets[y * grid.Width + x];
                        if (bucket == null) continue;

                        foreach (int other in bucket)
                        {
                            if (other > i) Push(i, other, fraction);
                        }
                    }
                }
            }

            for (int i = 0; i < enemies.Count; i++)
            {
                if (offsets[i] != Vector2.zero) enemies[i].Shift(offsets[i]);
            }
        }

        private void Collect()
        {
            foreach (int index in used) buckets[index].Clear();
            used.Clear();
            enemies.Clear();
            offsets.Clear();
            foreach (Enemy enemy in Enemy.Active)
            {
                if (!enemy.IsAlive || enemy.IsFlying) continue;

                Vector2Int cell = grid.WorldToCell(enemy.transform.position);
                if (!grid.Contains(cell)) continue;

                int index = cell.y * grid.Width + cell.x;
                List<int> bucket = buckets[index] ?? (buckets[index] = new List<int>());
                if (bucket.Count == 0) used.Add(index);
                bucket.Add(enemies.Count);
                enemies.Add(enemy);
                offsets.Add(Vector2.zero);
            }
        }

        private void Push(int first, int second, float fraction)
        {
            Enemy a = enemies[first];
            Enemy b = enemies[second];
            Vector3 delta = a.transform.position - b.transform.position;
            var apart = new Vector2(delta.x, delta.z);
            float room = a.CollisionRadius + b.CollisionRadius;
            float squared = apart.sqrMagnitude;
            if (squared >= room * room) return;

            float distance = Mathf.Sqrt(squared);
            // 정확히 겹쳐 있으면 번호에 따라 정한 방향으로 벌린다
            Vector2 direction = distance > 0.001f
                ? apart / distance
                : new Vector2(Mathf.Cos(first * 2.4f), Mathf.Sin(first * 2.4f));
            float overlap = (room - distance) * fraction;
            float weightA = GetWeight(a);
            float weightB = GetWeight(b);
            float share = weightA / (weightA + weightB);
            offsets[first] += direction * (overlap * share);
            offsets[second] -= direction * (overlap * (1f - share));
        }

        // 밀리는 정도. 작은 적일수록 많이 밀린다
        private static float GetWeight(Enemy enemy)
        {
            float mobility = enemy.IsAttacking ? AnchoredMobility : 1f;
            return mobility / (enemy.CollisionRadius * enemy.CollisionRadius);
        }
    }
}
