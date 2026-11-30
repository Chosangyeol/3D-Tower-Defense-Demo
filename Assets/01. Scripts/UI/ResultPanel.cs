using System.Collections.Generic;
using System.Linq;
using TowerDefense.Augments;
using TowerDefense.Combat;
using TowerDefense.Economy;
using TowerDefense.Game;
using TowerDefense.Records;
using TowerDefense.Spawning;
using TowerDefense.Upgrades;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UIElements;

namespace TowerDefense.UI
{
    /// <summary>결과 화면의 시간대별 그래프.</summary>
    public enum ResultGraph
    {
        Stock,     // 자원 보유량
        Gain,      // 자원의 분당 획득량
        Residents, // 주민과 정원
        Food,      // 식량
        Power      // 마력의 사용과 공급
    }

    /// <summary>
    /// 판이 끝나면 전체 화면으로 보여주는 결과: 승패와 시간, 기록, 전투의 수치, 시간대별 그래프(대습격이 온 시각은
    /// 세로선), 얻은 증강과 완료한 연구, 다시 시작. 그래프의 항목은 버튼으로 바꾸고, 범례를 눌러 선을 감춘다.
    /// 제약 화면(임시)을 연 동안에는 겹치지 않게 내용만 감추고 바탕은 남긴다.
    /// </summary>
    public class ResultPanel : MonoBehaviour
    {
        private static readonly (ResultGraph graph, string label)[] Graphs =
        {
            (ResultGraph.Stock, "자원 보유량"), (ResultGraph.Gain, "분당 획득량"), (ResultGraph.Residents, "주민"),
            (ResultGraph.Food, "식량"), (ResultGraph.Power, "마력")
        };

        [SerializeField] private HudRoot hud;
        [FormerlySerializedAs("waveSpawner")]
        [SerializeField] private EnemySpawner spawner;
        [SerializeField] private Health baseHealth;
        [SerializeField] private MatchController match;
        [SerializeField] private GameSetup setup;
        [SerializeField] private RunConstraints constraints;
        [SerializeField] private MatchRecorder recorder;
        [SerializeField] private ResourceWallet wallet;
        [SerializeField] private AugmentSystem augments;
        [SerializeField] private ResearchState research;
        [SerializeField] private ConstraintPanel constraintPanel;

        private readonly Dictionary<ResultGraph, Button> graphButtons = new Dictionary<ResultGraph, Button>();
        // 감춘 선. 자원의 두 그래프는 함께 쓰고, 다른 그래프는 따로다. 그래프를 바꿔도 남는다
        private readonly HashSet<(ResultGraph, string)> hiddenLines = new HashSet<(ResultGraph, string)>();
        private readonly List<Button> legendButtons = new List<Button>();
        private readonly List<VisualElement> legendIcons = new List<VisualElement>();
        private VisualElement screen;
        private VisualElement legend;
        private bool built;

        /// <summary>결과의 내용을 보여주는 중인지 여부.</summary>
        public bool IsOpen => match.Result != MatchResult.InProgress && !constraintPanel.IsOpen;
        /// <summary>지금 보여주는 그래프.</summary>
        public ResultGraph Graph { get; private set; }
        public LineChart Chart { get; private set; }
        public Button RestartButton { get; private set; }
        public Button ConstraintButton { get; private set; }

        public Button GetGraphButton(ResultGraph graph)
        {
            return graphButtons[graph];
        }

        /// <summary>지금 그래프의 범례 버튼. 선의 순서다. 없으면 null.</summary>
        public Button GetLegendButton(int index)
        {
            return index >= 0 && index < legendButtons.Count ? legendButtons[index] : null;
        }

        public void ShowGraph(ResultGraph graph)
        {
            Graph = graph;
            foreach (KeyValuePair<ResultGraph, Button> pair in graphButtons)
            {
                pair.Value.EnableInClassList("td-button--on", pair.Key == graph);
            }
            float[] times = recorder.Samples.Select(sample => sample.Time).ToArray();
            List<ChartSeries> lines = BuildSeries(graph);
            foreach (ChartSeries line in lines) line.Hidden = hiddenLines.Contains(HiddenKey(line));
            // 대습격이 온 시각
            IEnumerable<float> raids = setup.Campaign.Raids.Take(spawner.StartedRaids).Select(raid => raid.Time);
            Chart.Set(times, lines, raids);
            RebuildLegend();
        }

