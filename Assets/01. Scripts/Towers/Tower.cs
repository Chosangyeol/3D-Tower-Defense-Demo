using System.Collections.Generic;
using TowerDefense.Enemies;
using TowerDefense.Saving;
using TowerDefense.Structures;
using UnityEngine;

namespace TowerDefense.Towers
{
    /// <summary>
    /// 설치된 타워. 사거리 안에서 보이고 공격할 수 있는(지상·공중) 앞선 적을 골라 타워 데이터의 공격 방식으로 공격한다.
    /// 배치·전투 모드와 관계없이 동작한다. 적의 능력으로 잠시 멈출 수 있고, 플레이어의 과충전으로 잠시 빨라진다.
    /// 마력이 닿아야 작동하며, 모자라면 그만큼 느리게 쏜다.
    /// </summary>
    public class Tower : Structure
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly Color DisabledColor = new Color(0.25f, 0.3f, 0.6f);
        private static readonly Color OverchargedColor = new Color(1f, 0.65f, 0.2f);
        private static readonly List<Tower> active = new List<Tower>();

        [SerializeField] private Transform turret;
        [SerializeField] private Transform muzzle;

        private readonly List<Enemy> targets = new List<Enemy>();

        private float cooldown;
        private float disabledRemaining;
        private float overchargeRemaining;
        // 과충전하는 동안 늘어나는 공격 속도의 비율
        private float overchargeBonus;

        /// <summary>씬에 설치된 타워 목록. 배치 미리보기는 포함하지 않는다.</summary>
        public static IReadOnlyList<Tower> Active => active;

        public bool IsDisabled => disabledRemaining > 0f;
        public bool IsOvercharged => overchargeRemaining > 0f;

        public new TowerDefinition Definition => base.Definition as TowerDefinition;
        public Enemy Target { get; private set; }

        /// <summary>이번 판의 효과를 적용한 지금의 공격 수치.</summary>
        public TowerStats Stats => TowerStats.From(Definition, Modifiers);
        public override float Range => Definition != null ? Stats.Range : 0f;
        /// <summary>탄이 나가는 위치.</summary>
        public Vector3 MuzzlePosition => muzzle != null ? muzzle.position : transform.position;

        /// <summary>지금의 공격 수치. 쓰지 않는 항목은 적지 않는다.</summary>
        public override string Describe()
        {
            if (Definition == null) return "";

            TowerStats stats = Stats;
            string targetKind = stats.TargetsGround && stats.TargetsAir ? "지상·공중" : stats.TargetsAir ? "공중" : "지상";
            string text = $"대상 {targetKind} · 사거리 {stats.Range:0.##} · 공격 간격 {stats.FireInterval:0.##}초";
            if (stats.Damage > 0f) text += $" · 공격력 {stats.Damage:0.##}";
            if (stats.ExtraTargets > 0) text += $" · 추가 대상 {stats.ExtraTargets}";
            if (stats.SplashRadius > 0f) text += $" · 폭발 반경 {stats.SplashRadius:0.##}";
            if (stats.ChainJumps > 0)
            {
                text += $" · 연쇄 {stats.ChainJumps}번 (거리 {stats.ChainRange:0.##}, 매번 −{stats.ChainFalloff * 100f:0.#}%)";
            }
            if (stats.SlowRatio > 0f && stats.SlowSeconds > 0f)
            {
                text += $" · 감속 {stats.SlowRatio * 100f:0.#}% {stats.SlowSeconds:0.##}초";
                if (stats.SlowedDamageTaken > 0f) text += $" · 받는 피해 +{stats.SlowedDamageTaken * 100f:0.#}%";
            }
            if (IsDisabled) text += " · 정지됨";
            if (IsOvercharged) text += $" · 과충전 {Mathf.CeilToInt(overchargeRemaining)}초";
            return text;
        }

        /// <summary>정해진 시간 동안 공격을 멈춘다. 이미 멈춰 있으면 더 긴 쪽을 따른다.</summary>
        public void Disable(float seconds)
        {
            if (seconds <= 0f) return;

            disabledRemaining = Mathf.Max(disabledRemaining, seconds);
            Target = null;
            Tint();
        }

        /// <summary>
        /// 멈춤을 풀고 정해진 시간 동안 공격 속도를 올린다. 겹치면 쌓이지 않고 긴 시간과 큰 비율을 따른다.
        /// </summary>
        /// <param name="bonus">늘어나는 비율. 0.8은 +80%</param>
        public void Overcharge(float seconds, float bonus)
        {
            if (seconds <= 0f) return;

            overchargeBonus = Mathf.Max(IsOvercharged ? overchargeBonus : 0f, bonus);
            overchargeRemaining = Mathf.Max(overchargeRemaining, seconds);
            disabledRemaining = 0f;
            Tint();
        }

