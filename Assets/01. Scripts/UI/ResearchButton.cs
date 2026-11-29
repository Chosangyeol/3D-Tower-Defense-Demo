using TowerDefense.Base;
using TowerDefense.Game;
using TowerDefense.Upgrades;
using UnityEngine;

namespace TowerDefense.UI
{
    /// <summary>
    /// 프로토타입용 임시 연구 버튼. 탑뷰의 왼쪽 안내 아래에 있으며, 연구소가 있어야 눌린다.
    /// </summary>
    public class ResearchButton : MonoBehaviour, IMapOverlay
    {
        // 화면 가장자리 스크롤 영역에 걸치지 않게 띄운다
        private const float Left = 16f;
        private const float Width = 180f;
        private const float Height = 36f;

        [SerializeField] private GameModeController modeController;
        [SerializeField] private DebugHud hud;
        [SerializeField] private ResearchState research;
        [SerializeField] private ResearchPanel panel;
        [SerializeField] private ConstraintPanel constraintPanel;
        [SerializeField] private BaseSelector baseSelector;

        public bool IsVisible =>
            modeController.CurrentMode == GameMode.Build && !panel.IsOpen && !constraintPanel.IsOpen
            && !baseSelector.IsSelecting;

        /// <summary>버튼 영역. GUI 좌표(왼쪽 위 기준).</summary>
        public Rect GetRect()
        {
            return new Rect(Left, hud.Bottom + 8f, Width, Height);
        }

        public bool IsPointerOver(Vector2 screenPoint)
        {
            return IsVisible && GetRect().Contains(new Vector2(screenPoint.x, Screen.height - screenPoint.y));
        }

        public void Click(Vector2 screenPoint)
        {
            if (IsPointerOver(screenPoint)) panel.SetOpen(true);
        }

        private void OnGUI()
        {
            if (!IsVisible) return;

            bool enabled = GUI.enabled;
            GUI.enabled = research.HasLab;
            GUI.Box(GetRect(), research.HasLab ? "연구 (U)" : "연구 · 연구소 필요", GUI.skin.button);
            GUI.enabled = enabled;
        }
    }
}
