using System;
using System.Collections.Generic;
using TowerDefense.Effects;
using TowerDefense.Game;
using TowerDefense.Saving;
using UnityEngine;

namespace TowerDefense.Economy
{
    /// <summary>
    /// 공용 창고. 보유한 자원을 관리한다. 시작 자원은 맵 데이터를 따른다.
    /// </summary>
    [DefaultExecutionOrder(-120)]
    public class ResourceWallet : MonoBehaviour
    {
        [SerializeField] private GameSetup setup;
        [SerializeField] private RunModifiers modifiers;

        private readonly Dictionary<ResourceDefinition, int> amounts = new Dictionary<ResourceDefinition, int>();
        private readonly List<ResourceDefinition> kinds = new List<ResourceDefinition>();
        private readonly Dictionary<ResourceDefinition, int> reserves = new Dictionary<ResourceDefinition, int>();

        /// <summary>보유량이 바뀔 때 호출된다.</summary>
        public event Action Changed;

        /// <summary>
        /// 새로 얻은 자원(생산, 보상)이 들어올 때. (자원, 양) 시작 자원과 돌려받은 자원은 알리지 않는다.
        /// </summary>
        public event Action<ResourceDefinition, int> Gained;

        /// <summary>화면에 보여줄 자원 목록. 시작 자원에 적은 순서를 따른다.</summary>
        public IReadOnlyList<ResourceDefinition> Kinds => kinds;

        private void Awake()
        {
            foreach (ResourceAmount start in modifiers.Scale(setup.Map.StartResources, Stat.StartResources))
            {
                Store(start.resource, start.amount);
            }
            foreach (ResourceAmount reserve in setup.Map.ProcessingReserves)
            {
                SetReserve(reserve.resource, reserve.amount);
            }
        }

        public int GetAmount(ResourceDefinition resource)
        {
            return resource != null && amounts.TryGetValue(resource, out int amount) ? amount : 0;
        }

        /// <summary>새로 얻은 자원을 넣는다.</summary>
        public void Add(ResourceDefinition resource, int amount)
        {
            if (!Store(resource, amount)) return;

            if (amount > 0) Gained?.Invoke(resource, amount);
        }

        public void Add(IReadOnlyList<ResourceAmount> rewards)
        {
            foreach (ResourceAmount reward in rewards)
            {
                Add(reward.resource, reward.amount);
            }
        }

        /// <summary>썼던 자원을 돌려받는다. 새로 얻은 것으로 세지 않는다.</summary>
        public void Refund(IReadOnlyList<ResourceAmount> amounts)
        {
            foreach (ResourceAmount item in amounts)
            {
                Store(item.resource, item.amount);
            }
        }

        private bool Store(ResourceDefinition resource, int amount)
        {
            if (resource == null || amount < 0) return false;

            if (!amounts.ContainsKey(resource)) kinds.Add(resource);
            amounts[resource] = GetAmount(resource) + amount;
            Changed?.Invoke();
            return true;
        }

        public void Capture(WalletState state)
        {
            foreach (ResourceDefinition kind in kinds)
            {
                state.stock.Add(new Amount { resource = kind.name, amount = GetAmount(kind) });
            }
            foreach (KeyValuePair<ResourceDefinition, int> reserve in reserves)
            {
                state.reserves.Add(new Amount { resource = reserve.Key.name, amount = reserve.Value });
            }
        }

        /// <summary>창고를 저장한 내용으로 바꾼다. 새로 얻은 것으로 세지 않는다.</summary>
        public void Restore(WalletState state, DataCatalog catalog)
        {
            amounts.Clear();
            kinds.Clear();
            foreach (ResourceAmount item in catalog.ToAmounts(state.stock)) Store(item.resource, item.amount);
            foreach (ResourceAmount item in catalog.ToAmounts(state.reserves)) SetReserve(item.resource, item.amount);
            Changed?.Invoke();
        }

        public bool CanAfford(IReadOnlyList<ResourceAmount> cost)
        {
            foreach (KeyValuePair<ResourceDefinition, int> total in Sum(cost))
            {
                if (GetAmount(total.Key) < total.Value) return false;
            }
            return true;
        }

        /// <summary>가공에 쓰지 않고 창고에 남겨 두는 양. 정하지 않은 자원은 0.</summary>
        public int GetReserve(ResourceDefinition resource)
        {
            return resource != null && reserves.TryGetValue(resource, out int amount) ? amount : 0;
        }

        public void SetReserve(ResourceDefinition resource, int amount)
        {
            if (resource == null) return;

            reserves[resource] = Mathf.Max(amount, 0);
        }

        /// <summary>모든 자원이 쓰고 나서도 남길 양 이상일 때만 소모한다. 가공 시설이 쓴다.</summary>
        public bool TrySpendAboveReserve(IReadOnlyList<ResourceAmount> cost)
        {
            foreach (KeyValuePair<ResourceDefinition, int> total in Sum(cost))
            {
                if (GetAmount(total.Key) - total.Value < GetReserve(total.Key)) return false;
            }
            return TrySpend(cost);
        }

        /// <summary>모든 자원이 충분할 때만 소모한다.</summary>
        public bool TrySpend(IReadOnlyList<ResourceAmount> cost)
        {
            if (!CanAfford(cost)) return false;

            foreach (KeyValuePair<ResourceDefinition, int> total in Sum(cost))
            {
                amounts[total.Key] = GetAmount(total.Key) - total.Value;
            }
            Changed?.Invoke();
            return true;
        }

        // 같은 자원이 여러 번 적혀 있어도 합쳐서 계산한다
        private static Dictionary<ResourceDefinition, int> Sum(IReadOnlyList<ResourceAmount> cost)
        {
            var totals = new Dictionary<ResourceDefinition, int>();
            foreach (ResourceAmount item in cost)
            {
                if (item.resource == null || item.amount <= 0) continue;

                totals.TryGetValue(item.resource, out int current);
                totals[item.resource] = current + item.amount;
            }
            return totals;
        }
    }
}
