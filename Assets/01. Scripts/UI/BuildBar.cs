using System.Collections.Generic;
using System.Linq;
using TowerDefense.Buildings;
using TowerDefense.Controls;
using TowerDefense.Economy;
using TowerDefense.Effects;
using TowerDefense.Game;
using TowerDefense.Placement;
using TowerDefense.Power;
using TowerDefense.Structures;
using TowerDefense.Towers;
using TowerDefense.Vision;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerDefense.UI
{
    /// <summary>
    /// 하단의 설치 막대와 배속·일시정지 버튼. 평소에는 분류 버튼만 보이고, 분류를 펼치면 그 위에 설치 목록이
    /// 나온다. 칸에 마우스를 올리면 설명을 보여주고, 설치하는 중에는 안내 줄을 보여준다.
    /// </summary>
    public class BuildBar : MonoBehaviour
    {
        private class Slot
        {
            public StructureDefinition Definition;
            public Button Button;
            public VisualElement Costs;
            public Label Meta;
            public readonly List<ResourceChip> Chips = new List<ResourceChip>();
        }

        private static readonly BuildCategory[] Categories =
            { BuildCategory.Basic, BuildCategory.Tower, BuildCategory.Production, BuildCategory.Special };
        private static readonly string[] CategoryKeys = { "Z", "X", "C", "V" };

        [SerializeField] private HudRoot hud;
        [SerializeField] private GameModeController modeController;
        [SerializeField] private BuildMenu menu;
        [SerializeField] private StructureBuilder builder;
        [SerializeField] private PlacementController placement;
        [SerializeField] private GameSpeed speed;
        [SerializeField] private PowerGrid power;
        [SerializeField] private HarvestSystem harvest;
        [SerializeField] private ResourceWallet wallet;
        [SerializeField] private RunModifiers modifiers;
        [SerializeField] private FogOfWar fog;

        private readonly Dictionary<BuildCategory, Button> categoryButtons = new Dictionary<BuildCategory, Button>();
        private readonly List<Slot> slots = new List<Slot>();
        private readonly List<ResourceChip> tooltipChips = new List<ResourceChip>();
        private VisualElement bottom;
        private VisualElement categoryBar;
        private VisualElement slotList;
        private VisualElement tooltip;
        private VisualElement tooltipCosts;
        private Label tooltipTitle;
        private Label tooltipBody;
        private Label tooltipNote;
        private Label hint;
        // 지금 목록에 만들어 둔 분류
        private BuildCategory? shown;
        private StructureDefinition hovered;

        public bool IsVisible => modeController.CurrentMode == GameMode.Build && hud.IsVisible;
        public Button SpeedButton { get; private set; }
        public Button PauseButton { get; private set; }

        /// <summary>막대의 위쪽 끝. 목록을 펼치면 목록의 위쪽 끝. 화면 좌표(왼쪽 위 기준).</summary>
        public float Top
        {
            get
            {
                Rect area = hud.GetScreenRect(placement.OpenCategory != null ? slotList : categoryBar);
                // 화면을 배치하기 전에는 대략의 높이를 쓴다
                return area.height > 0f ? area.y : Screen.height - 80f;
            }
        }

        /// <summary>분류를 펼치는 버튼.</summary>
        public Button GetCategoryButton(BuildCategory category)
        {
            return categoryButtons[category];
        }

        /// <summary>펼친 목록의 칸. 없으면 null.</summary>
        public Button GetSlotButton(int index)
        {
            return index >= 0 && index < slots.Count ? slots[index].Button : null;
        }

        private void Start()
        {
            bottom = hud.Find("bottom-center");
            categoryBar = hud.Find("category-bar");
            slotList = hud.Find("slot-list");
            tooltip = hud.Find("tooltip");
            tooltipCosts = hud.Find("tooltip-costs");
            tooltipTitle = hud.Find<Label>("tooltip-title");
            tooltipBody = hud.Find<Label>("tooltip-body");
            tooltipNote = hud.Find<Label>("tooltip-note");
            hint = hud.Find<Label>("hint");

            foreach (BuildCategory category in Categories)
            {
                BuildCategory picked = category;
                Button button = CreateButton(() =>
                {
                    if (hud.CanControl) placement.ToggleCategory(picked);
                });
                button.text = $"{category.ToLabel()}  <color=#8fa6c0>{CategoryKeys[(int)category]}</color>";
                categoryButtons.Add(category, button);
                categoryBar.Add(button);
            }
            SpeedButton = CreateButton(() =>
            {
                if (hud.CanControl) speed.Toggle();
            });
            PauseButton = CreateButton(() =>
            {
                if (hud.CanControl) speed.ToggleStop();
            });
            foreach (Button button in new[] { SpeedButton, PauseButton })
            {
                button.AddToClassList("speed");
                categoryBar.Add(button);
            }
        }

        private void LateUpdate()
        {
            HudRoot.Show(bottom, IsVisible);
            if (!IsVisible)
            {
                hovered = null;
                return;
            }

            foreach (BuildCategory category in Categories)
            {
                categoryButtons[category].EnableInClassList("td-button--on", placement.OpenCategory == category);
            }
            SpeedButton.text = speed.IsFast ? "2배속  F" : "1배속  F";
            SpeedButton.EnableInClassList("td-button--on", speed.IsFast);
            PauseButton.text = speed.IsStopped ? "계속  Space" : "일시정지  Space";
            PauseButton.EnableInClassList("td-button--on", speed.IsStopped);

            if (shown != placement.OpenCategory) RebuildList();
            foreach (Slot slot in slots) Refresh(slot);
            RefreshTooltip();
            RefreshHint();
        }

        // 키보드로는 누를 수 없게 한다. Space 같은 단축키가 버튼을 누르지 않아야 한다
        private static Button CreateButton(System.Action clicked)
        {
            var button = new Button(clicked) { focusable = false };
            button.AddToClassList("td-button");
            return button;
        }

        private void RebuildList()
        {
            shown = placement.OpenCategory;
            hovered = null;
            slots.Clear();
            slotList.Clear();
            HudRoot.Show(slotList, shown != null);
            if (shown == null) return;

            List<StructureDefinition> entries = menu.GetEntries(shown.Value);
            if (entries.Count == 0)
            {
                slotList.Add(new Label("아직 건물이 없습니다"));
                return;
            }
            for (int i = 0; i < entries.Count; i++)
            {
                slots.Add(CreateSlot(i, entries[i]));
                slotList.Add(slots[i].Button);
            }
        }

        private Slot CreateSlot(int index, StructureDefinition definition)
        {
            var slot = new Slot { Definition = definition };
            slot.Button = CreateButton(() =>
            {
                if (hud.CanControl) placement.TogglePlacing(definition);
            });
            slot.Button.AddToClassList("slot");
            slot.Button.RegisterCallback<PointerEnterEvent>(_ => hovered = definition);
            slot.Button.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                if (hovered == definition) hovered = null;
            });

            string key = index < GameInput.SlotCount ? $"{index + 1}  " : "";
            var title = new Label(key + definition.DisplayName) { pickingMode = PickingMode.Ignore };
            title.AddToClassList("text");
            title.AddToClassList("bold");
            slot.Costs = new VisualElement { pickingMode = PickingMode.Ignore };
            slot.Costs.AddToClassList("slot__costs");
            slot.Meta = new Label { pickingMode = PickingMode.Ignore };
            slot.Meta.AddToClassList("text");
            slot.Meta.AddToClassList("slot__meta");
            slot.Meta.AddToClassList("muted");
            slot.Button.Add(title);
            slot.Button.Add(slot.Costs);
            slot.Button.Add(slot.Meta);
            return slot;
        }

        private void Refresh(Slot slot)
        {
            StructureDefinition definition = slot.Definition;
            bool unlocked = builder.IsUnlocked(definition);
            bool full = builder.IsAtLimit(definition);
            bool available = unlocked && !full;
            slot.Button.EnableInClassList("td-button--on", definition == placement.Placing);
            slot.Button.EnableInClassList("td-button--off", !available);
            ShowCosts(slot.Costs, slot.Chips,
                available ? builder.GetCost(definition) : new List<ResourceAmount>());
            slot.Meta.text = !unlocked ? "잠김 · 연구에서 해금" : full ? "건설됨" : DescribeNeeds(definition);
        }

        // 모자라는 자원은 눈에 띄게 한다
        private void ShowCosts(VisualElement area, List<ResourceChip> chips, IReadOnlyList<ResourceAmount> cost)
        {
            bool same = chips.Count == cost.Count;
            for (int i = 0; same && i < chips.Count; i++) same = chips[i].Resource == cost[i].resource;
            if (!same)
            {
                chips.Clear();
                area.Clear();
                foreach (ResourceAmount item in cost)
                {
                    var chip = new ResourceChip(item.resource, true);
                    chips.Add(chip);
                    area.Add(chip);
                }
            }
            for (int i = 0; i < chips.Count; i++)
            {
                chips[i].Set($"{cost[i].amount}", wallet.GetAmount(cost[i].resource) < cost[i].amount);
            }
        }

        private static string DescribeNeeds(StructureDefinition definition)
        {
            var needs = new List<string>();
            if (definition.GetPowerUse(1) > 0) needs.Add($"마력 {definition.GetPowerUse(1)}");
            if (definition.Workers > 0) needs.Add($"일손 {definition.Workers}");
            if (definition.Housing > 0) needs.Add($"정원 +{definition.Housing}");
            return string.Join(" · ", needs);
        }

        private void RefreshTooltip()
        {
            // 설치물 창이 열려 있으면 설명이 가려지므로 보여주지 않는다
            bool visible = hovered != null && placement.Selected == null;
            HudRoot.Show(tooltip, visible);
            if (!visible) return;

            tooltipTitle.text = hovered.DisplayName;
            tooltipBody.text = Describe(hovered);
            List<ResourceAmount> cost = builder.GetCost(hovered);
            ShowCosts(tooltipCosts, tooltipChips, cost);
            // 설명에서는 자원의 이름까지 보여준다
            for (int i = 0; i < tooltipChips.Count; i++)
            {
                tooltipChips[i].Set($"{cost[i].resource.DisplayName} {cost[i].amount}",
                    wallet.GetAmount(cost[i].resource) < cost[i].amount);
            }

            var notes = new List<string>();
            string needs = DescribeNeeds(hovered);
            if (needs.Length > 0) notes.Add(needs);
            if (hovered.GetPowerSupply(1) > 0)
            {
                notes.Add($"마력 공급 {hovered.GetPowerSupply(1)} · 범위 {hovered.GetPowerRange(1)}칸");
            }
            if (hovered.MaxCount > 0) notes.Add($"{hovered.MaxCount}개까지");
            if (hovered.PlacementHint.Length > 0) notes.Add(hovered.PlacementHint);
            notes.Add($"체력 {hovered.MaxHealth:0}");
            if (!builder.IsUnlocked(hovered)) notes.Add("연구에서 해금해야 합니다");
            tooltipNote.text = string.Join(" · ", notes);
        }

        // 타워는 이번 판의 효과를 적용한 수치를, 건물은 1레벨의 설명을 보여준다
        private string Describe(StructureDefinition definition)
        {
            if (definition is TowerDefinition tower)
            {
                TowerStats stats = TowerStats.From(tower, modifiers);
                string target = stats.TargetsGround && stats.TargetsAir ? "지상·공중" : stats.TargetsAir ? "공중" : "지상";
                string text = $"{target} · 사거리 {stats.Range:0.##} · 공격 간격 {stats.FireInterval:0.##}초";
                if (stats.Damage > 0f) text += $" · 공격력 {stats.Damage:0.##}";
                if (stats.ExtraTargets > 0) text += $" · 추가 대상 {stats.ExtraTargets}";
                if (stats.SplashRadius > 0f) text += $" · 폭발 반경 {stats.SplashRadius:0.##}";
                if (stats.ChainJumps > 0) text += $" · 연쇄 {stats.ChainJumps}번";
                if (stats.SlowRatio > 0f) text += $" · 감속 {stats.SlowRatio * 100f:0.#}% {stats.SlowSeconds:0.##}초";
                return text;
            }
            if (definition is BuildingDefinition building)
            {
                string text = building.GetDescription(1);
                if (!string.IsNullOrWhiteSpace(text)) return text;

                return definition.IsBarrier ? "적의 길을 막습니다. 마법은 지나갑니다" : "";
            }
            return "";
        }

        private void RefreshHint()
        {
            StructureDefinition placing = placement.Placing;
            bool visible = placing != null && placement.Selected == null;
            HudRoot.Show(hint, visible);
            if (!visible) return;

            string name = placing.DisplayName;
            if (placing.PlacementHint.Length > 0) name += $" ({placing.PlacementHint})";
            string how = placing.DragPlace ? "끌어서 이어 설치" : "Shift: 연속 설치";
            // 안개 속의 칸은 노드나 마력을 알려주지 않는다
            string note = placement.PreviewCell != null && !fog.IsVisible(placement.PreviewCell.Value)
                ? " · <color=#ff7a6b>시야 밖에는 지을 수 없음</color>"
                : GetHarvestPreview() + GetPowerWarning();
            hint.text = $"설치 중: {name} · {how} · 우클릭/ESC: 취소{note}";
        }

        // 주변의 노드를 세는 시설은 가리킨 칸에 지으면 얼마나 생산하는지 알려준다
        private string GetHarvestPreview()
        {
            if (placement.PreviewCell == null
                || !(placement.Placing is ProductionBuildingDefinition facility) || !facility.Harvests) return "";

            float amount = harvest.GetPreview(facility, placement.PreviewCell.Value, out int count);
            string node = facility.Harvest.DisplayName;
            if (count == 0) return $" · <color=#ffd166>주변에 {node} 없음</color>";

            return $" · {node} {count}곳: {facility.DescribeProduction(amount, facility.Interval)}";
        }

        // 가리킨 칸에 마력이 닿지 않으면 알려준다. 지을 수는 있다
        private string GetPowerWarning()
        {
            if (placement.PreviewCell == null || power.IsCovered(placement.PreviewCell.Value)) return "";

            StructureDefinition placing = placement.Placing;
            if (placing.GetPowerSupply(1) > 0) return " · <color=#ff7a6b>연결되지 않음</color>";

            return placing.GetPowerUse(1) > 0 ? " · <color=#ff7a6b>마력 범위 밖</color>" : "";
        }
    }
}
