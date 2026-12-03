using System.Collections.Generic;
using TowerDefense.Base;
using TowerDefense.Controls;
using TowerDefense.Game;
using TowerDefense.Grid;
using TowerDefense.Nests;
using TowerDefense.Placement;
using TowerDefense.Player;
using TowerDefense.Saving;
using TowerDefense.Structures;
using TowerDefense.Upgrades;
using UnityEngine;

namespace TowerDefense.Magic
{
    /// <summary>
    /// 전투 모드에서 연구로 해금한 지원 스킬을 쓴다. 재사용 시간과 시전 중인 스킬을 관리한다.
    /// 한 번에 하나만 시전하며, 시전은 배치 모드로 바꿔도 이어지고 쓰러지면 취소된다. 시간은 게임 시간이다.
    /// </summary>
    [RequireComponent(typeof(PlayerMana), typeof(PlayerLife))]
    public class PlayerSkills : MonoBehaviour
    {
        // 쓰지 못한 이유를 화면에 보여주는 시간
        private const float NoticeSeconds = 2f;

        [SerializeField] private GameInput input;
        [SerializeField] private GameModeController modeController;
        [SerializeField] private GameSetup setup;
        [SerializeField] private ResearchState research;
        [SerializeField] private PlayerView view;
        [SerializeField] private BuildGrid grid;
        [SerializeField] private StructureRegistry registry;
        [SerializeField] private BaseStarter starter;
        [SerializeField] private NestSystem nests;
        [Tooltip("시전하는 동안 목표 지점에 그리는 원")]
        [SerializeField] private RangeIndicator marker;

        private readonly Dictionary<SkillDefinition, float> cooldowns = new Dictionary<SkillDefinition, float>();
        private PlayerMana mana;
        private PlayerLife life;
        private FirstPersonController movement;
        private PlayerSpellCaster caster;
        private SkillContext context;
        private SkillTarget castTarget;
        private float castElapsed;
        private string notice;
        private float noticeUntil;

        /// <summary>플레이어의 스킬 목록. 잠긴 것도 들어 있다.</summary>
        private PlayerStatsDefinition Stats => setup.Content.Player;
        public IReadOnlyList<SkillDefinition> Skills => Stats.Skills;

        /// <summary>시전 중인 스킬. 없으면 null.</summary>
        public SkillDefinition Casting { get; private set; }
        /// <summary>시전의 진행도 (0~1).</summary>
        public float CastProgress => Casting != null ? Mathf.Clamp01(castElapsed / Casting.CastSeconds) : 0f;
        /// <summary>누르고 있는 스킬이 지금 작동 중이면 그 스킬.</summary>
        public SkillDefinition Holding { get; private set; }
        /// <summary>방금 쓰지 못한 이유. 보여줄 것이 없으면 null.</summary>
        public string Notice => Time.unscaledTime < noticeUntil ? notice : null;

        public bool IsUnlocked(SkillDefinition skill)
        {
            return research.IsUnlocked(skill);
        }

        /// <summary>다시 쓸 수 있을 때까지 남은 시간(초).</summary>
        public float GetCooldown(SkillDefinition skill)
        {
            return skill != null && cooldowns.TryGetValue(skill, out float left) ? left : 0f;
        }

        /// <summary>지금 겨눈 곳에 스킬을 쓴다. 누르고 있는 스킬은 여기서 쓰지 않는다.</summary>
        public bool TryUse(SkillDefinition skill)
        {
            if (skill == null || skill.IsHeld || !CanAct(skill)) return false;
            if (GetCooldown(skill) > 0f) return Fail($"{skill.DisplayName}: 아직 쓸 수 없습니다");
            if (mana.Current < skill.ManaCost) return Fail("마나가 모자랍니다");
            if (!skill.TryAim(context, out SkillTarget target, out string problem)) return Fail(problem);
            if (!mana.TrySpend(skill.ManaCost)) return Fail("마나가 모자랍니다");

            // 공격 동작은 기본 마법과 같은 빠르기로 보여준다. 스킬의 효과는 동작을 기다리지 않는다
            if (skill.StandsStill) movement.StandToAttack(caster.Stats.CastDelay, caster.Stats.CastInterval);
            if (skill.CastSeconds <= 0f)
            {
                skill.Execute(context, target);
                StartCooldown(skill);
                return true;
            }

            Casting = skill;
            castTarget = target;
            castElapsed = 0f;
            if (!skill.CoolsAfterCast) StartCooldown(skill);
            if (marker != null && skill.MarkerRadius > 0f) marker.Show(target.Point, skill.MarkerRadius);
            return true;
        }

