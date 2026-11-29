using TowerDefense.Towers;
using UnityEngine;

namespace TowerDefense.Magic
{
    /// <summary>바라보는 타워를 잠시 빠르게 쏘게 하고, 적의 능력으로 멈춘 것을 푼다.</summary>
    [CreateAssetMenu(menuName = "Tower Defense/Skill/Overcharge", fileName = "OverchargeSkill")]
    public class OverchargeSkill : SkillDefinition
    {
        [Tooltip("겨눌 수 있는 거리")]
        [SerializeField, Min(1f)] private float range = 30f;
        [SerializeField, Min(0.1f)] private float duration = 8f;
        [Tooltip("공격 속도가 늘어나는 비율. 0.8은 +80%")]
        [SerializeField, Min(0f)] private float speedBonus = 0.8f;

        public float Duration => duration;
        public float SpeedBonus => speedBonus;

        public override bool TryAim(SkillContext context, out SkillTarget target, out string problem)
        {
            target = default;
            bool found = context.TryAimStructure(range, structure => structure is Tower, out target.Structure);
            problem = found ? null : "바라보는 타워가 없습니다";
            return found;
        }

        public override void Execute(SkillContext context, SkillTarget target)
        {
            if (target.Structure is Tower tower && tower != null) tower.Overcharge(duration, speedBonus);
        }
    }
}
