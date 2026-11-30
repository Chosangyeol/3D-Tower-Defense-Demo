using TowerDefense.Combat;
using TowerDefense.Enemies;
using UnityEngine;

namespace TowerDefense.Magic
{
    /// <summary>겨눈 곳 둘레의 적을 잠시 멈춘다. 보스는 멈추지 않고 느려진다.</summary>
    [CreateAssetMenu(menuName = "Tower Defense/Skill/Stasis", fileName = "StasisSkill")]
    public class StasisSkill : SkillDefinition
    {
        [Tooltip("겨눌 수 있는 거리")]
        [SerializeField, Min(1f)] private float range = 40f;
        [SerializeField, Min(0.5f)] private float radius = 5f;
        [SerializeField, Min(0.1f)] private float duration = 3f;
        [Tooltip("보스의 이동 속도가 줄어드는 비율")]
        [SerializeField, Range(0f, 0.9f)] private float bossSlow = 0.5f;
        [Tooltip("범위를 보여주는 표시")]
        [SerializeField] private AreaFlash flash;

        public float Radius => radius;
        public float Duration => duration;

        public override bool TryAim(SkillContext context, out SkillTarget target, out string problem)
        {
            target = new SkillTarget { Point = context.AimGround(range) };
            problem = null;
            return true;
        }

        public override void Execute(SkillContext context, SkillTarget target)
        {
            foreach (Enemy enemy in SkillContext.GetEnemies(target.Point, radius))
            {
                enemy.Provoke();
                if (enemy.Definition.IsBoss) enemy.ApplySlow(bossSlow, duration);
                else enemy.Freeze(duration);
            }
            SkillContext.Flash(flash, target.Point, radius);
        }
    }
}
