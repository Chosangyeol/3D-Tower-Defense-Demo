using UnityEngine;

namespace TowerDefense.Magic
{
    /// <summary>시전을 마치면 기지 곁으로 돌아온다. 시전하는 동안 맞으면 취소된다.</summary>
    [CreateAssetMenu(menuName = "Tower Defense/Skill/Recall", fileName = "RecallSkill")]
    public class RecallSkill : SkillDefinition
    {
        public override bool CancelsOnDamage => true;
        public override bool CoolsAfterCast => true;

        public override void Execute(SkillContext context, SkillTarget target)
        {
            context.Starter.MovePlayerToBase();
        }
    }
}
