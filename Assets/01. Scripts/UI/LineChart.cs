using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerDefense.UI
{
    /// <summary>선 그래프의 선 하나.</summary>
    public class ChartSeries
    {
        public string Name;
        /// <summary>선의 색. 비우면 테마의 --chart-first, --chart-second를 차례로 쓴다.</summary>
        public Color? Color;
        /// <summary>가로축의 시각마다 하나씩.</summary>
        public float[] Values;
        public bool Hidden;
    }

    /// <summary>
    /// 시간에 따른 값을 선으로 그리는 화면 요소. 가로축은 0부터 마지막 시각(초)까지, 세로축은 0부터 보이는 선의
    /// 가장 큰 값까지다.
    /// 표시할 시각은 세로선으로 긋고, 가리키면 가장 가까운 시각의 값을 글자로 보여준다. 색은 테마의 --chart- 값이다.
    /// </summary>
    public class LineChart : VisualElement
    {
        private const int Rows = 4;
        // 가로축의 눈금 간격(초). 눈금이 너무 많지 않은 첫 번째 것을 고른다
        private static readonly int[] TimeSteps = { 10, 30, 60, 120, 300, 600, 900, 1800, 3600 };
        private const int MaxColumns = 9;

        private static readonly CustomStyleProperty<Color> GridProperty = new CustomStyleProperty<Color>("--chart-grid");
        private static readonly CustomStyleProperty<Color> MarkerProperty =
            new CustomStyleProperty<Color>("--chart-marker");
        private static readonly CustomStyleProperty<Color> CursorProperty =
            new CustomStyleProperty<Color>("--chart-cursor");
        private static readonly CustomStyleProperty<Color> FirstProperty = new CustomStyleProperty<Color>("--chart-first");
        private static readonly CustomStyleProperty<Color> SecondProperty =
            new CustomStyleProperty<Color>("--chart-second");

        private readonly VisualElement plot;
        private readonly VisualElement labels;
        private readonly Label note;
        private readonly List<ChartSeries> series = new List<ChartSeries>();
        private readonly List<float> markers = new List<float>();
        private float[] times = new float[0];
        private Color grid = Color.gray;
        private Color marker = Color.yellow;
        private Color cursor = Color.white;
        private Color first = Color.cyan;
        private Color second = Color.magenta;

        public LineChart()
        {
            AddToClassList("chart");
            labels = new VisualElement { pickingMode = PickingMode.Ignore };
            labels.AddToClassList("chart__labels");
            Add(labels);
            plot = new VisualElement { name = "chart-plot" };
            plot.AddToClassList("chart__plot");
            plot.generateVisualContent += Draw;
            plot.RegisterCallback<GeometryChangedEvent>(_ => Redraw());
            plot.RegisterCallback<PointerMoveEvent>(move => Point(move.localPosition.x));
            plot.RegisterCallback<PointerLeaveEvent>(_ => Point(-1f));
            Add(plot);
            note = new Label { pickingMode = PickingMode.Ignore };
            note.AddToClassList("text");
            note.AddToClassList("chart__note");
            note.AddToClassList("hidden");
            plot.Add(note);
            RegisterCallback<CustomStyleResolvedEvent>(OnStyle);
        }

        /// <summary>가리키고 있는 시각의 순서. 없으면 -1.</summary>
        public int HoverIndex { get; private set; } = -1;
        /// <summary>세로축의 가장 큰 값.</summary>
        public float Top { get; private set; } = 1f;
        public IReadOnlyList<ChartSeries> Series => series;
        /// <summary>선을 그리는 곳.</summary>
        public VisualElement Plot => plot;
        /// <summary>가리킨 시각의 값을 보여주는 글자.</summary>
        public Label Note => note;
        /// <summary>세로선을 긋는 시각의 수.</summary>
        public int MarkerCount => markers.Count;

        /// <summary>그 선을 그리는 색.</summary>
        public Color GetColor(int index)
        {
            return series[index].Color ?? (index % 2 == 0 ? first : second);
        }

        public void Set(float[] newTimes, IEnumerable<ChartSeries> newSeries, IEnumerable<float> newMarkers)
        {
            times = newTimes;
            series.Clear();
            series.AddRange(newSeries);
            markers.Clear();
            markers.AddRange(newMarkers);
            Point(-1f);
            Redraw();
        }

        /// <summary>선을 감추거나 보인 뒤처럼 값이 바뀌었을 때 다시 그린다.</summary>
        public void Redraw()
        {
            float highest = 0f;
            foreach (ChartSeries line in series)
            {
                if (line.Hidden) continue;

                foreach (float value in line.Values) highest = Mathf.Max(highest, value);
            }
            Top = RoundUp(highest);
            RebuildLabels();
            plot.MarkDirtyRepaint();
        }

        private void OnStyle(CustomStyleResolvedEvent change)
        {
            ICustomStyle style = change.customStyle;
            if (style.TryGetValue(GridProperty, out Color value)) grid = value;
            if (style.TryGetValue(MarkerProperty, out value)) marker = value;
            if (style.TryGetValue(CursorProperty, out value)) cursor = value;
            if (style.TryGetValue(FirstProperty, out value)) first = value;
            if (style.TryGetValue(SecondProperty, out value)) second = value;
            plot.MarkDirtyRepaint();
        }

        // 눈금이 읽기 좋은 값이 되도록 1, 2, 4, 5의 배수로 올린다
        private static float RoundUp(float value)
        {
            if (value <= Rows) return Rows;

            float unit = Mathf.Pow(10f, Mathf.Floor(Mathf.Log10(value)));
            foreach (float step in new[] { 1f, 2f, 4f, 5f, 8f, 10f })
            {
                if (value <= unit * step) return unit * step;
            }
            return unit * 10f;
        }

        // 가로축의 끝 시각
        private float End => times.Length > 0 ? Mathf.Max(times[times.Length - 1], 1f) : 1f;

        private float X(float time, float width)
        {
            return time / End * width;
        }

        private void RebuildLabels()
        {
            labels.Clear();
            Rect area = plot.layout;
            if (float.IsNaN(area.width) || area.width <= 0f) return;

            for (int row = 0; row <= Rows; row++)
            {
                Label label = CreateLabel($"{Top * row / Rows:#,0.#}", "chart__value");
                label.style.top = area.y + area.height * (1f - (float)row / Rows) - 9f;
                label.style.width = area.x - 8f;
            }
            int gap = TimeSteps[TimeSteps.Length - 1];
            foreach (int step in TimeSteps)
            {
                if (End / step > MaxColumns) continue;

                gap = step;
                break;
            }
            for (int time = 0; time <= End; time += gap)
            {
                // 1분보다 촘촘한 눈금은 초까지 적는다
                string text = gap < 60 ? $"{time / 60}:{time % 60:00}" : $"{time / 60}분";
                Label label = CreateLabel(text, "chart__time");
                label.style.left = area.x + X(time, area.width) - 30f;
                label.style.top = area.yMax + 4f;
            }
        }

        private Label CreateLabel(string text, string style)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList("text");
            label.AddToClassList(style);
            labels.Add(label);
            return label;
        }

        // 가로 위치에서 가장 가까운 시각을 고른다. 음수면 고른 것을 지운다
        private void Point(float x)
        {
            int index = -1;
            if (x >= 0f && times.Length > 0 && plot.layout.width > 0f)
            {
                float time = x / plot.layout.width * End;
                float nearest = float.MaxValue;
                for (int i = 0; i < times.Length; i++)
                {
                    float distance = Mathf.Abs(times[i] - time);
                    if (distance >= nearest) continue;

                    nearest = distance;
                    index = i;
                }
            }
            HoverIndex = index;
            HudRoot.Show(note, index >= 0);
            plot.MarkDirtyRepaint();
            if (index < 0) return;

            int seconds = Mathf.FloorToInt(times[index]);
            string text = $"{seconds / 60}:{seconds % 60:00}";
            for (int i = 0; i < series.Count; i++)
            {
                if (series[i].Hidden) continue;

                string color = ColorUtility.ToHtmlStringRGB(GetColor(i));
                text += $"\n<color=#{color}>■</color> {series[i].Name} {series[i].Values[index]:#,0.#}";
            }
            note.text = text;
            // 오른쪽 절반에서는 세로선의 왼쪽에 놓아 밖으로 나가지 않게 한다
            float at = X(times[index], plot.layout.width);
            bool right = at > plot.layout.width * 0.5f;
            note.style.left = right ? StyleKeyword.Auto : at + 10f;
            note.style.right = right ? plot.layout.width - at + 10f : StyleKeyword.Auto;
        }

        private void Draw(MeshGenerationContext context)
        {
            float width = plot.contentRect.width;
            float height = plot.contentRect.height;
            if (width <= 0f || height <= 0f) return;

            Painter2D painter = context.painter2D;
            painter.lineWidth = 1f;
            painter.strokeColor = grid;
            for (int row = 0; row <= Rows; row++)
            {
                float y = height * row / Rows;
                Line(painter, new Vector2(0f, y), new Vector2(width, y));
            }
            painter.strokeColor = marker;
            foreach (float time in markers)
            {
                if (time < 0f || time > End) continue;

                Line(painter, new Vector2(X(time, width), 0f), new Vector2(X(time, width), height));
            }

            painter.lineWidth = 2f;
            painter.lineJoin = LineJoin.Round;
            // 겹치면 먼저 적은 선이 보이도록 뒤에서부터 긋는다
            for (int i = series.Count - 1; i >= 0; i--)
            {
                float[] values = series[i].Values;
                if (series[i].Hidden || values.Length == 0) continue;

                painter.strokeColor = GetColor(i);
                painter.BeginPath();
                for (int at = 0; at < values.Length && at < times.Length; at++)
                {
                    var point = new Vector2(X(times[at], width), height * (1f - values[at] / Top));
                    if (at == 0) painter.MoveTo(point);
                    else painter.LineTo(point);
                }
                painter.Stroke();
            }

            if (HoverIndex < 0 || HoverIndex >= times.Length) return;

            painter.lineWidth = 1f;
            painter.strokeColor = cursor;
            float x = X(times[HoverIndex], width);
            Line(painter, new Vector2(x, 0f), new Vector2(x, height));
        }

        private static void Line(Painter2D painter, Vector2 from, Vector2 to)
        {
            painter.BeginPath();
            painter.MoveTo(from);
            painter.LineTo(to);
            painter.Stroke();
        }
    }
}
