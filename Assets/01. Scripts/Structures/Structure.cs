using System.Collections.Generic;
using TowerDefense.Combat;
using TowerDefense.Economy;
using TowerDefense.Effects;
using TowerDefense.Saving;
using UnityEngine;

namespace TowerDefense.Structures
{
    /// <summary>
    /// 그리드 칸에 설치된 것(타워, 건물). 선택하면 이름과 상태를 보여주고 수리하거나 제거할 수 있다.
    /// 체력이 0이 되면 StructureBuilder가 치운다.
    /// 벽 위의 타워처럼 다른 설치물 위에 올라간 것은 그리드 칸을 차지하지 않고, 받치는 것이 사라지면 함께 사라진다.
    /// </summary>
    public abstract class Structure : MonoBehaviour
    {
        public StructureDefinition Definition { get; private set; }
        public Vector2Int Cell { get; private set; }
        /// <summary>설치한 시각 (게임 시간).</summary>
        public float PlacedTime { get; private set; }
        /// <summary>설치와 레벨업에 낸 비용. 환급은 이 값을 기준으로 한다.</summary>
        public IReadOnlyList<ResourceAmount> PaidCost { get; private set; }
        /// <summary>레벨이 없는 설치물은 항상 1.</summary>
        public virtual int Level => 1;
        /// <summary>설치한 것의 체력. 설치 전 미리보기에는 없다.</summary>
        public Health Health { get; private set; }
        public bool IsDamaged => Health != null && Health.Current < Health.Max;
        /// <summary>선택했을 때 보여줄 범위 반경. 범위가 없으면 0.</summary>
        public virtual float Range => 0f;
        /// <summary>받치고 있는 설치물. 땅에 놓았으면 null.</summary>
        public Structure Support { get; private set; }
        /// <summary>위에 올라간 설치물. 없으면 null.</summary>
        public Structure Rider { get; private set; }
        /// <summary>지금 레벨에서 쓰는 마력.</summary>
        public int PowerUse => Definition != null ? Definition.GetPowerUse(Level) : 0;
        /// <summary>
        /// 작동하는 속도. 마력이 필요 없거나 넉넉하면 1, 모자라면 그 비율, 마력이 닿지 않으면 0. 공급망(PowerGrid)이 정한다.
        /// </summary>
        public float PowerRatio { get; private set; } = 1f;
        public bool IsPowered => PowerRatio > 0f;
        /// <summary>마력 공급원으로서 연결되어 있는지 여부. 공급원이 아니면 false.</summary>
        public bool IsConnectedSource { get; private set; }
        /// <summary>필요한 일손.</summary>
        public int Workers => Definition != null ? Definition.Workers : 0;
        /// <summary>지금 일하는 주민. 일손이 필요한 것에만 정해진다.</summary>
        public int AssignedWorkers { get; private set; }
        /// <summary>일손과 식량에 따른 속도. 일손이 필요 없으면 1. 주민 관리(PopulationSystem)가 정한다.</summary>
        public float WorkRatio { get; private set; } = 1f;
        /// <summary>플레이어가 꺼 두었는지 여부.</summary>
        public bool IsSwitchedOff { get; private set; }
        /// <summary>마력, 일손, 식량을 모두 반영한 작동 속도.</summary>
        public float Speed => PowerRatio * WorkRatio;
        /// <summary>올라간 높이를 뺀, 설치한 칸의 바닥 위치.</summary>
        public Vector3 GroundPosition => Support != null ? Support.transform.position : transform.position;

        protected RunModifiers Modifiers { get; private set; }
        protected ResourceWallet Wallet { get; private set; }

        public void Initialize(StructureDefinition definition, Vector2Int cell, RunModifiers modifiers,
            ResourceWallet wallet, IReadOnlyList<ResourceAmount> paidCost)
        {
            Definition = definition;
            Cell = cell;
            Modifiers = modifiers;
            Wallet = wallet;
            PaidCost = paidCost;
            PlacedTime = Time.time;
            if (!TryGetComponent(out Health health)) health = gameObject.AddComponent<Health>();
            health.Initialize(definition.MaxHealth);
            Health = health;
        }

