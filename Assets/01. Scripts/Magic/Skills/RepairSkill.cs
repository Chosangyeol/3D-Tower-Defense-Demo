using TowerDefense.Structures;
using UnityEngine;

namespace TowerDefense.Magic
{
    /// <summary>
    /// 키를 누르고 있는 동안 바라보는 설치물의 체력을 마나만 써서 회복한다. 마나가 모자라면 남은 만큼만 회복한다.
    /// </summary>
    [CreateAssetMenu(menuName = "Tower Defense/Skill/Repair", fileName = "RepairSkill")]
    public class RepairSkill : SkillDefinition
    {
        [Tooltip("겨눌 수 있는 거리")]
        [SerializeField, Min(1f)] private float range = 10f;
        [Tooltip("초당 회복하는 최대 체력의 비율. 0.15는 15%")]
        [SerializeField, Range(0.01f, 1f)] private float healRatio = 0.15f;

        public override bool IsHeld => true;
        public float HealRatio => healRatio;

        public override bool Hold(SkillContext context, float deltaTime, out string problem)
        {
            if (!context.TryAimStructure(range, structure => structure.IsDamaged, out Structure target))
            {
                problem = "바라보는 곳에 다친 설치물이 없습니다";
                return false;
            }

            float wanted = ManaCost * deltaTime;
            float spent = Mathf.Min(wanted, context.Mana.Current);
            if (wanted > 0f && (spent <= 0f || !context.Mana.TrySpend(spent)))
            {
                problem = "마나가 모자랍니다";
                return false;
            }

            float share = wanted > 0f ? spent / wanted : 1f;
            target.Health.Heal(target.Health.Max * healRatio * deltaTime * share);
            problem = null;
            return true;
        }
    }
}
