using System.Collections.Generic;
using TowerDefense.Buildings;
using TowerDefense.Combat;
using TowerDefense.Economy;
using TowerDefense.Placement;
using TowerDefense.Population;
using TowerDefense.Structures;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerDefense.UI
{
    /// <summary>
    /// 설치물 창. 타워·건물을 선택하면 설치 막대 위에 뜨며, "정보" 탭과 기능 탭, 제거 버튼이 있다.
    /// 다친 설치물은 제거 버튼 옆에 수리 버튼이 나온다.
    /// 정보 탭에서는 설명(타워는 능력치)을 보여주고, 부착물을 붙일 수 있는 건물은 부착하고, 레벨이 있는 건물은
    /// 레벨업한다. 일손이 필요한 시설은 켜고 끈다.
    /// 벽 위에 타워가 있으면 탭 왼쪽의 버튼으로 타워와 벽의 창을 오간다.
    /// </summary>
    public class StructureWindow : MonoBehaviour
    {
        [SerializeField] private HudRoot hud;
        [SerializeField] private PlacementController placement;
        [SerializeField] private StructureBuilder builder;
        [SerializeField] private BuildBar bar;
        [SerializeField] private PopulationSystem population;
        [SerializeField] private ResourceWallet wallet;
        [Tooltip("정보 탭 다음에 붙는 기능 탭")]
        [SerializeField] private StructureTab[] tabs = new StructureTab[0];

        private readonly List<Button> tabButtons = new List<Button>();
        private readonly List<VisualElement> tabContents = new List<VisualElement>();
        private readonly List<CostButton> attachButtons = new List<CostButton>();
        // 지금 설치물에 붙는 기능 탭
        private readonly List<int> applied = new List<int>();
        private VisualElement window;
        private VisualElement info;
        private VisualElement attachments;
        private VisualElement healthFill;
        private Label title;
        private Label healthText;
        private Label description;
        private Label state;
        private Structure shown;
        private int tab;

        public bool IsVisible => bar.IsVisible && placement.Selected != null;
        /// <summary>고른 탭. 0은 정보 탭.</summary>
        public int Tab
        {
            get
            {
                Sync();
                return tab;
            }
        }
        /// <summary>벽과 그 위의 타워를 오가는 버튼. 바꿀 것이 없으면 숨는다.</summary>
        public Button SwitchButton { get; private set; }
        public CostButton RemoveButton { get; private set; }
        public CostButton RepairButton { get; private set; }
        public CostButton LevelUpButton { get; private set; }
        public CostButton WorkButton { get; private set; }

        /// <summary>탭 버튼. 0은 정보 탭이고 그 뒤는 지금 설치물에 붙는 기능 탭의 순서다. 없으면 null.</summary>
        public Button GetTabButton(int index)
        {
            if (index == 0) return tabButtons.Count > 0 ? tabButtons[0] : null;

            return index > 0 && index <= applied.Count ? tabButtons[applied[index - 1] + 1] : null;
        }

        /// <summary>부착 버튼. 건물 데이터의 부착물 순서다. 붙였거나 붙일 것이 없으면 null.</summary>
        public CostButton GetAttachButton(int index)
        {
            if (!(placement.Selected is Building building) || building.Attachment != null) return null;

            return index >= 0 && index < building.Definition.Attachments.Count && index < attachButtons.Count
                ? attachButtons[index]
                : null;
        }

        private void Start()
        {
            window = hud.Find("structure-window");
            title = hud.Find<Label>("window-title");
            healthText = hud.Find<Label>("window-health");
            healthFill = hud.Find("window-health-fill");
            info = hud.Find("window-info");
            description = hud.Find<Label>("window-description");
            state = hud.Find<Label>("window-state");
            attachments = hud.Find("window-attachments");

            VisualElement header = hud.Find("window-tabs");
            SwitchButton = CreateButton(() => placement.Select(GetLinked()));
            SwitchButton.AddToClassList("window__switch");
            header.Add(SwitchButton);
            AddTab(header, "정보", () => tab = 0);
            VisualElement content = hud.Find("window-content");
            for (int i = 0; i < tabs.Length; i++)
            {
                int index = i;
                AddTab(header, tabs[i].Title, () => tab = applied.IndexOf(index) + 1);
                VisualElement page = tabs[i].CreateContent();
                tabContents.Add(page);
                content.Add(page);
            }

            VisualElement actions = hud.Find("window-actions");
            WorkButton = CreateCostButton(() => population.SetSwitchedOff(shown, !shown.IsSwitchedOff));
            WorkButton.AddToClassList("window__work");
            actions.Add(WorkButton);
            LevelUpButton = CreateCostButton(() =>
            {
                if (shown is Building building) builder.TryLevelUp(building);
            });
            LevelUpButton.AddToClassList("window__grow");
            actions.Add(LevelUpButton);

            VisualElement bottom = hud.Find("window-bottom");
            RepairButton = CreateCostButton(() => builder.TryRepair(shown));
            RepairButton.AddToClassList("window__grow");
            bottom.Add(RepairButton);
            RemoveButton = CreateCostButton(() => placement.RemoveSelected());
            RemoveButton.AddToClassList("window__grow");
            bottom.Add(RemoveButton);
        }

        private void AddTab(VisualElement header, string text, System.Action clicked)
        {
            Button button = CreateButton(clicked);
            button.text = text;
            button.AddToClassList("window__tab");
            tabButtons.Add(button);
            header.Add(button);
        }

        // 버튼은 선택한 것이 있고 조작할 수 있을 때만 작동한다
        private Button CreateButton(System.Action clicked)
        {
            var button = new Button(() => Act(clicked)) { focusable = false };
            button.AddToClassList("td-button");
            return button;
        }

        private CostButton CreateCostButton(System.Action clicked)
        {
            return new CostButton(() => Act(clicked));
        }

        private void Act(System.Action action)
        {
            if (!hud.CanControl) return;

            Sync();
            if (shown != null) action();
        }

        // 같은 칸의 벽이나 위의 타워
        private Structure GetLinked()
        {
            Structure selected = placement.Selected;
            if (selected == null) return null;

            return selected.Rider != null ? selected.Rider : selected.Support;
        }

        // 선택이 바뀌면 정보 탭부터 보여준다. 선택이 풀린 것도 알아야, 같은 것을 다시 선택해도 정보 탭이 된다
        private void Sync()
        {
            if (shown == placement.Selected) return;

            shown = placement.Selected;
            tab = 0;
        }

        // 설치 모드와 선택이 정해진 뒤에 맞춘다
        private void LateUpdate()
        {
            Sync();
            bool visible = IsVisible && shown != null;
            HudRoot.Show(window, visible);
            if (!visible) return;

            RefreshHeader();
            for (int i = 0; i < tabContents.Count; i++)
            {
                bool open = tab > 0 && applied[tab - 1] == i;
                HudRoot.Show(tabContents[i], open);
                if (open) tabs[i].Refresh(shown);
            }
            HudRoot.Show(info, tab == 0);
            if (tab == 0) RefreshInfo();
            RefreshBottom();
        }

        // 벽 위의 타워는 피해를 받지 않으므로 받치는 벽의 체력을 보여준다
        private void RefreshHeader()
        {
            string name = shown.Definition.DisplayName;
            if (shown is Building leveled && leveled.Definition.MaxLevel > 1) name += $"  Lv.{leveled.Level}";

            Structure support = shown.Support;
            string label = "체력";
            if (support != null)
            {
                name += $" ({support.Definition.DisplayName} 위)";
                label = $"{support.Definition.DisplayName} 체력";
            }
            Health health = (support != null ? support : shown).Health;
            title.text = name;
            healthText.text = $"{label} {Mathf.CeilToInt(health.Current)}/{Mathf.CeilToInt(health.Max)}";
            HealthBar.Fill(healthFill, health.Current / health.Max);

            Structure linked = GetLinked();
            HudRoot.Show(SwitchButton, linked != null);
            if (linked != null) SwitchButton.text = $"{linked.Definition.DisplayName} 보기";

            applied.Clear();
            for (int i = 0; i < tabs.Length; i++)
            {
                bool applies = tabs[i].AppliesTo(shown);
                if (applies) applied.Add(i);
                HudRoot.Show(tabButtons[i + 1], applies);
            }
            if (tab > applied.Count) tab = 0;
            for (int i = 0; i < tabButtons.Count; i++)
            {
                bool on = i == 0 ? tab == 0 : tab > 0 && applied[tab - 1] == i - 1;
                tabButtons[i].EnableInClassList("td-button--on", on);
            }
        }

        private void RefreshInfo()
        {
            string text = shown.Describe();
            description.text = text;
            HudRoot.Show(description, text.Length > 0);

            string status = shown.DescribePower();
            string work = shown.DescribeWork();
            if (work.Length > 0) status += status.Length > 0 ? $" · {work}" : work;
            state.text = status;
            HudRoot.Show(state, status.Length > 0);

            HudRoot.Show(WorkButton, shown.Workers > 0);
            if (shown.Workers > 0) WorkButton.Set(shown.IsSwitchedOff ? "켜기" : "끄기");

            var building = shown as Building;
            RefreshAttachments(building);
            bool leveled = building != null && building.Definition.MaxLevel > 1;
            HudRoot.Show(LevelUpButton, leveled);
            if (!leveled) return;

            if (building.IsMaxLevel)
            {
                LevelUpButton.Set("최고 레벨", false);
                return;
            }
            IReadOnlyList<ResourceAmount> cost = building.Definition.GetLevelUpCost(building.Level + 1);
            if (!builder.CanRaiseLevel(building))
            {
                LevelUpButton.Set("레벨업 · 연구 필요", false);
                return;
            }
            bool affordable = builder.CanAffordLevelUp(building);
            LevelUpButton.Set(affordable ? "레벨업" : "레벨업 · 자원 부족", affordable, cost, wallet);
        }

        private void RefreshAttachments(Building building)
        {
            int count = building != null && building.Attachment == null ? building.Definition.Attachments.Count : 0;
            HudRoot.Show(attachments, count > 0);
            while (attachButtons.Count < count)
            {
                int index = attachButtons.Count;
                CostButton button = CreateCostButton(() => Attach(index));
                button.AddToClassList("window__grow");
                attachButtons.Add(button);
                attachments.Add(button);
            }
            for (int i = 0; i < attachButtons.Count; i++)
            {
                AttachmentDefinition attachment = i < count ? building.Definition.Attachments[i] : null;
                HudRoot.Show(attachButtons[i], attachment != null);
                if (attachment == null) continue;

                if (!builder.CanAttach(building, attachment))
                {
                    attachButtons[i].Set($"{attachment.DisplayName} · 연구 필요", false);
                    continue;
                }
                bool affordable = builder.CanAffordAttachment(attachment);
                string label = affordable ? $"{attachment.DisplayName} 부착" : $"{attachment.DisplayName} · 자원 부족";
                attachButtons[i].Set(label, affordable, attachment.Cost, wallet);
            }
        }

        private void Attach(int index)
        {
            if (shown is Building building && index < building.Definition.Attachments.Count)
            {
                builder.TryAttach(building, building.Definition.Attachments[index]);
            }
        }

        private void RefreshBottom()
        {
            HudRoot.Show(RepairButton, shown.IsDamaged);
            if (shown.IsDamaged)
            {
                bool affordable = builder.CanAffordRepair(shown);
                RepairButton.Set(affordable ? "수리" : "수리 · 자원 부족", affordable, builder.GetRepairCost(shown), wallet);
            }
            string remove = shown.Rider == null ? "제거 · 환급" : "타워와 함께 제거 · 환급";
            RemoveButton.Set(remove, true, builder.GetRefund(shown));
        }
    }
}