        private void Start()
        {
            screen = hud.Find("result-screen");
            legend = hud.Find("result-legend");
            Chart = new LineChart();
            hud.Find("result-chart").Add(Chart);

            VisualElement buttons = hud.Find("result-graphs");
            foreach ((ResultGraph graph, string label) in Graphs)
            {
                ResultGraph picked = graph;
                Button button = CreateButton(() => ShowGraph(picked), label);
                graphButtons.Add(graph, button);
                buttons.Add(button);
            }

            VisualElement footer = hud.Find("result-buttons");
            RestartButton = CreateButton(match.Restart, "다시 시작  R");
            ConstraintButton = CreateButton(() => constraintPanel.SetOpen(true), "제약 고르기  K");
            footer.Add(RestartButton);
            footer.Add(ConstraintButton);
        }

        private void LateUpdate()
        {
            bool over = match.Result != MatchResult.InProgress;
            HudRoot.Show(screen, over);
            if (!over) return;

            screen.EnableInClassList("result--behind", constraintPanel.IsOpen);

            if (!built) Build();
            HudRoot.Show(ConstraintButton, constraintPanel.CanOpen);
            // 선의 색은 테마가 정해진 뒤에 알 수 있다
            for (int i = 0; i < legendIcons.Count; i++) legendIcons[i].style.backgroundColor = Chart.GetColor(i);
        }

        // 끝난 판의 내용은 바뀌지 않으므로 한 번만 채운다
        private void Build()
        {
            built = true;
            bool victory = match.Result == MatchResult.Victory;
            CampaignDefinition campaign = setup.Campaign;
            string time = Clock(spawner.Elapsed);

            Label title = hud.Find<Label>("result-title");
            title.text = victory ? "클리어!" : "패배";
            title.EnableInClassList("result__title--victory", victory);
            hud.Find<Label>("result-summary").text = victory
                ? $"{time} · 남은 기지 체력 {Mathf.CeilToInt(baseHealth.Current)}/{baseHealth.Max:0} · 난이도 {constraints.Score}"
                : $"{time} 버팀 · 기지가 파괴되었습니다 · 난이도 {constraints.Score}";
            string records = $"가장 오래 버틴 시간 {Clock(RunRecord.BestSeconds(campaign))} · "
                             + $"클리어 {RunRecord.ClearCount(campaign)}회 · 최고 난이도 {RunRecord.BestScore(campaign)}";
            if (victory && RunRecord.ClearCount(campaign) == 1) records += " · 제약이 해금되었습니다";
            hud.Find<Label>("result-records").text = records;

            VisualElement stats = hud.Find("result-stats");
            stats.Clear();
            stats.Add(CreateTile("처치한 적", $"{recorder.Kills:#,0}"));
            stats.Add(CreateTile("막아낸 대습격", $"{recorder.RaidsRepelled}/{spawner.RaidCount}"));
            stats.Add(CreateTile("부순 둥지", $"{recorder.NestsDestroyed}/{recorder.NestsTotal}"));
            stats.Add(CreateTile("쓰러진 횟수", $"{recorder.Deaths}"));

            BuildAugments();
            BuildResearch();
            ShowGraph(ResultGraph.Stock);
        }

        private void BuildAugments()
        {
            VisualElement list = hud.Find("result-augments");
            list.Clear();
            foreach (AugmentDefinition augment in augments.Acquired)
            {
                int count = augments.GetStacks(augment);
                string stacks = count > 1 ? $" ×{count}" : "";
                Label line = CreateLabel($"{augment.DisplayName}{stacks}  ·  {augment.Tier.ToLabel()}", "result__line");
                line.EnableInClassList("gold", augment.Tier == AugmentTier.Superior);
                list.Add(line);
            }
            if (augments.Acquired.Count == 0) list.Add(CreateLabel("얻은 증강이 없습니다", "muted"));
        }

