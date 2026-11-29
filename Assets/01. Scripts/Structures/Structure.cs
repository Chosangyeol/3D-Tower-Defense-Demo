using System.Collections.Generic;
using TowerDefense.Combat;
using TowerDefense.Economy;
using TowerDefense.Effects;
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

        /// <summary>선택했을 때 보여줄 지금 상태.</summary>
        public virtual string Describe()
        {
            return "";
        }
    }
}