        /// <summary>
        /// 남은 재사용 시간을 적는다. 시전 중인 스킬은 저장하지 않으므로, 시전 뒤에 재사용 시간이 시작하는 스킬도
        /// 쓴 것으로 적는다.
        /// </summary>
        public void Capture(List<NamedValue> values)
        {
            foreach (SkillDefinition skill in Skills)
            {
                if (skill == null) continue;

                float left = Casting == skill && skill.CoolsAfterCast ? skill.Cooldown : GetCooldown(skill);
                if (left > 0f) values.Add(new NamedValue { name = skill.name, value = left });
            }
        }

        public void Restore(IEnumerable<NamedValue> values, DataCatalog catalog)
        {
            cooldowns.Clear();
            foreach (NamedValue value in values)
            {
                SkillDefinition skill = catalog.Find<SkillDefinition>(value.name);
                if (skill != null) cooldowns[skill] = value.value;
            }
        }

        private void Awake()
        {
            mana = GetComponent<PlayerMana>();
            life = GetComponent<PlayerLife>();
            movement = GetComponent<FirstPersonController>();
            caster = GetComponent<PlayerSpellCaster>();
            context = new SkillContext(transform, view, GetComponent<CharacterController>(), mana, grid, registry,
                starter, nests);
        }

        private void OnEnable()
        {
            life.Damaged += OnDamaged;
            life.Died += OnDied;
        }

        private void OnDisable()
        {
            life.Damaged -= OnDamaged;
            life.Died -= OnDied;
            StopCasting();
            Holding = null;
        }

        private void Update()
        {
            float deltaTime = Time.deltaTime;
            if (deltaTime <= 0f) return;

            Cool(deltaTime);
            Cast(deltaTime);
            Holding = null;
            // 커서가 풀린 상태의 클릭(창 선택 등)은 스킬로 보지 않는다
            if (modeController.CurrentMode != GameMode.Combat || Cursor.lockState != CursorLockMode.Locked) return;

            foreach (SkillDefinition skill in Skills)
            {
                if (skill == null) continue;

                var action = input.Skill(skill.Key);
                if (skill.IsHeld)
                {
                    if (action.IsPressed()) Hold(skill, deltaTime, action.WasPressedThisFrame());
                }
                else if (action.WasPressedThisFrame())
                {
                    TryUse(skill);
                }
            }
        }

        // 쓰러지지 않았고, 해금했고, 다른 것을 시전하고 있지 않아야 한다
        private bool CanAct(SkillDefinition skill)
        {
            if (life.IsDead) return false;
            if (!IsUnlocked(skill)) return Fail($"{skill.DisplayName}: 연구에서 해금해야 합니다");

            return Casting == null || Fail("시전하는 중입니다");
        }

        private void Hold(SkillDefinition skill, float deltaTime, bool justPressed)
        {
            // 누르고 있는 동안에는 잠겨 있다는 안내를 되풀이하지 않는다
            if (!justPressed && (life.IsDead || !IsUnlocked(skill) || Casting != null)) return;
            if (!CanAct(skill)) return;

            if (skill.Hold(context, deltaTime, out string problem)) Holding = skill;
            else Fail(problem);
        }

        private void Cool(float deltaTime)
        {
            foreach (SkillDefinition skill in Skills)
            {
                if (skill != null && cooldowns.TryGetValue(skill, out float left) && left > 0f)
                {
                    cooldowns[skill] = Mathf.Max(left - deltaTime, 0f);
                }
            }
        }

        private void Cast(float deltaTime)
        {
            if (Casting == null) return;

            castElapsed += deltaTime;
            if (castElapsed < Casting.CastSeconds) return;

            SkillDefinition done = Casting;
            SkillTarget target = castTarget;
            StopCasting();
            done.Execute(context, target);
            if (done.CoolsAfterCast) StartCooldown(done);
        }

        private void StartCooldown(SkillDefinition skill)
        {
            cooldowns[skill] = skill.Cooldown;
        }

        private void StopCasting()
        {
            Casting = null;
            castElapsed = 0f;
            if (marker != null) marker.Hide();
        }

        private void OnDamaged()
        {
            if (Casting == null || !Casting.CancelsOnDamage) return;

            Fail($"{Casting.DisplayName}이(가) 취소되었습니다");
            StopCasting();
        }

        private void OnDied()
        {
            StopCasting();
            Holding = null;
        }

        private bool Fail(string reason)
        {
            notice = reason;
            noticeUntil = Time.unscaledTime + NoticeSeconds;
            return false;
        }
    }
}
