using TowerDefense.Buildings;
using System.Collections.Generic;
using TowerDefense.Controls;
using TowerDefense.Economy;
using TowerDefense.Game;
using TowerDefense.Placement;
using TowerDefense.Power;
using TowerDefense.Structures;
using UnityEngine;

namespace TowerDefense.UI
{
    /// <summary>
    /// 프로토타입용 임시 하단 설치 막대와 배속·일시정지 버튼. 평소에는 분류 버튼만 보이고,
    /// 분류를 펼치면 그 위에 설치 목록이 나온다. 정식 UI가 생기면 교체한다.
    /// </summary>
    public class BuildBar : MonoBehaviour, IMapOverlay
    {
        private const float CategoryWidth = 130f;
        private const float CategoryHeight = 40f;
        private const float SlotWidth = 180f;
        private const float SlotHeight = 62f;
        private const float Gap = 6f;
        private const float Padding = 6f;
        // 화면 가장자리 스크롤 영역에 막대가 걸치지 않도록 띄운다
        private const float Margin = 16f;
        private const float HintWidth = 660f;
        private const float HintHeight = 24f;
        private const float SpeedWidth = 90f;
        private const float EmptyWidth = 260f;

        private static readonly BuildCategory[] Categories =
            { BuildCategory.Basic, BuildCategory.Tower, BuildCategory.Production, BuildCategory.Special };
        private static readonly string[] CategoryKeys = { "Z", "X", "C", "V" };

        [SerializeField] private GameModeController modeController;
        [SerializeField] private BuildMenu menu;
        [SerializeField] private StructureBuilder builder;
        [SerializeField] private PlacementController placement;
        [SerializeField] private ResearchPanel researchPanel;
        [SerializeField] private ConstraintPanel constraintPanel;
        [SerializeField] private GameSpeed speed;
        [SerializeField] private PowerGrid power;
        [SerializeField] private HarvestSystem harvest;

        private GUIStyle title;
        private GUIStyle small;
        private GUIStyle center;

        public bool IsVisible =>
            modeController.CurrentMode == GameMode.Build && !researchPanel.IsOpen && !constraintPanel.IsOpen;

        /// <summary>막대의 위쪽 끝. 목록을 펼치면 목록의 위쪽 끝. GUI 좌표.</summary>
        public float Top => placement.OpenCategory != null ? GetListRect().y : CategoryBarRect.y;

        private Rect CategoryBarRect
        {
            get
            {
                float width = CategoryWidth * Categories.Length + Gap * (Categories.Length - 1) + Padding * 2f;
                float height = CategoryHeight + Padding * 2f;
                return new Rect((Screen.width - width) * 0.5f, Screen.height - height - Margin, width, height);
            }
        }

        /// <summary>분류 버튼 영역. GUI 좌표(왼쪽 위 기준).</summary>
        public Rect GetCategoryRect(BuildCategory category)
        {
            Rect bar = CategoryBarRect;
            float x = bar.x + Padding + (CategoryWidth + Gap) * (int)category;
            return new Rect(x, bar.y + Padding, CategoryWidth, CategoryHeight);
        }

        /// <summary>배속 버튼 영역. GUI 좌표.</summary>
        public Rect GetSpeedRect()
        {
            Rect bar = CategoryBarRect;
            return new Rect(bar.xMax + Gap, bar.y, SpeedWidth, bar.height);
        }

        /// <summary>일시정지 버튼 영역. GUI 좌표.</summary>
        public Rect GetPauseRect()
        {
            Rect fast = GetSpeedRect();
            return new Rect(fast.xMax + Gap, fast.y, SpeedWidth, fast.height);
        }

