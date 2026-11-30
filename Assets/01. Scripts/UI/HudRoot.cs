using TowerDefense.Controls;
using TowerDefense.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerDefense.UI
{
    /// <summary>
    /// UI Toolkit으로 만든 플레이 화면의 뿌리. 화면 요소를 찾아 주고, 포인터가 화면 위에 있는지 알려준다.
    /// 클릭은 UI Toolkit이 직접 받으며, 그 위의 클릭이 맵에 전달되지 않게 PlacementController가 여기에 묻는다.
    /// 연구 화면처럼 화면 전체를 덮는 것이 열리면 숨긴다.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class HudRoot : MonoBehaviour, IMapOverlay
    {
        [SerializeField] private GameInput input;
        [SerializeField] private GameModeController modeController;
        [SerializeField] private MatchController match;
        [SerializeField] private ResearchPanel researchPanel;
        [SerializeField] private ConstraintPanel constraintPanel;

        private UIDocument document;

        private VisualElement Root => (document != null ? document : document = GetComponent<UIDocument>())
            .rootVisualElement;

        public bool IsVisible => !researchPanel.IsOpen && !constraintPanel.IsOpen;

        /// <summary>
        /// 배치 모드의 버튼이 지금 작동하는지 여부. 선택 화면이 게임을 멈췄거나 판이 끝났으면 작동하지 않는다.
        /// </summary>
        public bool CanControl => modeController.CurrentMode == GameMode.Build && IsVisible && !input.IsMenuOnly
                                  && match.Result == MatchResult.InProgress;

        /// <summary>이름으로 화면 요소를 찾는다. 없으면 오류를 남긴다.</summary>
        public T Find<T>(string elementName) where T : VisualElement
        {
            T element = Root.Q<T>(elementName);
            if (element == null) Debug.LogError($"화면에 '{elementName}' 요소가 없습니다.", this);
            return element;
        }

        public VisualElement Find(string elementName)
        {
            return Find<VisualElement>(elementName);
        }

        public bool IsPointerOver(Vector2 screenPoint)
        {
            return Covers(new Vector2(screenPoint.x, Screen.height - screenPoint.y));
        }

        // UI Toolkit이 클릭을 직접 받으므로 여기서는 할 일이 없다
        public void Click(Vector2 screenPoint) { }

        /// <summary>그 점이 화면의 패널이나 버튼에 가려지는지 확인한다. 화면 좌표(왼쪽 위 기준).</summary>
        public bool Covers(Vector2 guiPoint)
        {
            IPanel panel = Root?.panel;
            if (panel == null || !IsVisible) return false;

            return panel.Pick(RuntimePanelUtils.ScreenToPanel(panel, guiPoint)) != null;
        }

        /// <summary>화면 요소가 차지하는 영역. 화면 좌표(왼쪽 위 기준, 픽셀). 아직 배치되지 않았으면 빈 영역.</summary>
        public Rect GetScreenRect(VisualElement element)
        {
            IPanel panel = Root?.panel;
            if (panel == null || element == null) return default;

            Rect bounds = element.worldBound;
            if (float.IsNaN(bounds.width) || bounds.width <= 0f) return default;

            // 화면에서 1만큼 움직일 때 패널에서 움직이는 크기로 화면의 배율을 구한다
            float scale = (RuntimePanelUtils.ScreenToPanel(panel, Vector2.right).x
                           - RuntimePanelUtils.ScreenToPanel(panel, Vector2.zero).x);
            return new Rect(bounds.x / scale, bounds.y / scale, bounds.width / scale, bounds.height / scale);
        }

        private void Start()
        {
            // 빈 곳의 클릭은 맵이 받는다
            Root.pickingMode = PickingMode.Ignore;
        }

        private void Update()
        {
            Show(Find("hud"), IsVisible);
            // 판이 끝나면 결과 화면이 가운데 위를 쓴다
            Show(Find("top-center"), match.Result == MatchResult.InProgress);
        }

        /// <summary>요소를 보이거나 숨긴다.</summary>
        public static void Show(VisualElement element, bool shown)
        {
            element?.EnableInClassList("hidden", !shown);
        }
    }
}
