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
    /// </summary>
    public abstract class Structure : MonoBehaviour
    {
        public StructureDefinition Definition { get; private set; }
        public Vector2Int Cell { get; private set; }
        /// <summary>설치와 레벨업에 낸 비용. 환급은 이 값을 기준으로 한다.</summary>
        public IReadOnlyList<ResourceAmount> PaidCost { get; private set; }
        /// <summary>레벨이 없는 설치물은 항상 1.</summary>
        public virtual int Level => 1;
        /// <summary>설치한 것의 체력. 설치 전 미리보기에는 없다.</summary>
        public Health Health { get; private set; }
        public bool IsDamaged => Health != null && Health.Current < Health.Max;
        /// <summary>선택했을 때 보여줄 범위 반경. 범위가 없으면 0.</summary>
        public virtual float Range => 0f;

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
            if (!TryGetComponent(out Health health)) health = gameObject.AddComponent<Health>();
            health.Initialize(definition.MaxHealth);
            Health = health;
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
