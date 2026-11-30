using System;
using System.Collections.Generic;
using TowerDefense.Economy;
using UnityEngine.UIElements;

namespace TowerDefense.UI
{
    /// <summary>글자와 비용을 함께 보여주는 버튼. 지금 할 수 없는 일은 흐리게 보여준다.</summary>
    public class CostButton : Button
    {
        private readonly Label label;
        private readonly CostRow costs;

        public CostButton(Action clicked) : base(clicked)
        {
            // 키보드로는 누를 수 없게 한다. Space 같은 단축키가 버튼을 누르지 않아야 한다
            focusable = false;
            AddToClassList("td-button");
            AddToClassList("cost-button");
            label = new Label { pickingMode = PickingMode.Ignore };
            label.AddToClassList("text");
            Add(label);
            costs = new CostRow();
            Add(costs);
        }

        /// <summary>보여주는 글자.</summary>
        public string Caption => label.text;

        /// <summary>지금 할 수 있는 일로 보여주는지 여부.</summary>
        public bool IsAvailable => !ClassListContains("td-button--off");

        /// <param name="amounts">함께 보여줄 비용이나 환급. 없으면 null</param>
        /// <param name="wallet">넣으면 모자라는 자원을 눈에 띄게 한다</param>
        public void Set(string text, bool available = true, IReadOnlyList<ResourceAmount> amounts = null,
            ResourceWallet wallet = null)
        {
            label.text = text;
            costs.Set(amounts, wallet);
            EnableInClassList("td-button--off", !available);
        }
    }
}
