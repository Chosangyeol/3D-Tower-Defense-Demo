using System.Collections.Generic;
using System.Globalization;
using TowerDefense.Economy;
using TowerDefense.Population;
using TowerDefense.Power;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerDefense.UI
{
    /// <summary>왼쪽 위의 자원 막대: 창고의 자원, 주민과 일손, 식량의 증감, 마력의 사용량.</summary>
    public class ResourceBarView : MonoBehaviour
    {
        [SerializeField] private HudRoot hud;
        [SerializeField] private ResourceWallet wallet;
        [SerializeField] private PopulationSystem population;
        [SerializeField] private PowerGrid power;

        private readonly List<ResourceChip> chips = new List<ResourceChip>();
        private VisualElement chipLine;
        private Label residents;
        private Label food;
        private Label powerLabel;
        private Label hungry;

        private void Start()
        {
            chipLine = hud.Find("resource-chips");
            residents = hud.Find<Label>("residents");
            food = hud.Find<Label>("food");
            powerLabel = hud.Find<Label>("power");
            hungry = hud.Find<Label>("hungry");
        }

        private void LateUpdate()
        {
            RefreshChips();
            residents.text = $"주민 {population.Residents}/{population.Capacity} · "
                             + $"일손 {population.Working}/{population.Needed}";
            string change = population.GetFoodBalance().ToString("+0.#;-0.#;0", CultureInfo.InvariantCulture);
            food.text = $"식량 {population.FoodStock} ({change}/{population.FoodSeconds:0.#}초)";
            food.EnableInClassList("warn", population.IsHungry);
            HudRoot.Show(hungry, population.IsHungry);

            bool shortage = power.Demand > power.Supply;
            powerLabel.text = shortage
                ? $"마력 {power.Demand}/{power.Supply} · {Mathf.FloorToInt(power.Efficiency * 100f)}% 속도"
                : $"마력 {power.Demand}/{power.Supply}";
            powerLabel.EnableInClassList("warn", shortage);
        }

        private void RefreshChips()
        {
            int index = 0;
            foreach (ResourceDefinition kind in wallet.Kinds)
            {
                // 식량은 주민과 함께 아래 줄에 보여준다
                if (kind == population.Food) continue;

                if (index == chips.Count)
                {
                    var chip = new ResourceChip(kind) { tooltip = kind.DisplayName };
                    chips.Add(chip);
                    chipLine.Add(chip);
                }
                chips[index].Set($"{kind.DisplayName} {wallet.GetAmount(kind)}");
                index++;
            }
        }
    }
}
