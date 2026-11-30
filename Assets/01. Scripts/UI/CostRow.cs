using System.Collections.Generic;
using TowerDefense.Economy;
using UnityEngine.UIElements;

namespace TowerDefense.UI
{
    /// <summary>비용이나 환급처럼 자원 몇 가지를 색 표시와 함께 한 줄로 보여주는 화면 요소.</summary>
    public class CostRow : VisualElement
    {
        private readonly List<ResourceChip> chips = new List<ResourceChip>();

        public CostRow()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("costs");
        }

        /// <param name="wallet">넣으면 모자라는 자원을 눈에 띄게 한다. 환급처럼 받는 것은 비운다</param>
        /// <param name="named">자원의 이름까지 보여줄지 여부</param>
        public void Set(IReadOnlyList<ResourceAmount> amounts, ResourceWallet wallet = null, bool named = false)
        {
            int count = amounts != null ? amounts.Count : 0;
            bool same = chips.Count == count;
            for (int i = 0; same && i < count; i++) same = chips[i].Resource == amounts[i].resource;
            if (!same)
            {
                chips.Clear();
                Clear();
                for (int i = 0; i < count; i++)
                {
                    var chip = new ResourceChip(amounts[i].resource, true);
                    chips.Add(chip);
                    Add(chip);
                }
            }
            for (int i = 0; i < count; i++)
            {
                ResourceAmount item = amounts[i];
                string text = named ? $"{item.resource.DisplayName} {item.amount}" : $"{item.amount}";
                chips[i].Set(text, wallet != null && wallet.GetAmount(item.resource) < item.amount);
            }
        }
    }
}