        // 갈래마다 한 줄. 갈래는 처음 완료한 순서다
        private void BuildResearch()
        {
            hud.Find<Label>("result-research-title").text = $"완료한 연구 {research.Done.Count}/{research.All.Count}";
            VisualElement list = hud.Find("result-research");
            list.Clear();
            foreach (IGrouping<ResearchBranchDefinition, UpgradeDefinition> branch
                     in research.Done.GroupBy(upgrade => upgrade.Branch))
            {
                string name = branch.Key != null ? $"{branch.Key.Tab.ToLabel()} · {branch.Key.DisplayName}" : "기타";
                list.Add(CreateLabel(name, "muted"));
                string done = string.Join(", ", branch.Select(upgrade => upgrade.DisplayName));
                list.Add(CreateLabel(done, "result__line"));
            }
            if (research.Done.Count == 0) list.Add(CreateLabel("마친 연구가 없습니다", "muted"));
        }

        private List<ChartSeries> BuildSeries(ResultGraph graph)
        {
            IReadOnlyList<MatchSample> samples = recorder.Samples;
            var result = new List<ChartSeries>();
            switch (graph)
            {
                case ResultGraph.Stock:
                case ResultGraph.Gain:
                    foreach (ResourceDefinition kind in wallet.Kinds)
                    {
                        ResourceDefinition resource = kind;
                        float[] values = graph == ResultGraph.Stock
                            ? samples.Select(sample => (float)sample.GetStock(resource)).ToArray()
                            : samples.Select((_, index) => recorder.GetGainRate(index, resource)).ToArray();
                        result.Add(new ChartSeries { Name = resource.DisplayName, Color = resource.Color, Values = values });
                    }
                    break;
                case ResultGraph.Residents:
                    result.Add(Line("주민", sample => sample.Residents));
                    result.Add(Line("정원", sample => sample.Capacity));
                    break;
                case ResultGraph.Food:
                    ResourceDefinition food = setup.Map.Food;
                    ChartSeries stock = Line(food.DisplayName, sample => sample.GetStock(food));
                    stock.Color = food.Color;
                    result.Add(stock);
                    break;
                default:
                    result.Add(Line("사용", sample => sample.PowerDemand));
                    result.Add(Line("공급", sample => sample.PowerSupply));
                    break;
            }
            return result;
        }

        private ChartSeries Line(string name, System.Func<MatchSample, int> value)
        {
            return new ChartSeries { Name = name, Values = recorder.Samples.Select(s => (float)value(s)).ToArray() };
        }

        private void RebuildLegend()
        {
            legend.Clear();
            legendButtons.Clear();
            legendIcons.Clear();
            foreach (ChartSeries line in Chart.Series)
            {
                ChartSeries picked = line;
                Button button = null;
                button = CreateButton(() =>
                {
                    picked.Hidden = !picked.Hidden;
                    if (picked.Hidden) hiddenLines.Add(HiddenKey(picked));
                    else hiddenLines.Remove(HiddenKey(picked));
                    button.EnableInClassList("legend--off", picked.Hidden);
                    Chart.Redraw();
                }, "");
                button.AddToClassList("legend");
                button.EnableInClassList("legend--off", line.Hidden);
                var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                icon.AddToClassList("chip__icon");
                button.Add(icon);
                button.Add(CreateLabel(line.Name, "legend__name"));
                legend.Add(button);
                legendButtons.Add(button);
                legendIcons.Add(icon);
            }
        }

        private (ResultGraph, string) HiddenKey(ChartSeries line)
        {
            return (Graph == ResultGraph.Gain ? ResultGraph.Stock : Graph, line.Name);
        }

        private static VisualElement CreateTile(string name, string value)
        {
            var tile = new VisualElement { pickingMode = PickingMode.Ignore };
            tile.AddToClassList("panel");
            tile.AddToClassList("tile");
            tile.Add(CreateLabel(name, "muted"));
            Label number = CreateLabel(value, "tile__value");
            number.AddToClassList("bold");
            tile.Add(number);
            return tile;
        }

        private static Label CreateLabel(string text, string style)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList("text");
            label.AddToClassList(style);
            return label;
        }

        // 키보드로는 누를 수 없게 한다. 결과 화면의 키는 입력 설정이 맡는다
        private static Button CreateButton(System.Action clicked, string text)
        {
            var button = new Button(clicked) { focusable = false, text = text };
            button.AddToClassList("td-button");
            return button;
        }

        /// <summary>"12:05"처럼 분과 초. 흐른 시간은 기록과 같게 내림한다.</summary>
        private static string Clock(float seconds)
        {
            int total = Mathf.Max(Mathf.FloorToInt(seconds), 0);
            return $"{total / 60}:{total % 60:00}";
        }
    }
}