        public override void Capture(StructureState state)
        {
            base.Capture(state);
            state.cooldown = cooldown;
            state.disabled = disabledRemaining;
            state.overcharge = overchargeRemaining;
            state.overchargeBonus = overchargeBonus;
        }

        public override void Restore(StructureState state, DataCatalog catalog)
        {
            base.Restore(state, catalog);
            cooldown = state.cooldown;
            disabledRemaining = state.disabled;
            overchargeRemaining = state.overcharge;
            overchargeBonus = state.overchargeBonus;
            Tint();
        }

        private void OnEnable()
        {
            active.Add(this);
        }

        private void OnDisable()
        {
            active.Remove(this);
        }

        // 멈춘 타워는 파랗게 어둡게, 과충전한 타워는 주황색으로 보여준다. 머티리얼 에셋은 바꾸지 않는다
        private void Tint()
        {
            MaterialPropertyBlock block = null;
            if (IsDisabled || IsOvercharged)
            {
                block = new MaterialPropertyBlock();
                block.SetColor(BaseColorId, IsDisabled ? DisabledColor : OverchargedColor);
            }
            foreach (Renderer part in GetComponentsInChildren<Renderer>())
            {
                part.SetPropertyBlock(block);
            }
        }

        private void Update()
        {
            if (Definition == null || Time.deltaTime <= 0f) return;

            // 과충전의 시간은 멈춰 있어도 흐른다. 끝나는 프레임까지는 빨라진 몫을 남은 시간만큼만 준다
            float boost = 0f;
            if (IsOvercharged)
            {
                boost = overchargeBonus * Mathf.Min(overchargeRemaining / Time.deltaTime, 1f);
                overchargeRemaining = Mathf.Max(overchargeRemaining - Time.deltaTime, 0f);
                if (!IsOvercharged) Tint();
            }

            if (IsDisabled)
            {
                disabledRemaining -= Time.deltaTime;
                if (IsDisabled) return;

                disabledRemaining = 0f;
                Tint();
            }

            if (!IsPowered)
            {
                Target = null;
                return;
            }

            // 마력이 모자라면 그 비율만큼 시간이 느리게 흐른 것처럼 공격한다
            float step = Time.deltaTime * PowerRatio * (1f + boost);
            cooldown -= step;
            TowerAttack attack = Definition.Attack;
            if (attack == null) return;

            TowerStats stats = Stats;
            FindTargets(stats.Range, attack.GetTargetCount(stats));
            Target = targets.Count > 0 ? targets[0] : null;
            if (Target == null)
            {
                // 기다리는 동안 지난 시간은 쌓아 두지 않는다
                cooldown = Mathf.Max(cooldown, 0f);
                return;
            }

            if (attack.AimsTurret) Aim(Target.AimPosition);
            if (cooldown > 0f) return;

            attack.Fire(this, targets, stats);
            // 프레임 때문에 늦게 쏜 만큼은 다음 간격에서 뺀다. 배속이나 프레임 속도가 달라도 발사 횟수가 같다
            cooldown = Mathf.Max(cooldown, -step) + stats.FireInterval;
        }

        // 사거리 안의 적을 앞선 순서로 최대 수만큼 고른다
        private void FindTargets(float range, int maxCount)
        {
            targets.Clear();
            float rangeSquared = range * range;

            foreach (Enemy enemy in Enemy.Active)
            {
                if (!enemy.IsAlive || !enemy.IsRevealed
                    || !(enemy.IsFlying ? Definition.TargetsAir : Definition.TargetsGround)) continue;

                // 사거리 원과 같게 수평 거리만 본다
                Vector3 offset = enemy.transform.position - transform.position;
                offset.y = 0f;
                if (offset.sqrMagnitude > rangeSquared) continue;

                int index = 0;
                while (index < targets.Count && targets[index].RemainingDistance <= enemy.RemainingDistance) index++;
                if (index >= maxCount) continue;

                targets.Insert(index, enemy);
                if (targets.Count > maxCount) targets.RemoveAt(maxCount);
            }
        }

        private void Aim(Vector3 position)
        {
            if (turret == null) return;

            Vector3 direction = position - turret.position;
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.0001f) turret.rotation = Quaternion.LookRotation(direction);
        }
    }
}
