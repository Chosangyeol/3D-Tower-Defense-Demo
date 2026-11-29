using System.Collections.Generic;
using TowerDefense.Buildings;
using TowerDefense.Combat;
using TowerDefense.Economy;
using TowerDefense.Placement;
using TowerDefense.Population;
using TowerDefense.Structures;
using UnityEngine;

namespace TowerDefense.UI
{
    /// <summary>
    /// 프로토타입용 임시 설치물 창. 타워·건물을 선택하면 하단에 뜨며, "정보" 탭과 기능 탭, 제거 버튼이 있다.
    /// 다친 설치물은 제거 버튼 옆에 수리 버튼이 나온다. 부착물을 붙일 수 있는 건물은 레벨업 버튼 위에 부착 버튼이 나온다.
    /// 정보 탭에서는 설명(타워는 능력치)을 보여주고, 레벨이 있는 건물은 레벨업한다.
    /// 벽 위에 타워가 있으면 탭 왼쪽의 버튼으로 타워와 벽의 창을 오간다.
    /// 일손이 필요한 시설은 정보 탭 아래에서 켜고 끈다.
    /// </summary>
    public class StructureWindow : MonoBehaviour, IMapOverlay
    {
        private const float Width = 460f;
        private const float Height = 212f;
        private const float Gap = 6f;
        private const float TabWidth = 76f;
        private const float HeaderHeight = 36f;
        private const float ButtonHeight = 28f;
        private const float SwitchWidth = 112f;
        // 레벨업 버튼과 나란히 놓일 때 켜고 끄는 버튼의 비율
        private const float WorkFill = 0.28f;

        [SerializeField] private PlacementController placement;
        [SerializeField] private StructureBuilder builder;
        [SerializeField] private BuildBar bar;
        [SerializeField] private PopulationSystem population;
        [Tooltip("정보 탭 다음에 붙는 기능 탭")]
        [SerializeField] private StructureTab[] tabs = new StructureTab[0];

        private Structure shown;
        private int tab;
        private GUIStyle title;
        private GUIStyle small;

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

        private Rect Window => new Rect((Screen.width - Width) * 0.5f, bar.Top - Height - Gap, Width, Height);

        /// <summary>탭의 내용 영역. GUI 좌표(왼쪽 위 기준).</summary>
        public Rect GetContentRect()
        {
            Rect window = Window;
            // 아래에는 제거 버튼이 있다
            return new Rect(window.x + 8f, window.y + HeaderHeight, window.width - 16f,
                window.height - HeaderHeight - ButtonHeight - Gap * 2f);
        }

        /// <summary>탭 버튼 영역. 0은 정보 탭. GUI 좌표.</summary>
        public Rect GetTabRect(int index)
        {
            Rect window = Window;
            int count = 1 + GetFunctionTabs().Count;
            float x = window.xMax - 8f - (TabWidth + 4f) * (count - index) + 4f;
            return new Rect(x, window.y + 6f, TabWidth, 24f);
        }

        /// <summary>같은 칸의 벽이나 위의 타워로 바꾸는 버튼 영역. 바꿀 것이 없으면 빈 영역. GUI 좌표.</summary>
        public Rect GetSwitchRect()
        {
            if (GetLinked() == null) return default;

            Rect first = GetTabRect(0);
            return new Rect(first.x - SwitchWidth - 4f, first.y, SwitchWidth, first.height);
        }

        // 선택한 것이 받치고 있는 것이나, 선택한 것을 받치는 것
        private Structure GetLinked()
        {
            Structure selected = placement.Selected;
            if (selected == null) return null;

            return selected.Rider != null ? selected.Rider : selected.Support;
        }

        /// <summary>제거 버튼 영역. 다친 설치물은 오른쪽 절반. GUI 좌표.</summary>
        public Rect GetRemoveRect()
        {
            Rect row = BottomRow;
            if (!CanRepair) return row;

            return new Rect(row.center.x + 2f, row.y, row.width * 0.5f - 2f, row.height);
        }

        /// <summary>수리 버튼 영역. 온전하면 빈 영역. GUI 좌표.</summary>
        public Rect GetRepairRect()
        {
            Rect row = BottomRow;
            return CanRepair ? new Rect(row.x, row.y, row.width * 0.5f - 2f, row.height) : default;
        }

        private Rect BottomRow
        {
            get
            {
                Rect window = Window;
                return new Rect(window.x + 8f, window.yMax - ButtonHeight - Gap, window.width - 16f, ButtonHeight);
            }
        }

