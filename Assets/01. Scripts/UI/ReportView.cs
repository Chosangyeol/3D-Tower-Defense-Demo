using System.Collections.Generic;
using System.Linq;
using TowerDefense.Records;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerDefense.UI
{
    /// <summary>결과의 시간대별 그래프.</summary>
    public enum ResultGraph
    {
        Stock,     // 자원 보유량
        Gain,      // 자원의 분당 획득량
        Residents, // 주민과 정원
        Food,      // 식량
        Power      // 마력의 사용과 공급
    }

    /// <summary>
    /// 끝난 판의 기록을 보여주는 화면 요소: 전투의 수치, 시간대별 그래프(대습격이 온 시각은 세로선), 걸었던 제약,
    /// 얻은 증강, 완료한 연구. 그래프의 항목은 버튼으로 바꾸고, 범례를 눌러 선을 감춘다.
    /// 결과 화면과 시작 화면의 기록이 함께 쓴다. 선의 색은 UpdateColors를 불러야 범례에 반영된다.
    /// </summary>
    public class ReportView : VisualElement
    {
        private static readonly (ResultGraph graph, string label)[] Graphs =
        {
            (ResultGraph.Stock, "자원 보유량"), (ResultGraph.Gain, "분당 획득량"), (ResultGraph.Residents, "주민"),
            (ResultGraph.Food, "식량"), (ResultGraph.Power, "마력")
        };

        private readonly Dictionary<ResultGraph, Button> graphButtons = new Dictionary<ResultGraph, Button>();
        // 감춘 선. 자원의 두 그래프는 함께 쓰고, 다른 그래프는 따로다. 그래프를 바꿔도 남는다
        private readonly HashSet<(ResultGraph, string)> hiddenLines = new HashSet<(ResultGraph, string)>();
        private readonly List<Button> legendButtons = new List<Button>();
        private readonly List<VisualElement> legendIcons = new List<VisualElement>();
        private readonly VisualElement stats;
        private readonly VisualElement legend;
        private readonly VisualElement constraints;
        private readonly VisualElement augments;
        private readonly VisualElement research;
        private readonly Label researchTitle;

        public ReportView()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("report");
            stats = Create("report__stats");
            Add(stats);

            VisualElement body = Create("report__body");
            Add(body);
            VisualElement graph = Create("panel", "report__graph");
            graph.pickingMode = PickingMode.Position;
            body.Add(graph);
            VisualElement buttons = Create("row");
            graph.Add(buttons);
            foreach ((ResultGraph kind, string label) in Graphs)
            {
                ResultGraph picked = kind;
                Button button = CreateButton(() => ShowGraph(picked), label);
                graphButtons.Add(kind, button);
                buttons.Add(button);
            }
            Chart = new LineChart();
            Chart.AddToClassList("report__chart");
            graph.Add(Chart);
            legend = Create("report__legend");
            graph.Add(legend);

            VisualElement side = Create("report__side");
            body.Add(side);
            constraints = CreateList(side, "건 제약", "report__constraints", out _);
            augments = CreateList(side, "얻은 증강", "report__augments", out _);
            research = CreateList(side, "완료한 연구", "report__research", out researchTitle);
        }

        /// <summary>보여주는 기록. 없으면 null.</summary>
        public MatchReport Report { get; private set; }
        /// <summary>지금 보여주는 그래프.</summary>
        public ResultGraph Graph { get; private set; }
        public LineChart Chart { get; }
        /// <summary>전투의 수치가 놓인 줄.</summary>
        public VisualElement Stats => stats;
        public VisualElement Constraints => constraints;
        public VisualElement Augments => augments;
        public VisualElement Research => research;
        public string ResearchTitle => researchTitle.text;

        public Button GetGraphButton(ResultGraph graph)
        {
            return graphButtons[graph];
        }

        /// <summary>지금 그래프의 범례 버튼. 선의 순서다. 없으면 null.</summary>
        public Button GetLegendButton(int index)
        {
            return index >= 0 && index < legendButtons.Count ? legendButtons[index] : null;
        }

        public void Show(MatchReport report)
        {
            Report = report;
            stats.Clear();
            stats.Add(CreateTile("처치한 적", $"{report.kills:#,0}"));
            stats.Add(CreateTile("막아낸 대습격", $"{report.raidsRepelled}/{report.raidCount}"));
            stats.Add(CreateTile("부순 둥지", $"{report.nestsDestroyed}/{report.nestsTotal}"));
            stats.Add(CreateTile("쓰러진 횟수", $"{report.deaths}"));

            constraints.Clear();
            foreach (string name in report.constraintNames) constraints.Add(CreateLabel(name, "report__line"));
            if (report.constraintNames.Count == 0) constraints.Add(CreateLabel("건 제약이 없습니다", "muted"));

            augments.Clear();
            foreach (MatchReport.Augment augment in report.augments)
            {
                string count = augment.count > 1 ? $" ×{augment.count}" : "";
                string tier = augment.superior ? "상위" : "일반";
                Label line = CreateLabel($"{augment.name}{count}  ·  {tier}", "report__line");
                line.EnableInClassList("gold", augment.superior);
                augments.Add(line);
            }
            if (report.augments.Count == 0) augments.Add(CreateLabel("얻은 증강이 없습니다", "muted"));

            researchTitle.text = $"완료한 연구 {report.researchDone}/{report.researchTotal}";
            research.Clear();
            foreach (MatchReport.Research branch in report.research)
            {
                research.Add(CreateLabel(branch.branch, "muted"));
                research.Add(CreateLabel(branch.names, "report__line"));
            }
            if (report.research.Count == 0) research.Add(CreateLabel("마친 연구가 없습니다", "muted"));

            ShowGraph(ResultGraph.Stock);
        }

        public void ShowGraph(ResultGraph graph)
        {
            Graph = graph;
            foreach (KeyValuePair<ResultGraph, Button> pair in graphButtons)
            {
                pair.Value.EnableInClassList("td-button--on", pair.Key == graph);
            }
            if (Report == null) return;

            List<ChartSeries> lines = BuildSeries(graph);
            foreach (ChartSeries line in lines) line.Hidden = hiddenLines.Contains(HiddenKey(line));
            Chart.Set(Report.samples.Select(sample => sample.time).ToArray(), lines, Report.raidTimes);
            RebuildLegend();
        }

        /// <summary>선의 색은 테마가 정해진 뒤에 알 수 있으므로 보여주는 동안 맞춘다.</summary>
        public void UpdateColors()
        {
            for (int i = 0; i < legendIcons.Count; i++) legendIcons[i].style.backgroundColor = Chart.GetColor(i);
        }

        private List<ChartSeries> BuildSeries(ResultGraph graph)
        {
            List<MatchSample> samples = Report.samples;
            var result = new List<ChartSeries>();
            switch (graph)
            {
                case ResultGraph.Stock:
                case ResultGraph.Gain:
                    for (int i = 0; i < Report.resources.Count; i++)
                    {
                        int resource = i;
                        float[] values = graph == ResultGraph.Stock
                            ? samples.Select(sample => (float)sample.GetStock(resource)).ToArray()
                            : samples.Select((_, index) => Report.GetGainRate(index, resource)).ToArray();
                        result.Add(new ChartSeries
                        {
                            Name = Report.resources[i].name, Color = Report.resources[i].color, Values = values
                        });
                    }
                    break;
                case ResultGraph.Residents:
                    result.Add(Line("주민", sample => sample.residents));
                    result.Add(Line("정원", sample => sample.capacity));
                    break;
                case ResultGraph.Food:
                    if (Report.food < 0 || Report.food >= Report.resources.Count) break;

                    ChartSeries stock = Line(Report.resources[Report.food].name, sample => sample.GetStock(Report.food));
                    stock.Color = Report.resources[Report.food].color;
                    result.Add(stock);
                    break;
                default:
                    result.Add(Line("사용", sample => sample.powerDemand));
                    result.Add(Line("공급", sample => sample.powerSupply));
                    break;
            }
            return result;
        }

        private ChartSeries Line(string name, System.Func<MatchSample, int> value)
        {
            return new ChartSeries { Name = name, Values = Report.samples.Select(s => (float)value(s)).ToArray() };
        }

        private (ResultGraph, string) HiddenKey(ChartSeries line)
        {
            return (Graph == ResultGraph.Gain ? ResultGraph.Stock : Graph, line.Name);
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
                VisualElement icon = Create("chip__icon");
                button.Add(icon);
                button.Add(CreateLabel(line.Name, "legend__name"));
                legend.Add(button);
                legendButtons.Add(button);
                legendIcons.Add(icon);
            }
            UpdateColors();
        }

        private static VisualElement CreateList(VisualElement side, string heading, string style, out Label title)
        {
            VisualElement panel = Create("panel", "report__list", style);
            panel.pickingMode = PickingMode.Position;
            title = CreateLabel(heading, "report__heading");
            title.AddToClassList("bold");
            panel.Add(title);
            var scroll = new ScrollView();
            panel.Add(scroll);
            side.Add(panel);
            return scroll.contentContainer;
        }

        private static VisualElement CreateTile(string name, string value)
        {
            VisualElement tile = Create("panel", "tile");
            tile.Add(CreateLabel(name, "muted"));
            Label number = CreateLabel(value, "tile__value");
            number.AddToClassList("bold");
            tile.Add(number);
            return tile;
        }

        private static VisualElement Create(params string[] styles)
        {
            var element = new VisualElement { pickingMode = PickingMode.Ignore };
            foreach (string style in styles) element.AddToClassList(style);
            return element;
        }

        private static Label CreateLabel(string text, string style)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList("text");
            label.AddToClassList(style);
            return label;
        }

        private static Button CreateButton(System.Action clicked, string text)
        {
            var button = new Button(clicked) { focusable = false, text = text };
            button.AddToClassList("td-button");
            return button;
        }
    }
}
