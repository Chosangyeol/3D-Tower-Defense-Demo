using TowerDefense.Data;
using UnityEngine;

namespace TowerDefense.Magic
{
    /// <summary>스킬에 쓰는 키. 실제 키는 입력 설정에서 정한다.</summary>
    public enum SkillKey
    {
        Overcharge = 0,
        Repair = 1,
        Stasis = 2,
        Bombard = 3,
        Dash = 4,
        Recall = 5
    }

    /// <summary>
    /// 전투 모드에서 쓰는 지원 스킬 하나. 비용, 재사용 시간, 시전 시간을 정하고, 실제 동작은 상속해서 만든다.
    /// 판 안의 상태(남은 재사용 시간, 시전 중인지)는 PlayerSkills가 갖는다.
    /// 연구의 unlockSkills에 적힌 스킬은 그 연구를 마쳐야 쓸 수 있다. 플레이어 능력치의 스킬 목록에 넣어야 나온다.
    /// </summary>
    [GameDataCategory("스킬", "Skills", 31)]
    public abstract class SkillDefinition : GameData
    {
        [SerializeField, TextArea] private string description;
        [Tooltip("어느 키로 쓰는지")]
        [SerializeField] private SkillKey key;
        [Tooltip("쓸 때 드는 마나. 누르고 있는 스킬은 초당")]
        [SerializeField, Min(0f)] private float manaCost = 10f;
        [Tooltip("다시 쓸 수 있을 때까지의 시간(초)")]
        [SerializeField, Min(0f)] private float cooldown = 10f;
        [Tooltip("누른 뒤 효과가 나기까지의 시간(초). 0이면 바로")]
        [SerializeField, Min(0f)] private float castSeconds;
        [Tooltip("쓸 때 이동과 점프를 멈추고 공격 동작을 보인다 (겨눠 쓰는 공격·지원 스킬)")]
        [SerializeField] private bool standsStill;

        public string Description => description;
        public SkillKey Key => key;
        public float ManaCost => manaCost;
        public float Cooldown => cooldown;
        public float CastSeconds => castSeconds;
        public bool StandsStill => standsStill;

        /// <summary>키를 누르고 있는 동안 계속 작동하는지 여부.</summary>
        public virtual bool IsHeld => false;
        /// <summary>시전하는 동안 맞으면 취소되는지 여부.</summary>
        public virtual bool CancelsOnDamage => false;
        /// <summary>재사용 시간이 시전을 마친 뒤에 시작하는지 여부. 취소되면 재사용 시간이 없다.</summary>
        public virtual bool CoolsAfterCast => false;

        /// <summary>시전하는 동안 목표 지점에 보여줄 원의 반지름. 보여주지 않으면 0.</summary>
        public virtual float MarkerRadius => 0f;

        /// <summary>지금 겨눈 것에 쓸 수 있는지 확인하고 목표를 정한다. 쓸 수 없으면 이유를 돌려준다.</summary>
        public virtual bool TryAim(SkillContext context, out SkillTarget target, out string problem)
        {
            target = default;
            problem = null;
            return true;
        }

        /// <summary>효과를 낸다. 누르고 있는 스킬은 쓰지 않는다.</summary>
        public virtual void Execute(SkillContext context, SkillTarget target)
        {
        }

        /// <summary>
        /// 누르고 있는 스킬의 한 프레임. 작동했으면 true. 마나는 여기서 쓴다.
        /// </summary>
        public virtual bool Hold(SkillContext context, float deltaTime, out string problem)
        {
            problem = null;
            return false;
        }
    }
}