        private bool CanRepair => placement.Selected != null && placement.Selected.IsDamaged;

        /// <summary>레벨업 버튼 영역. 정보 탭의 아래쪽. 일손이 필요한 건물은 오른쪽 부분. GUI 좌표.</summary>
        public Rect GetLevelUpRect()
        {
            Rect row = InfoRow;
            if (placement.Selected == null || placement.Selected.Workers <= 0) return row;

            float taken = row.width * WorkFill + 4f;
            return new Rect(row.x + taken, row.y, row.width - taken, row.height);
        }

        /// <summary>켜고 끄는 버튼 영역. 일손이 필요 없으면 빈 영역. GUI 좌표.</summary>
        public Rect GetWorkRect()
        {
            Structure selected = placement.Selected;
            if (selected == null || selected.Workers <= 0) return default;

            Rect row = InfoRow;
            bool leveled = selected is Building building && building.Definition.MaxLevel > 1;
            return leveled ? new Rect(row.x, row.y, row.width * WorkFill, row.height) : row;
        }

        // 정보 탭의 맨 아래 버튼 줄
        private Rect InfoRow
        {
            get
            {
                Rect content = GetContentRect();
                return new Rect(content.x, content.yMax - ButtonHeight, content.width, ButtonHeight);
            }
        }

        /// <summary>부착 버튼 영역. 건물 데이터의 부착물 순서다. 붙였거나 붙일 것이 없으면 빈 영역. GUI 좌표.</summary>
        public Rect GetAttachRect(int index)
        {
            if (!(placement.Selected is Building building) || building.Attachment != null) return default;

            int count = building.Definition.Attachments.Count;
            if (index < 0 || index >= count) return default;

            Rect levelUp = GetLevelUpRect();
            float width = (levelUp.width - 4f * (count - 1)) / count;
            return new Rect(levelUp.x + (width + 4f) * index, levelUp.y - ButtonHeight - 4f, width, ButtonHeight);
        }

        public bool IsPointerOver(Vector2 screenPoint)
        {
            return IsVisible && Window.Contains(ToGui(screenPoint));
        }

        public void Click(Vector2 screenPoint)
        {
            if (!IsVisible) return;

            Sync();
            Vector2 point = ToGui(screenPoint);
            if (GetRemoveRect().Contains(point))
            {
                placement.RemoveSelected();
                return;
            }
            if (GetRepairRect().Contains(point))
            {
                builder.TryRepair(shown);
                return;
            }
            if (GetSwitchRect().Contains(point))
            {
                placement.Select(GetLinked());
                return;
            }

            List<StructureTab> functions = GetFunctionTabs();
            for (int i = 0; i <= functions.Count; i++)
            {
                if (!GetTabRect(i).Contains(point)) continue;

                tab = i;
                return;
            }

            if (tab > 0)
            {
                functions[tab - 1].Click(point, GetContentRect(), shown);
                return;
            }
            if (GetWorkRect().Contains(point))
            {
                population.SetSwitchedOff(shown, !shown.IsSwitchedOff);
                return;
            }
            if (!(shown is Building building)) return;

            if (building.Definition.MaxLevel > 1 && GetLevelUpRect().Contains(point))
            {
                builder.TryLevelUp(building);
                return;
            }
            for (int i = 0; i < building.Definition.Attachments.Count; i++)
            {
                if (!GetAttachRect(i).Contains(point)) continue;

                builder.TryAttach(building, building.Definition.Attachments[i]);
                return;
            }
        }

        private static Vector2 ToGui(Vector2 screenPoint)
        {
            return new Vector2(screenPoint.x, Screen.height - screenPoint.y);
        }

        // 선택이 풀린 것도 알아야, 같은 설치물을 다시 선택했을 때 정보 탭부터 보여줄 수 있다
        private void Update()
        {
            Sync();
        }

        // 선택이 바뀌면 정보 탭부터 보여준다
        private void Sync()
        {
            if (shown == placement.Selected) return;

            shown = placement.Selected;
            tab = 0;
        }

        private List<StructureTab> GetFunctionTabs()
        {
            var result = new List<StructureTab>();
            foreach (StructureTab candidate in tabs)
            {
                if (candidate != null && candidate.AppliesTo(placement.Selected)) result.Add(candidate);
            }
            return result;
        }