        /// <summary>펼친 분류의 설치 목록 영역. 접혀 있으면 빈 영역. GUI 좌표.</summary>
        public Rect GetListRect()
        {
            if (placement.OpenCategory == null) return default;

            int count = menu.GetEntries(placement.OpenCategory.Value).Count;
            float width = count > 0 ? GetSlotWidth(count) * count + Gap * (count - 1) : EmptyWidth;
            width += Padding * 2f;
            float height = SlotHeight + Padding * 2f;
            return new Rect((Screen.width - width) * 0.5f, CategoryBarRect.y - height - Gap, width, height);
        }

        /// <summary>펼친 목록의 칸 영역. GUI 좌표.</summary>
        public Rect GetSlotRect(int index)
        {
            Rect list = GetListRect();
            float width = GetSlotWidth(menu.GetEntries(placement.OpenCategory.GetValueOrDefault()).Count);
            return new Rect(list.x + Padding + (width + Gap) * index, list.y + Padding, width, SlotHeight);
        }

        public bool IsPointerOver(Vector2 screenPoint)
        {
            if (!IsVisible) return false;

            Vector2 point = ToGui(screenPoint);
            return CategoryBarRect.Contains(point) || GetSpeedRect().Contains(point) || GetPauseRect().Contains(point)
                   || GetListRect().Contains(point);
        }

        public void Click(Vector2 screenPoint)
        {
            if (!IsVisible) return;

            Vector2 point = ToGui(screenPoint);
            if (GetSpeedRect().Contains(point))
            {
                speed.Toggle();
                return;
            }
            if (GetPauseRect().Contains(point))
            {
                speed.ToggleStop();
                return;
            }
            foreach (BuildCategory category in Categories)
            {
                if (!GetCategoryRect(category).Contains(point)) continue;

                placement.ToggleCategory(category);
                return;
            }
            if (placement.OpenCategory == null) return;

            List<StructureDefinition> entries = menu.GetEntries(placement.OpenCategory.Value);
            for (int i = 0; i < entries.Count; i++)
            {
                if (!GetSlotRect(i).Contains(point)) continue;

                placement.TogglePlacing(entries[i]);
                return;
            }
        }

        private static Vector2 ToGui(Vector2 screenPoint)
        {
            return new Vector2(screenPoint.x, Screen.height - screenPoint.y);
        }

        // 칸이 많으면 화면 폭에 맞춰 좁힌다
        private static float GetSlotWidth(int count)
        {
            float available = Screen.width - (Margin + Padding) * 2f;
            return Mathf.Min(SlotWidth, available / Mathf.Max(count, 1) - Gap);
        }

        private void OnGUI()
        {
            if (!IsVisible) return;

            EnsureStyles();
            DrawCategories();
            DrawSpeed();
            if (placement.OpenCategory != null) DrawList(placement.OpenCategory.Value);

            if (placement.Selected == null && placement.Placing != null)
            {
                var area = new Rect((Screen.width - HintWidth) * 0.5f, Top - HintHeight - Gap, HintWidth, HintHeight);
                GUI.Box(area, GUIContent.none);
                string name = placement.Placing.DisplayName;
                string where = placement.Placing.PlacementHint;
                if (where.Length > 0) name += $" ({where})";
                string how = placement.Placing.DragPlace ? "끌어서 이어 설치" : "Shift: 연속 설치";
                GUI.Label(area, $"설치 중: {name} · {how} · 우클릭/ESC: 취소{GetHarvestPreview()}{GetPowerWarning()}",
                    center);
            }
        }

        // 주변의 노드를 세는 시설은 가리킨 칸에 지으면 얼마나 생산하는지 알려준다
        private string GetHarvestPreview()
        {
            if (placement.PreviewCell == null
                || !(placement.Placing is ProductionBuildingDefinition facility) || !facility.Harvests) return "";

            float amount = harvest.GetPreview(facility, placement.PreviewCell.Value, out int count);
            string node = facility.Harvest.DisplayName;
            if (count == 0) return $" · <color=#ffc266>주변에 {node} 없음</color>";

            return $" · {node} {count}곳: {facility.DescribeProduction(amount, facility.Interval)}";
        }

