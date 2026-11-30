using System.Collections.Generic;
using TowerDefense.Augments;
using TowerDefense.Controls;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace TowerDefense.UI
{
    /// <summary>
    /// 증강 선택 화면. 게임이 멈춘 동안 후보를 카드로 보여준다. 카드를 누르거나 숫자 키로 고르고, 버튼이나
    /// 다시 뽑기 키로 다시 뽑는다. 게임이 멈춘 동안에도 동작하도록 시간은 unscaled를 쓴다.
    /// </summary>
    public class AugmentPanel : MonoBehaviour
    {
        // 전투 중에 연타하던 클릭이나 키로 바로 골라지지 않게, 나타난 직후에는 받지 않는다
        private const float InputDelay = 0.5f;
        private const int Nothing = -1;
        private const int RerollChoice = -2;

        [SerializeField] private GameInput input;
        [SerializeField] private AugmentSystem augments;
        [SerializeField] private HudRoot hud;

        private readonly List<Button> cards = new List<Button>();
        private VisualElement screen;
        private VisualElement list;
        private Label title;
        private float shownAt;
        // 키로 고른 것. 입력을 처리하는 도중에 게임이 풀리지 않게 다음 Update에서 적용한다
        private int pending = Nothing;
        private bool stale = true;

        /// <summary>지금 고를 수 있는지 여부.</summary>
        public bool IsReady => augments.IsOffering && Time.unscaledTime - shownAt >= InputDelay;
        public Button RerollButton { get; private set; }

        /// <summary>후보의 카드. 없으면 null.</summary>
        public Button GetCard(int index)
        {
            return index >= 0 && index < cards.Count ? cards[index] : null;
        }

        private void Start()
        {
            screen = hud.Find("augment-screen");
            list = hud.Find("augment-cards");
            title = hud.Find<Label>("augment-title");
            RerollButton = CreateButton(() =>
            {
                if (IsReady) augments.Reroll();
            });
            RerollButton.AddToClassList("augment__reroll");
            screen.Add(RerollButton);
        }

        private void OnEnable()
        {
            augments.OfferShown += OnOfferShown;
            input.Reroll.performed += OnReroll;
            for (int i = 0; i < GameInput.SlotCount; i++) input.Pick(i).performed += OnPick;
        }

        private void OnDisable()
        {
            augments.OfferShown -= OnOfferShown;
            input.Reroll.performed -= OnReroll;
            for (int i = 0; i < GameInput.SlotCount; i++) input.Pick(i).performed -= OnPick;
        }

        private void OnOfferShown()
        {
            shownAt = Time.unscaledTime;
            pending = Nothing;
            stale = true;
        }

        private void OnPick(InputAction.CallbackContext context)
        {
            if (!IsReady) return;

            for (int i = 0; i < augments.Choices.Count && i < GameInput.SlotCount; i++)
            {
                if (context.action == input.Pick(i)) pending = i;
            }
        }

        private void OnReroll(InputAction.CallbackContext context)
        {
            if (IsReady) pending = RerollChoice;
        }

        private void Update()
        {
            int choice = pending;
            pending = Nothing;
            if (choice == Nothing || !augments.IsOffering) return;

            if (choice == RerollChoice) augments.Reroll();
            else augments.Choose(choice);
        }

        private void LateUpdate()
        {
            HudRoot.Show(screen, augments.IsOffering);
            if (!augments.IsOffering) return;

            if (stale) Rebuild();
            title.text = $"증강 선택 · {augments.OfferTier.ToLabel()} 등급";
            foreach (Button card in cards) card.SetEnabled(IsReady);
            RerollButton.text = $"다시 뽑기  {input.Reroll.GetBindingDisplayString()}  · 남은 횟수 {augments.RerollsLeft}";
            RerollButton.SetEnabled(IsReady && augments.CanReroll);
        }

        private void Rebuild()
        {
            stale = false;
            cards.Clear();
            list.Clear();
            for (int i = 0; i < augments.Choices.Count; i++)
            {
                Button card = CreateCard(i, augments.Choices[i]);
                cards.Add(card);
                list.Add(card);
            }
        }

        private Button CreateCard(int index, AugmentDefinition augment)
        {
            Button card = CreateButton(() =>
            {
                if (IsReady) augments.Choose(index);
            });
            card.AddToClassList("augment-card");
            card.EnableInClassList("augment-card--superior", augment.Tier == AugmentTier.Superior);
            if (index < GameInput.SlotCount)
            {
                card.Add(CreateLabel(input.Pick(index).GetBindingDisplayString(), "augment-card__key"));
            }
            Label name = CreateLabel(augment.DisplayName, "augment-card__name");
            name.AddToClassList("bold");
            card.Add(name);
            card.Add(CreateLabel($"{augment.Tier.ToLabel()} · 보유 {augments.GetStacks(augment)}/{augment.MaxStacks}",
                "augment-card__meta"));
            string scope = DescribeScope(augment);
            if (scope.Length > 0) card.Add(CreateLabel(scope, "augment-card__meta"));
            card.Add(CreateLabel(augment.Description, "augment-card__description"));
            return card;
        }

        // 타워에 관한 증강만 어느 타워에 적용되는지 보여준다
        private static string DescribeScope(AugmentDefinition augment)
        {
            if (!augment.AffectsTowers) return "";

            return augment.Target != null ? $"{augment.Target.DisplayName} 전용" : "모든 타워";
        }

        private static Label CreateLabel(string text, string style)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList("text");
            label.AddToClassList(style);
            return label;
        }

        private static Button CreateButton(System.Action clicked)
        {
            var button = new Button(clicked) { focusable = false };
            button.AddToClassList("td-button");
            return button;
        }
    }
}
