using System.Collections.Generic;
using System.Linq;
using TowerDefense.CameraSystem;
using TowerDefense.Controls;
using TowerDefense.Economy;
using TowerDefense.Game;
using TowerDefense.Upgrades;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace TowerDefense.UI
{
    /// <summary>
    /// 전체 화면의 연구 화면. 연구소를 지은 뒤 배치 모드에서 연구 키나 연구 버튼으로 열고, 닫기 버튼, 연구 키,
    /// 닫기 키로 닫는다. 위의 탭을 고르면 왼쪽에 갈래 목록이, 갈래를 고르면 오른쪽에 그 갈래의 트리가 나온다.
    /// 트리는 선행 연구가 깊을수록 아래에 놓고 선으로 잇는다. 배치는 연구 데이터에서 만든다.
    /// 연 동안에도 게임은 흐르며, 가려진 맵의 시점은 움직이지 않는다.
    /// </summary>
    public class ResearchPanel : MonoBehaviour
    {
        private static readonly ResearchTab[] Tabs = { ResearchTab.Tower, ResearchTab.Building, ResearchTab.Player };

        private class BranchEntry
        {
            public ResearchBranchDefinition Branch;
            public Button Button;
            public Label Progress;
            public Label Note;
        }

        private class Node
        {
            public UpgradeDefinition Upgrade;
            public VisualElement Card;
            public CostRow Costs;
            public Label Need;
            public Button Button;
        }

        private static readonly CustomStyleProperty<Color> LineProperty = new CustomStyleProperty<Color>("--tree-line");
        private static readonly CustomStyleProperty<Color> DoneProperty =
            new CustomStyleProperty<Color>("--tree-line-done");

        [SerializeField] private GameInput input;
        [SerializeField] private GameModeController modeController;
        [SerializeField] private ResearchState research;
        [Tooltip("연구소 없이 열려 하면 알림 목록에 알린다")]
        [SerializeField] private AlertFeed alerts;
        [SerializeField] private ResourceWallet wallet;
        [SerializeField] private HudRoot hud;
        [SerializeField] private GameSpeed speed;
        [SerializeField] private TopDownCameraController cameraRig;

        private readonly Dictionary<ResearchTab, Button> tabButtons = new Dictionary<ResearchTab, Button>();
        // 탭마다 마지막으로 본 갈래
        private readonly Dictionary<ResearchTab, ResearchBranchDefinition> chosen =
            new Dictionary<ResearchTab, ResearchBranchDefinition>();
        private readonly List<BranchEntry> branches = new List<BranchEntry>();
        private readonly List<Node> nodes = new List<Node>();
        private readonly List<ResourceChip> chips = new List<ResourceChip>();
        private VisualElement screen;
        private VisualElement resources;
        private VisualElement branchList;
        private VisualElement tree;
        private Label title;
        private Label paused;
        private Color line = Color.gray;
        private Color lineDone = Color.green;
        // 지금 만들어 둔 탭과 갈래
        private (ResearchTab tab, ResearchBranchDefinition branch)? built;

        public bool IsOpen { get; private set; }
        public ResearchTab Tab { get; private set; }

        /// <summary>지금 탭에서 보고 있는 갈래. 고른 적이 없으면 첫 번째. 갈래가 없으면 null.</summary>
        public ResearchBranchDefinition Branch
        {
            get
            {
                if (chosen.TryGetValue(Tab, out ResearchBranchDefinition branch)) return branch;

                return GetBranches(Tab).FirstOrDefault();
            }
        }

        public Button CloseButton { get; private set; }

        /// <summary>연구 화면을 열거나 닫는다. 배치 모드에서 연구소가 있어야 열린다.</summary>
        public void SetOpen(bool open)
        {
            IsOpen = open && modeController.CurrentMode == GameMode.Build && research.HasLab;
            Apply();
        }

        public void SelectTab(ResearchTab tab)
        {
            Tab = tab;
        }

        /// <summary>그 갈래가 있는 탭으로 바꾸고 갈래를 고른다.</summary>
        public void SelectBranch(ResearchBranchDefinition branch)
        {
            if (branch == null) return;

            Tab = branch.Tab;
            chosen[Tab] = branch;
        }

        public Button GetTabButton(ResearchTab tab)
        {
            return tabButtons[tab];
        }

        /// <summary>갈래 목록의 버튼. 지금 탭에 없으면 null.</summary>
        public Button GetBranchButton(ResearchBranchDefinition branch)
        {
            return branches.Find(entry => entry.Branch == branch)?.Button;
        }

        /// <summary>트리의 연구 버튼. 지금 갈래에 없으면 null.</summary>
        public Button GetResearchButton(UpgradeDefinition upgrade)
        {
            return nodes.Find(node => node.Upgrade == upgrade)?.Button;
        }

        /// <summary>트리의 연구 카드. 지금 갈래에 없으면 null.</summary>
        public VisualElement GetCard(UpgradeDefinition upgrade)
        {
            return nodes.Find(node => node.Upgrade == upgrade)?.Card;
        }

        private void Start()
        {
            screen = hud.Find("research-screen");
            resources = hud.Find("research-resources");
            branchList = hud.Find<ScrollView>("research-branches").contentContainer;
            tree = hud.Find("research-tree");
            title = hud.Find<Label>("research-title");
            paused = hud.Find<Label>("research-paused");
            tree.generateVisualContent += DrawLines;
            tree.RegisterCallback<CustomStyleResolvedEvent>(OnTreeStyle);

            VisualElement tabs = hud.Find("research-tabs");
            foreach (ResearchTab tab in Tabs)
            {
                ResearchTab picked = tab;
                Button button = CreateButton(() => SelectTab(picked));
                button.text = tab.ToLabel();
                button.AddToClassList("research__tab");
                tabButtons.Add(tab, button);
                tabs.Add(button);
            }
            CloseButton = CreateButton(() => SetOpen(false));
            hud.Find("research-header").Add(CloseButton);
            Apply();
        }

        private void OnEnable()
        {
            input.Research.performed += OnToggle;
            input.Back.performed += OnBack;
            modeController.ModeChanged += OnModeChanged;
        }

        private void OnDisable()
        {
            input.Research.performed -= OnToggle;
            input.Back.performed -= OnBack;
            modeController.ModeChanged -= OnModeChanged;
            IsOpen = false;
            Apply();
        }

        // 화면을 보이거나 감추고, 가려진 동안에는 시점을 묶는다
        private void Apply()
        {
            HudRoot.Show(screen, IsOpen);
            if (cameraRig != null) cameraRig.Locked = IsOpen;
        }

        private void NotifyNoLab()
        {
            string lab = research.Lab != null ? research.Lab.DisplayName : "연구소";
            alerts.Post("no-lab", $"{lab}를 먼저 지어야 연구할 수 있습니다", AlertKind.Warn, null, 3f);
        }

        // 열어 둔 동안 연구소가 부서지면 닫는다
        private void Update()
        {
            if (IsOpen && !research.HasLab) SetOpen(false);
        }

        private void LateUpdate()
        {
            if (!IsOpen) return;

            if (built == null || built.Value.tab != Tab || built.Value.branch != Branch) Rebuild();
            RefreshHeader();
            foreach (BranchEntry entry in branches) Refresh(entry);
            foreach (Node node in nodes) Refresh(node);
        }

        private void OnToggle(InputAction.CallbackContext context)
        {
            if (!IsOpen && !research.HasLab && modeController.CurrentMode == GameMode.Build) NotifyNoLab();
            SetOpen(!IsOpen);
        }

        private void OnBack(InputAction.CallbackContext context)
        {
            SetOpen(false);
        }

        private void OnModeChanged(GameMode mode)
        {
            if (mode != GameMode.Build) SetOpen(false);
        }

        // 그 탭의 갈래. 연구 목록에 처음 나오는 순서다
        private IEnumerable<ResearchBranchDefinition> GetBranches(ResearchTab tab)
        {
            return research.All.Where(upgrade => upgrade != null && upgrade.Branch != null && upgrade.Branch.Tab == tab)
                .Select(upgrade => upgrade.Branch).Distinct();
        }

        private IEnumerable<UpgradeDefinition> GetUpgrades(ResearchBranchDefinition branch)
        {
            return research.All.Where(upgrade => upgrade != null && upgrade.Branch == branch).Distinct();
        }

        private void Rebuild()
        {
            ResearchBranchDefinition current = Branch;
            bool newList = built == null || built.Value.tab != Tab;
            built = (Tab, current);
            foreach (KeyValuePair<ResearchTab, Button> pair in tabButtons)
            {
                pair.Value.EnableInClassList("td-button--on", pair.Key == Tab);
            }
            if (newList)
            {
                branches.Clear();
                branchList.Clear();
                foreach (ResearchBranchDefinition branch in GetBranches(Tab))
                {
                    BranchEntry entry = CreateEntry(branch);
                    branches.Add(entry);
                    branchList.Add(entry.Button);
                }
            }
            foreach (BranchEntry entry in branches)
            {
                entry.Button.EnableInClassList("td-button--on", entry.Branch == current);
            }
            BuildTree(current);
        }

        private BranchEntry CreateEntry(ResearchBranchDefinition branch)
        {
            var entry = new BranchEntry { Branch = branch, Button = CreateButton(() => SelectBranch(branch)) };
            entry.Button.AddToClassList("branch");
            var top = new VisualElement { pickingMode = PickingMode.Ignore };
            top.AddToClassList("branch__top");
            Label name = CreateLabel("branch__name");
            name.text = branch.DisplayName;
            name.AddToClassList("bold");
            entry.Progress = CreateLabel("muted");
            top.Add(name);
            top.Add(entry.Progress);
            entry.Note = CreateLabel("branch__note");
            entry.Button.Add(top);
            entry.Button.Add(entry.Note);
            return entry;
        }

        private void BuildTree(ResearchBranchDefinition branch)
        {
            nodes.Clear();
            tree.Clear();
            var steps = new SortedDictionary<int, List<UpgradeDefinition>>();
            foreach (UpgradeDefinition upgrade in GetUpgrades(branch))
            {
                int depth = GetDepth(upgrade, new HashSet<UpgradeDefinition>());
                if (!steps.TryGetValue(depth, out List<UpgradeDefinition> step))
                {
                    step = new List<UpgradeDefinition>();
                    steps.Add(depth, step);
                }
                step.Add(upgrade);
            }
            foreach (List<UpgradeDefinition> step in steps.Values)
            {
                var row = new VisualElement { pickingMode = PickingMode.Ignore };
                row.AddToClassList("tree__row");
                tree.Add(row);
                foreach (UpgradeDefinition upgrade in step)
                {
                    Node node = CreateNode(upgrade);
                    nodes.Add(node);
                    row.Add(node.Card);
                }
            }
            tree.MarkDirtyRepaint();
        }

        private Node CreateNode(UpgradeDefinition upgrade)
        {
            var node = new Node
            {
                Upgrade = upgrade,
                Card = new VisualElement(),
                Costs = new CostRow(),
                Need = CreateLabel("node__need"),
                Button = CreateButton(() => research.TryResearch(upgrade))
            };
            node.Card.AddToClassList("node");
            var top = new VisualElement { pickingMode = PickingMode.Ignore };
            top.AddToClassList("node__top");
            Label name = CreateLabel("node__name");
            name.text = upgrade.DisplayName;
            name.AddToClassList("bold");
            top.Add(name);
            if (!string.IsNullOrWhiteSpace(upgrade.ChoiceGroup))
            {
                Label tag = CreateLabel("node__tag");
                tag.text = "택 1";
                top.Add(tag);
            }
            Label description = CreateLabel("node__description");
            description.text = upgrade.Description;
            node.Button.AddToClassList("node__button");
            node.Card.Add(top);
            node.Card.Add(description);
            node.Card.Add(node.Costs);
            node.Card.Add(node.Need);
            node.Card.Add(node.Button);
            // 카드의 자리가 정해지거나 바뀌면 선을 다시 긋는다
            node.Card.RegisterCallback<GeometryChangedEvent>(_ => tree.MarkDirtyRepaint());
            return node;
        }

        private void RefreshHeader()
        {
            CloseButton.text = $"닫기  {input.KeyText(input.Research)} / ESC";
            paused.text = $"일시정지 중 · {input.KeyText(input.TogglePause)}로 계속";
            title.text = research.Lab != null ? $"연구  ·  {research.Lab.DisplayName} Lv.{research.LabLevel}" : "연구";
            HudRoot.Show(paused, speed.IsStopped);
            int index = 0;
            foreach (ResourceDefinition kind in wallet.Kinds)
            {
                if (index == chips.Count)
                {
                    var chip = new ResourceChip(kind);
                    chips.Add(chip);
                    resources.Add(chip);
                }
                chips[index].Set($"{kind.DisplayName} {wallet.GetAmount(kind)}");
                index++;
            }
        }

        private void Refresh(BranchEntry entry)
        {
            int total = 0, done = 0, ready = 0;
            foreach (UpgradeDefinition upgrade in GetUpgrades(entry.Branch))
            {
                total++;
                if (research.IsCompleted(upgrade)) done++;
                else if (research.GetStatus(upgrade) == ResearchStatus.Available && wallet.CanAfford(upgrade.Cost)) ready++;
            }
            entry.Progress.text = $"{done}/{total}";
            bool locked = entry.Branch.Tower != null && !research.IsUnlocked(entry.Branch.Tower);
            string note = locked ? "건물 탭에서 해금" : ready > 0 ? $"지금 연구 가능 {ready}" : "";
            entry.Note.text = note;
            entry.Note.EnableInClassList("muted", locked);
            entry.Note.EnableInClassList("gold", !locked);
            HudRoot.Show(entry.Note, note.Length > 0);
        }

        private void Refresh(Node node)
        {
            UpgradeDefinition upgrade = node.Upgrade;
            ResearchStatus status = research.GetStatus(upgrade);
            bool done = status == ResearchStatus.Completed;
            bool available = status == ResearchStatus.Available;
            bool affordable = wallet.CanAfford(upgrade.Cost);
            bool wasDone = node.Card.ClassListContains("node--done");
            node.Card.EnableInClassList("node--done", done);
            node.Card.EnableInClassList("node--open", available);
            node.Card.EnableInClassList("node--locked", !done && !available);
            if (done != wasDone) tree.MarkDirtyRepaint();
            node.Costs.Set(done ? null : upgrade.Cost, wallet, true);

            // 다른 갈래의 선행 연구는 선으로 보이지 않으므로 이름을 적는다
            string need = string.Join(", ", upgrade.Prerequisites
                .Where(required => required != null && required.Branch != upgrade.Branch && !research.IsCompleted(required))
                .Select(required => required.DisplayName));
            node.Need.text = need.Length > 0 ? $"{need} 필요" : "";
            HudRoot.Show(node.Need, !done && need.Length > 0);

            node.Button.text = DescribeState(upgrade, status, affordable);
            node.Button.EnableInClassList("td-button--off", !available || !affordable);
        }

        private static string DescribeState(UpgradeDefinition upgrade, ResearchStatus status, bool affordable)
        {
            switch (status)
            {
                case ResearchStatus.Completed: return "완료";
                case ResearchStatus.TowerLocked: return "타워 해금 필요";
                case ResearchStatus.OtherChosen: return "선택 마감";
                case ResearchStatus.LabRequired: return $"연구소 Lv{upgrade.LabLevel} 필요";
                case ResearchStatus.MissingPrerequisite: return "선행 필요";
                default: return affordable ? "연구" : "자원 부족";
            }
        }

        // 같은 갈래의 선행 연구를 가장 길게 따라간 횟수. 선행이 서로를 가리켜도 멈춘다
        private static int GetDepth(UpgradeDefinition upgrade, HashSet<UpgradeDefinition> visiting)
        {
            if (!visiting.Add(upgrade)) return 0;

            int depth = 0;
            foreach (UpgradeDefinition required in upgrade.Prerequisites)
            {
                if (required == null || required.Branch != upgrade.Branch) continue;

                depth = Mathf.Max(depth, GetDepth(required, visiting) + 1);
            }
            visiting.Remove(upgrade);
            return depth;
        }

        private void OnTreeStyle(CustomStyleResolvedEvent change)
        {
            if (change.customStyle.TryGetValue(LineProperty, out Color value)) line = value;
            if (change.customStyle.TryGetValue(DoneProperty, out value)) lineDone = value;
            tree.MarkDirtyRepaint();
        }

        // 선행 연구의 아래에서 다음 연구의 위로 꺾은 선을 긋는다
        private void DrawLines(MeshGenerationContext context)
        {
            Painter2D painter = context.painter2D;
            painter.lineWidth = 2f;
            // 마친 선이 아직인 선에 덮이지 않게 나중에 긋는다
            foreach (bool finished in new[] { false, true })
            {
                painter.strokeColor = finished ? lineDone : line;
                foreach (Node node in nodes)
                {
                    foreach (UpgradeDefinition required in node.Upgrade.Prerequisites)
                    {
                        Node from = nodes.Find(other => other.Upgrade == required);
                        if (from == null || research.IsCompleted(required) != finished) continue;

                        Rect a = tree.WorldToLocal(from.Card.worldBound);
                        Rect b = tree.WorldToLocal(node.Card.worldBound);
                        if (float.IsNaN(a.width) || float.IsNaN(b.width)) continue;

                        float middle = (a.yMax + b.yMin) * 0.5f;
                        painter.BeginPath();
                        painter.MoveTo(new Vector2(a.center.x, a.yMax));
                        painter.LineTo(new Vector2(a.center.x, middle));
                        painter.LineTo(new Vector2(b.center.x, middle));
                        painter.LineTo(new Vector2(b.center.x, b.yMin));
                        painter.Stroke();
                    }
                }
            }
        }

        private static Label CreateLabel(string style)
        {
            var label = new Label { pickingMode = PickingMode.Ignore };
            label.AddToClassList("text");
            label.AddToClassList(style);
            return label;
        }

        // 키보드로는 누를 수 없게 한다. Space 같은 단축키가 버튼을 누르지 않아야 한다
        private static Button CreateButton(System.Action clicked)
        {
            var button = new Button(clicked) { focusable = false };
            button.AddToClassList("td-button");
            return button;
        }
    }
}
