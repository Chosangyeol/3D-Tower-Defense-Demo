using System.Collections.Generic;
using TowerDefense.Combat;
using TowerDefense.Enemies;
using UnityEngine;

namespace TowerDefense.Towers
{
    /// <summary>
    /// 연쇄 번개. 대상에게 바로 피해를 주고, 그 적에서 가까운 다른 적으로 정해진 횟수만큼 튀며 피해를 준다.
    /// 튈 때마다 피해가 줄고, 한 번의 공격에 같은 적은 한 번만 맞는다. 튀는 적은 타워의 사거리 밖이어도 되지만
    /// 안개에 가려진 적에게는 튀지 않는다.
    /// </summary>
    [CreateAssetMenu(menuName = "Tower Defense/Tower Attack/Chain", fileName = "ChainAttack")]
    public class ChainAttack : TowerAttack
    {
        [Tooltip("번개가 지난 자리를 보여주는 표시")]
        [SerializeField] private LightningArc arcPrefab;

        public override void Fire(Tower tower, IReadOnlyList<Enemy> targets, TowerStats stats)
        {
            var struck = new HashSet<Enemy>(targets);
            // 피해를 주기 전에 모두 고른다. 처치된 적에서도 다음 적으로 튄다
            foreach (Enemy first in targets)
            {
                var chain = new List<Enemy> { first };
                for (int jump = 0; jump < stats.ChainJumps; jump++)
                {
                    Enemy next = FindNearest(chain[chain.Count - 1], stats, struck);
                    if (next == null) break;

                    struck.Add(next);
                    chain.Add(next);
                }

                var points = new List<Vector3> { tower.MuzzlePosition };
                float damage = stats.Damage;
                foreach (Enemy enemy in chain)
                {
                    points.Add(enemy.AimPosition);
                    enemy.Health.TakeDamage(damage);
                    damage *= 1f - stats.ChainFalloff;
                }
                if (arcPrefab != null) Instantiate(arcPrefab, points[0], Quaternion.identity).Show(points);
            }
        }

        // 그 적에게서 튀는 거리 안에 있는, 아직 맞지 않은 가장 가까운 적
        private static Enemy FindNearest(Enemy from, TowerStats stats, HashSet<Enemy> struck)
        {
            Enemy nearest = null;
            float best = stats.ChainRange * stats.ChainRange;
            foreach (Enemy enemy in Enemy.Active)
            {
                if (!enemy.IsAlive || !enemy.IsRevealed || !stats.CanHit(enemy.IsFlying) || struck.Contains(enemy))
                {
                    continue;
                }

                // 사거리와 같게 수평 거리만 본다
                Vector3 offset = enemy.transform.position - from.transform.position;
                offset.y = 0f;
                if (offset.sqrMagnitude > best) continue;

                best = offset.sqrMagnitude;
                nearest = enemy;
            }
            return nearest;
        }
    }
}
