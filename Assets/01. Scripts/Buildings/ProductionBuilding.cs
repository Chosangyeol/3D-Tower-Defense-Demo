using TowerDefense.Economy;
using TowerDefense.Effects;
using TowerDefense.Saving;
using UnityEngine;

namespace TowerDefense.Buildings
{
    /// <summary>
    /// 설치된 생산 시설. 게임 시간으로 주기마다 자원을 공용 창고에 넣는다. 습격 중에도 멈추지 않는다.
    /// 마력이 닿고 일손이 있어야 생산하며, 마력·일손·식량이 모자라면 그만큼 느리게 생산한다.
    /// 주변의 노드를 세는 시설은 HarvestSystem이 정한 노드의 수만큼 생산한다.
    /// 가공 시설은 생산할 때마다 창고의 원자재를 쓰며, 남길 양보다 모자라면 생길 때까지 기다린다.
    /// </summary>
    public class ProductionBuilding : Building
    {
        private float elapsed;
        // 효과로 생긴 소수점 아래의 양은 모아서 다음에 준다
        private float remainder;

        public new ProductionBuildingDefinition Definition => base.Definition as ProductionBuildingDefinition;
        /// <summary>지금 적용되는 생산 주기(초).</summary>
        public float Interval => Modifiers.Get(Stat.FacilityInterval, Definition.Interval, Definition);
        /// <summary>지금 레벨에서 한 번에 생산하는 양.</summary>
        public float Amount => GetAmount(Level);
        /// <summary>세고 있는 주변의 노드 수. 노드를 세지 않는 시설은 0.</summary>
        public int NodeCount { get; private set; }
        /// <summary>생산할 것이 있는지 여부. 노드를 세는 시설은 하나라도 있어야 한다.</summary>
        public bool HasWork => Definition == null || !Definition.Harvests || NodeCount > 0;
        /// <summary>주기는 다 되었지만 원자재가 모자라 기다리는 가공 시설인지 여부.</summary>
        public bool IsWaiting { get; private set; }
        /// <summary>다음 생산까지 남은 시간(초).</summary>
        public float TimeUntilNext => Mathf.Max(Interval - elapsed, 0f);

        public void SetNodeCount(int count)
        {
            NodeCount = Mathf.Max(count, 0);
        }

        public override void Capture(StructureState state)
        {
            base.Capture(state);
            state.elapsed = elapsed;
            state.remainder = remainder;
        }

        public override void Restore(StructureState state, DataCatalog catalog)
        {
            base.Restore(state, catalog);
            elapsed = state.elapsed;
            remainder = state.remainder;
        }

        protected override string DescribeLevel(int value)
        {
            // 데이터에 설명을 적었으면 그대로 쓰고, 비웠으면 효과를 적용한 수치로 만든다
            return Definition.HasWrittenDescription(value)
                ? Definition.GetDescription(value)
                : Definition.DescribeProduction(GetAmount(value), Interval);
        }

        public override string Describe()
        {
            if (Definition == null) return "";

            string text = base.Describe();
            if (Definition.Harvests)
            {
                text += $"\n주변의 {Definition.Harvest.DisplayName} {NodeCount}/{Definition.HarvestLimit}곳";
            }
            if (!HasWork) return $"{text} · 생산할 것이 없음";
            if (IsWaiting && Speed > 0f) return $"{text}\n원자재를 기다리는 중{DescribeReserves()}";

            string next = Speed > 0f ? $"다음 생산까지 {Mathf.CeilToInt(TimeUntilNext / Speed)}초" : "생산 멈춤";
            return $"{text}\n{next}";
        }

        // "(남길 양: 목재 100)". 남길 양이 없으면 빈 글자
        private string DescribeReserves()
        {
            string reserves = "";
            foreach (ResourceAmount item in Definition.Ingredients)
            {
                int reserve = Wallet.GetReserve(item.resource);
                if (reserve <= 0) continue;

                reserves += $"{(reserves.Length > 0 ? ", " : "")}{item.resource.DisplayName} {reserve}";
            }
            return reserves.Length > 0 ? $" (남길 양: {reserves})" : "";
        }

        private float GetAmount(int value)
        {
            float amount = Definition.GetAmount(value) * (Definition.Harvests ? NodeCount : 1);
            return Modifiers.Get(Stat.FacilityAmount, amount, Definition);
        }

        // 설치 전 미리보기는 컴포넌트가 꺼져 있어 생산하지 않는다
        private void Update()
        {
            if (Definition == null || Time.deltaTime <= 0f || !HasWork || Speed <= 0f) return;

            elapsed += Time.deltaTime * Speed;
            float interval = Interval;
            IsWaiting = false;
            // 넘친 시간은 다음 주기에 이어서, 배속이나 프레임 속도에 생산량이 달라지지 않게 한다
            while (elapsed >= interval)
            {
                if (Definition.Processes && !Wallet.TrySpendAboveReserve(Definition.Ingredients))
                {
                    // 기다린 시간은 쌓지 않고, 원자재가 생기면 바로 생산한다
                    elapsed = interval;
                    IsWaiting = true;
                    return;
                }
                elapsed -= interval;
                Produce();
            }
        }

        private void Produce()
        {
            remainder += Amount;
            // 0.0001은 실수 계산 오차로 1이 모자라는 것을 막는다
            int whole = Mathf.FloorToInt(remainder + 0.0001f);
            if (whole <= 0) return;

            remainder -= whole;
            Wallet.Add(Definition.Resource, whole);
        }
    }
}