        private void OnGUI()
        {
            if (!IsVisible) return;

            Sync();
            EnsureStyles();
            Rect window = Window;
            GUI.Box(window, GUIContent.none);
            GUI.Box(window, GUIContent.none);

            GUI.Label(new Rect(window.x + 8f, window.y + 6f, window.width * 0.55f, 24f), GetTitle(), title);
            Structure linked = GetLinked();
            if (linked != null) GUI.Box(GetSwitchRect(), $"{linked.Definition.DisplayName} 보기", GUI.skin.button);

            List<StructureTab> functions = GetFunctionTabs();
            for (int i = 0; i <= functions.Count; i++)
            {
                Rect button = GetTabRect(i);
                if (i == tab) Fill(button, new Color(0.35f, 0.6f, 1f, 0.55f));
                GUI.Box(button, i == 0 ? "정보" : functions[i - 1].Title, GUI.skin.button);
            }

            if (tab > 0) functions[tab - 1].Draw(GetContentRect(), shown, small);
            else DrawInfo();

            string refund = ResourceAmount.Describe(builder.GetRefund(shown));
            // 수리 버튼과 나란히 놓일 때는 글자가 잘리지 않게 줄인다
            string remove = shown.Rider == null ? $"제거 (환급: {refund})"
                : CanRepair ? $"함께 제거 ({refund})"
                : $"타워와 함께 제거 (환급: {refund})";
            GUI.Box(GetRemoveRect(), remove, GUI.skin.button);
            if (!shown.IsDamaged) return;

            bool affordable = builder.CanAffordRepair(shown);
            string repair = ResourceAmount.Describe(builder.GetRepairCost(shown));
            bool canClick = GUI.enabled;
            GUI.enabled = affordable;
            GUI.Box(GetRepairRect(), affordable ? $"수리 ({repair})" : $"수리 · 자원 부족 ({repair})", GUI.skin.button);
            GUI.enabled = canClick;
        }

        // 벽 위의 타워는 피해를 받지 않으므로 받치는 벽의 체력을 보여준다
        private string GetTitle()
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
            return $"{name}  ·  {label} {Mathf.CeilToInt(health.Current)}/{Mathf.CeilToInt(health.Max)}";
        }

        private void DrawInfo()
        {
            string description = shown.Describe();
            string state = shown.DescribePower();
            string work = shown.DescribeWork();
            if (work.Length > 0) state += state.Length > 0 ? $" · {work}" : work;
            if (state.Length > 0) description += $"\n{state}";
            GUI.Label(GetContentRect(), description, small);
            if (shown.Workers > 0)
            {
                GUI.Box(GetWorkRect(), shown.IsSwitchedOff ? "켜기" : "끄기", GUI.skin.button);
            }

            if (!(shown is Building building)) return;

            DrawAttachments(building);
            if (building.Definition.MaxLevel <= 1) return;

            string label = "최고 레벨";
            bool available = false;
            if (!building.IsMaxLevel)
            {
                var cost = building.Definition.GetLevelUpCost(building.Level + 1);
                bool unlocked = builder.CanRaiseLevel(building);
                available = unlocked && builder.CanAffordLevelUp(building);
                label = !unlocked ? "레벨업 · 연구 필요"
                    : available ? $"레벨업 ({ResourceAmount.Describe(cost)})"
                    : $"레벨업 · 자원 부족 ({ResourceAmount.Describe(cost)})";
            }

            bool enabled = GUI.enabled;
            GUI.enabled = available;
            GUI.Box(GetLevelUpRect(), label, GUI.skin.button);
            GUI.enabled = enabled;
        }

        private void DrawAttachments(Building building)
        {
            if (building.Attachment != null) return;

            for (int i = 0; i < building.Definition.Attachments.Count; i++)
            {
                AttachmentDefinition attachment = building.Definition.Attachments[i];
                if (attachment == null) continue;

                bool unlocked = builder.CanAttach(building, attachment);
                bool available = unlocked && builder.CanAffordAttachment(attachment);
                string label = !unlocked ? $"{attachment.DisplayName} · 연구 필요"
                    : available ? $"{attachment.DisplayName} 부착 ({ResourceAmount.Describe(attachment.Cost)})"
                    : $"{attachment.DisplayName} · 자원 부족 ({ResourceAmount.Describe(attachment.Cost)})";
                bool enabled = GUI.enabled;
                GUI.enabled = available;
                GUI.Box(GetAttachRect(i), label, GUI.skin.button);
                GUI.enabled = enabled;
            }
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
            small = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true, padding = new RectOffset(0, 0, 0, 0) };
        }
    }
}