        public void SetPower(float ratio, bool connectedSource)
        {
            PowerRatio = ratio;
            IsConnectedSource = connectedSource;
        }

        public void SetStaff(int count, float workRatio)
        {
            AssignedWorkers = count;
            WorkRatio = workRatio;
        }

        public void SetSwitchedOff(bool off)
        {
            IsSwitchedOff = off;
        }

        /// <summary>선택했을 때 보여줄 일손 상태. 일손이 필요 없으면 빈 글자.</summary>
        public string DescribeWork()
        {
            if (Workers <= 0) return "";
            if (IsSwitchedOff) return "꺼 둠";

            string text = $"일손 {AssignedWorkers}/{Workers}";
            // 들어간 인원의 몫보다 느리면 식량이 모자란 것이다
            return WorkRatio + 0.001f < (float)AssignedWorkers / Workers ? text + " · 식량 부족" : text;
        }

        /// <summary>선택했을 때 보여줄 마력 상태. 마력과 관계없으면 빈 글자.</summary>
        public string DescribePower()
        {
            if (Definition == null) return "";

            int supply = Definition.GetPowerSupply(Level);
            if (supply > 0)
            {
                string state = IsConnectedSource ? "연결됨" : "연결 안 됨 (마력이 닿는 곳에 이어야 함)";
                return $"마력 공급 {supply} · 범위 {Definition.GetPowerRange(Level)}칸 · {state}";
            }
            if (PowerUse <= 0) return "";

            string power = $"마력 소비 {PowerUse}";
            if (!IsPowered) return power + " · 마력이 닿지 않아 멈춤";

            return PowerRatio < 1f ? $"{power} · 공급 부족 ({Mathf.FloorToInt(PowerRatio * 100f)}% 속도)" : power;
        }

        /// <summary>위에 올린다. 올려도 되는지는 부르는 쪽(StructureBuilder)이 확인한다.</summary>
        public void Carry(Structure rider)
        {
            Rider = rider;
            rider.Support = this;
        }

        /// <summary>받치는 설치물에서 내려온 것으로 한다. 치우기 직전에 쓴다.</summary>
        public void Dismount()
        {
            if (Support != null) Support.Rider = null;
            Support = null;
        }

        /// <summary>레벨업처럼 설치한 뒤에 더 낸 비용을 합친다.</summary>
        public void AddPaidCost(IReadOnlyList<ResourceAmount> amounts)
        {
            var total = new List<ResourceAmount>(PaidCost);
            foreach (ResourceAmount added in amounts)
            {
                int index = total.FindIndex(item => item.resource == added.resource);
                if (index < 0) total.Add(added);
                else total[index] = new ResourceAmount(added.resource, total[index].amount + added.amount);
            }
            PaidCost = total;
        }

        /// <summary>저장할 상태를 적는다. 종류마다의 상태는 덧붙인다.</summary>
        public virtual void Capture(StructureState state)
        {
            state.definition = Definition.name;
            state.cell = Cell;
            state.level = Level;
            state.health = Health.Current;
            state.paid = DataCatalog.FromAmounts(PaidCost);
            state.switchedOff = IsSwitchedOff;
            state.age = Time.time - PlacedTime;
        }

        /// <summary>새로 놓은 뒤 저장한 상태로 맞춘다.</summary>
        public virtual void Restore(StructureState state, DataCatalog catalog)
        {
            PlacedTime = Time.time - state.age;
            IsSwitchedOff = state.switchedOff;
            Health.Restore(state.health);
        }

        /// <summary>선택했을 때 보여줄 지금 상태.</summary>
        public virtual string Describe()
        {
            return "";
        }
    }
}