        // 가리킨 칸에 마력이 닿지 않으면 알려준다. 지을 수는 있다
        private string GetPowerWarning()
        {
            if (placement.PreviewCell == null || power.IsCovered(placement.PreviewCell.Value)) return "";

            StructureDefinition placing = placement.Placing;
            if (placing.GetPowerSupply(1) > 0) return " · <color=#ff8a80>연결되지 않음</color>";

            return placing.GetPowerUse(1) > 0 ? " · <color=#ff8a80>마력 범위 밖</color>" : "";
        }

        private void DrawCategories()
        {
            GUI.Box(CategoryBarRect, GUIContent.none);
            foreach (BuildCategory category in Categories)
            {
                Rect button = GetCategoryRect(category);
                if (placement.OpenCategory == category) Fill(button, new Color(0.35f, 0.6f, 1f, 0.55f));
                GUI.Box(button, GUIContent.none);
                GUI.Label(button, $"{category.ToLabel()}  ({CategoryKeys[(int)category]})", center);
            }
        }

        private void DrawList(BuildCategory category)
        {
            Rect list = GetListRect();
            GUI.Box(list, GUIContent.none);

            List<StructureDefinition> entries = menu.GetEntries(category);
            if (entries.Count == 0) GUI.Label(list, "아직 건물이 없습니다", center);
            for (int i = 0; i < entries.Count; i++)
            {
                DrawSlot(i, entries[i]);
            }
        }

        private void DrawSlot(int index, StructureDefinition definition)
        {
            Rect slot = GetSlotRect(index);
            if (definition == placement.Placing) Fill(slot, new Color(0.35f, 0.6f, 1f, 0.55f));
            GUI.Box(slot, GUIContent.none);

            bool unlocked = builder.IsUnlocked(definition);
            bool full = builder.IsAtLimit(definition);
            Color previous = GUI.color;
            if (!unlocked || full) GUI.color = new Color(1f, 1f, 1f, 0.5f);

            string key = index < GameInput.SlotCount ? $"{index + 1}  " : "";
            GUI.Label(new Rect(slot.x + 6f, slot.y + 4f, slot.width - 12f, 22f), key + definition.DisplayName, title);

            string detail = !unlocked ? "잠김 · 연구에서 해금"
                : full ? "건설됨"
                : ResourceAmount.Describe(builder.GetCost(definition));
            int use = definition.GetPowerUse(1);
            if (unlocked && !full && use > 0) detail += $" · 마력 {use}";
            if (unlocked && !full && definition.Workers > 0) detail += $" · 일손 {definition.Workers}";
            if (unlocked && !full && definition.Housing > 0) detail += $" · 정원 +{definition.Housing}";
            // 자원이 모자라면 비용을 붉게 보여준다
            if (unlocked && !full && !builder.CanAfford(definition)) GUI.color = new Color(1f, 0.45f, 0.4f);
            GUI.Label(new Rect(slot.x + 6f, slot.y + 27f, slot.width - 12f, 32f), detail, small);
            GUI.color = previous;
        }

        private void DrawSpeed()
        {
            Rect area = GetSpeedRect();
            if (speed.IsFast) Fill(area, new Color(1f, 0.75f, 0.2f, 0.6f));
            GUI.Box(area, GUIContent.none);
            GUI.Label(area, speed.IsFast ? "▶▶ 2배속\n(F)" : "▶ 1배속\n(F)", center);

            Rect stop = GetPauseRect();
            if (speed.IsStopped) Fill(stop, new Color(1f, 0.45f, 0.4f, 0.6f));
            GUI.Box(stop, GUIContent.none);
            GUI.Label(stop, speed.IsStopped ? "계속하기\n(Space)" : "일시정지\n(Space)", center);
        }

        private static void Fill(Rect rect, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        private void EnsureStyles()
        {
            if (title != null) return;

            title = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, wordWrap = false };
            small = new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = true, padding = new RectOffset(0, 0, 0, 0) };
            center = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 12 };
        }
    }
}
