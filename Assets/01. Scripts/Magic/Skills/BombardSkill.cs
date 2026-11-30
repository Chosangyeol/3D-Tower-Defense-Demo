using TowerDefense.Combat;
using TowerDefense.Enemies;
using TowerDefense.Nests;
using UnityEngine;

namespace TowerDefense.Magic
{
    /// <summary>
    /// 잠시 시전한 뒤 겨눈 곳 둘레의 모든 적과 둥지에 큰 피해를 준다. 시전을 시작할 때의 지점에 떨어진다.
    /// </summary>
    [CreateAssetMenu(menuName = "Tower Defense/Skill/Bombard", fileName = "BombardSkill")]
    public class BombardSkill : SkillDefinition
    {
        [Tooltip("겨눌 수 있는 거리")]
        [SerializeField, Min(1f)] private float range = 40f;
        [SerializeField, Min(0.5f)] private float radius = 6f;
        [SerializeField, Min(0f)] private float damage = 120f;
        [Tooltip("범위를 보여주는 표시")]
        [SerializeField] private AreaFlash flash;

        public float Radius => radius;
        public float Damage => damage;
        public override float MarkerRadius => radius;

        public override bool TryAim(SkillContext context, out SkillTarget target, out string problem)
        {
            target = new SkillTarget { Point = context.AimGround(range) };
            problem = null;
            return true;
        }

        public override void Execute(SkillContext context, SkillTarget target)
        {
            // 처치되면 적 목록이 바뀌므로, 맞는 적을 먼저 모은다
            foreach (Enemy enemy in SkillContext.GetEnemies(target.Point, radius))
            {
                enemy.Provoke();
                enemy.Health.TakeDamage(damage);
            }
            foreach (Nest nest in context.GetNests(target.Point, radius))
            {
                nest.Health.TakeDamage(damage);
            }
            SkillContext.Flash(flash, target.Point, radius);
        }
    }
}
