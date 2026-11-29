using TowerDefense.Controls;
using TowerDefense.Economy;
using TowerDefense.Game;
using TowerDefense.Placement;
using TowerDefense.Structures;
using UnityEngine;

namespace TowerDefense.UI
{
    /// <summary>
    /// 프로토타입용 임시 하단 설치 막대와 배속 버튼. 설치 목록은 종류(타워, 건물)가 바뀌는 곳에 구분선을 둔다.
    /// 정식 UI가 생기면 교체한다.
    /// </summary>
    public class BuildBar : MonoBehaviour, IMapOverlay
    {
        private const float SlotWidth = 180f;
        private const float SlotHeight = 52f;
        private const float Gap = 6f;
        private const float DividerGap = 14f;
        private const float Padding = 6f;
        // 화면 가장자리 스크롤 영역에 막대가 걸치지 않도록 띄운다
        private const float Margin = 16f;
        private const float HintWidth = 460f;
        private const float HintHeight = 24f;
        private const float SpeedWidth = 90f;

        [SerializeField] private GameModeController modeController;
        [SerializeField] private BuildMenu menu;
        [SerializeField] private StructureBuilder builder;
        [SerializeField] private PlacementController placement;
        [SerializeField] private ResearchPanel researchPanel;
        [SerializeField] private ConstraintPanel constraintPanel;
        [SerializeField] private GameSpeed speed;

        private GUIStyle title;
        private GUIStyle small;
        private GUIStyle hint;

        public bool IsVisible =>
            modeController.CurrentMode == GameMode.Build && !researchPanel.IsOpen && !constraintPanel.IsOpen;

        /// <summary>막대의 위쪽 끝. GUI 좌표.</summary>
        public float Top => BarRect.y;

        // 칸이 많으면 오른쪽의 배속 버튼 자리를 남기고 화면 폭에 맞춰 좁힌다
        private float Width
        {
            get
            {
                float available = Screen.width - (Margin + SpeedWidth + Gap) * 2f - Padding * 2f
                                  - DividerGap * CountDividers(menu.Entries.Count - 1);
                return Mathf.Min(SlotWidth, available / Mathf.Max(menu.Entries.Count, 1) - Gap);
            }
        }

        private Rect BarRect
        {
            get
            {
                int count = menu.Entries.Count;
                float width = Width * count + Gap * Mathf.Max(count - 1, 0)
                              + DividerGap * CountDividers(count - 1) + Padding * 2f;
                float height = SlotHeight + Padding * 2f;
                return new Rect((Screen.width - width) * 0.5f, Screen.height - height - Margin, width, height);
            }
        }

        /// <summary>설치 목록 칸의 영역. GUI 좌표(왼쪽 위 기준).</summary>
        public Rect GetSlotRect(int index)
        {
            Rect bar = BarRect;
            float width = Width;
            float x = bar.x + Padding + (width + Gap) * index + DividerGap * CountDividers(index);
            return new Rect(x, bar.y + Padding, width, SlotHeight);
        }

        /// <summary>배속 버튼 영역. GUI 좌표.</summary>
        public Rect GetSpeedRect()
        {
            Rect bar = BarRect;
            return new Rect(bar.xMax + Gap, bar.y, SpeedWidth, bar.height);
        }

        public bool IsPointerOver(Vector2 screenPoint)
        {
            if (!IsVisible) return false;

            Vector2 point = ToGui(screenPoint);
            return BarRect.Contains(point) || GetSpeedRect().Contains(point);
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
            for (int i = 0; i < menu.Entries.Count; i++)
            {
                if (!GetSlotRect(i).Contains(point)) continue;

                placement.TogglePlacing(menu.Entries[i]);
                return;
            }
        }

        private static Vector2 ToGui(Vector2 screenPoint)
        {
            return new Vector2(screenPoint.x, Screen.height - screenPoint.y);
        }

        // 해당 칸까지 설치물의 종류가 바뀐 횟수
        private int CountDividers(int index)
        {
            int count = 0;
            for (int i = 1; i <= index && i < menu.Entries.Count; i++)
            {
                if (IsNewKind(i)) count++;
            }
            return count;
        }

        private bool IsNewKind(int index)
        {
            StructureDefinition previous = menu.Entries[index - 1];
            StructureDefinition current = menu.Entries[index];
            return previous != null && current != null && previous.GetType() != current.GetType();
        }

        private void OnGUI()
        {
            if (!IsVisible) return;

            EnsureStyles();
            GUI.Box(BarRect, GUIContent.none);
            for (int i = 0; i < menu.Entries.Count; i++)
            {
                if (i > 0 && IsNewKind(i))
                {
                    Rect slot = GetSlotRect(i);
                    float x = slot.x - (Gap + DividerGap) * 0.5f - 1f;
                    Fill(new Rect(x, slot.y + 4f, 2f, slot.height - 8f), new Color(1f, 1f, 1f, 0.5f));
                }
                DrawSlot(i, menu.Entries[i]);
            }

            DrawSpeed();

            if (placement.Selected == null && placement.Placing != null)
            {
                var area = new Rect((Screen.width - HintWidth) * 0.5f, BarRect.y - HintHeight - Gap, HintWidth, HintHeight);
                GUI.Box(area, GUIContent.none);
                GUI.Label(area, $"설치 중: {placement.Placing.DisplayName} · Shift: 연속 설치 · 우클릭/ESC: 취소", hint);
            }
        }

        private void DrawSlot(int index, StructureDefinition definition)
        {
            if (definition == null) return;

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
            // 자원이 모자라면 비용을 붉게 보여준다
            if (unlocked && !full && !builder.CanAfford(definition)) GUI.color = new Color(1f, 0.45f, 0.4f);
            GUI.Label(new Rect(slot.x + 6f, slot.y + 28f, slot.width - 12f, 20f), detail, small);
            GUI.color = previous;
        }

        private void DrawSpeed()
        {
            Rect area = GetSpeedRect();
            if (speed.IsFast) Fill(area, new Color(1f, 0.75f, 0.2f, 0.6f));
            GUI.Box(area, GUIContent.none);
            GUI.Label(area, speed.IsFast ? "▶▶ 2배속\n(F)" : "▶ 1배속\n(F)", hint);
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
            hint = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 12 };
        }
    }
}
