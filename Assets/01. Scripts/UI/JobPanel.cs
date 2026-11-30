using System.Collections.Generic;
using TowerDefense.Controls;
using TowerDefense.Economy;
using TowerDefense.Game;
using TowerDefense.Population;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace TowerDefense.UI
{
    /// <summary>
    /// 일자리 창. 왼쪽의 일자리 버튼이나 단축키로 열며, 주민을 먼저 보낼 자원의 순서와
    /// 가공 시설이 쓰지 않고 남길 원자재의 양을 바꾼다.
    /// 맵을 가리지 않는 작은 창이라 연 채로 설치할 수 있다.
    /// </summary>
    public class JobPanel : MonoBehaviour
    {
        // 순서의 한 줄
        private class JobRow
        {
            public ResourceDefinition Product;
            public Label Rank;
            public VisualElement Name;
            public ResourceChip Chip;
            public Label Workers;
            public Button Up;
            public Button Down;
        }

        // 남길 양의 한 줄
        private class ReserveRow
        {
            public ResourceDefinition Resource;
            public ResourceChip Chip;
            public Button Less;
            public Button More;
        }

        [SerializeField] private HudRoot hud;
        [SerializeField] private GameInput input;
        [SerializeField] private GameModeController modeController;
        [SerializeField] private PopulationSystem population;
        [SerializeField] private GameSetup setup;
        [SerializeField] private ResourceWallet wallet;
        [SerializeField] private ResearchPanel researchPanel;
        [SerializeField] private ConstraintPanel constraintPanel;

        private readonly List<JobRow> jobs = new List<JobRow>();
        private readonly List<ReserveRow> reserves = new List<ReserveRow>();
        private VisualElement panel;

        public bool IsOpen { get; private set; }

        public bool IsVisible =>
            modeController.CurrentMode == GameMode.Build && !researchPanel.IsOpen && !constraintPanel.IsOpen;

        /// <summary>순서의 index번째 줄을 앞으로 올리는 버튼.</summary>
        public Button GetUpButton(int index) => jobs[index].Up;

        /// <summary>순서의 index번째 줄을 뒤로 내리는 버튼.</summary>
        public Button GetDownButton(int index) => jobs[index].Down;

        /// <summary>index번째 남길 양을 줄이는 버튼.</summary>
        public Button GetLessButton(int index) => reserves[index].Less;

        /// <summary>index번째 남길 양을 늘리는 버튼.</summary>
        public Button GetMoreButton(int index) => reserves[index].More;

        public void SetOpen(bool open)
        {
            IsOpen = open && IsVisible;
        }

        private void Start()
        {
            panel = hud.Find("job-panel");
            VisualElement jobList = hud.Find("job-list");
            for (int i = 0; i < population.JobOrder.Count; i++)
            {
                JobRow row = CreateJobRow(i);
                jobs.Add(row);
                jobList.Add(row.Up.parent);
            }
            IReadOnlyList<ResourceAmount> kept = setup.Map.ProcessingReserves;
            HudRoot.Show(hud.Find("job-reserves"), kept.Count > 0);
            VisualElement reserveList = hud.Find("reserve-list");
            foreach (ResourceAmount item in kept)
            {
                ReserveRow row = CreateReserveRow(item.resource);
                reserves.Add(row);
                reserveList.Add(row.Less.parent);
            }
        }

        private JobRow CreateJobRow(int index)
        {
            var row = new JobRow
            {
                Rank = CreateLabel("job__rank"),
                Name = new VisualElement { pickingMode = PickingMode.Ignore },
                Workers = CreateLabel("job__workers"),
                Up = CreateButton("▲", () => Move(index, -1)),
                Down = CreateButton("▼", () => Move(index, 1))
            };
            row.Name.AddToClassList("job__name");
            VisualElement line = CreateLine();
            line.Add(row.Rank);
            line.Add(row.Name);
            line.Add(row.Workers);
            line.Add(row.Up);
            line.Add(row.Down);
            return row;
        }

        private ReserveRow CreateReserveRow(ResourceDefinition resource)
        {
            var row = new ReserveRow
            {
                Resource = resource,
                Chip = new ResourceChip(resource),
                Less = CreateButton("−", () => Keep(resource, -1)),
                More = CreateButton("+", () => Keep(resource, 1))
            };
            row.Chip.AddToClassList("job__name");
            VisualElement line = CreateLine();
            line.Add(row.Chip);
            line.Add(row.Less);
            line.Add(row.More);
            return row;
        }

        private static VisualElement CreateLine()
        {
            var line = new VisualElement { pickingMode = PickingMode.Ignore };
            line.AddToClassList("job");
            return line;
        }

        private static Label CreateLabel(string className)
        {
            var label = new Label { pickingMode = PickingMode.Ignore };
            label.AddToClassList("text");
            label.AddToClassList(className);
            return label;
        }

        // 키보드로는 누를 수 없게 한다
        private Button CreateButton(string text, System.Action clicked)
        {
            var button = new Button(() =>
            {
                if (hud.CanControl && IsOpen) clicked();
            }) { focusable = false, text = text };
            button.AddToClassList("td-button");
            button.AddToClassList("job__button");
            return button;
        }

        private void Move(int index, int step)
        {
            if (index < population.JobOrder.Count) population.MoveJob(population.JobOrder[index], step);
        }

        private void Keep(ResourceDefinition resource, int step)
        {
            wallet.SetReserve(resource, wallet.GetReserve(resource) + step * setup.Map.ReserveStep);
        }

        private void LateUpdate()
        {
            bool visible = IsOpen && IsVisible;
            HudRoot.Show(panel, visible);
            if (!visible) return;

            for (int i = 0; i < jobs.Count && i < population.JobOrder.Count; i++) Refresh(i, jobs[i]);
            foreach (ReserveRow row in reserves)
            {
                int amount = wallet.GetReserve(row.Resource);
                row.Chip.Set($"{row.Resource.DisplayName}  {amount}");
                row.Less.EnableInClassList("td-button--off", amount <= 0);
            }
        }

        private void Refresh(int index, JobRow row)
        {
            ResourceDefinition product = population.JobOrder[index];
            if (row.Product != product)
            {
                row.Product = product;
                row.Chip = new ResourceChip(product);
                row.Chip.Set(product.DisplayName);
                row.Name.Clear();
                row.Name.Add(row.Chip);
            }
            population.GetJobs(product, out int workers, out int required);
            row.Rank.text = $"{index + 1}";
            row.Workers.text = $"일손 {workers}/{required}";
            row.Up.EnableInClassList("td-button--off", index == 0);
            row.Down.EnableInClassList("td-button--off", index == population.JobOrder.Count - 1);
        }

        private void OnEnable()
        {
            input.Jobs.performed += OnToggle;
            input.Back.performed += OnBack;
            modeController.ModeChanged += OnModeChanged;
        }

        private void OnDisable()
        {
            input.Jobs.performed -= OnToggle;
            input.Back.performed -= OnBack;
            modeController.ModeChanged -= OnModeChanged;
            IsOpen = false;
        }

        private void OnToggle(InputAction.CallbackContext context)
        {
            SetOpen(!IsOpen);
        }

        private void OnBack(InputAction.CallbackContext context)
        {
            SetOpen(false);
        }

        private void OnModeChanged(GameMode mode)
        {
            IsOpen = false;
        }
    }
}
