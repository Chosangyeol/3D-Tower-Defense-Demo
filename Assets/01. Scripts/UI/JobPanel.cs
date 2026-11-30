using System.Collections.Generic;
using TowerDefense.Controls;
using TowerDefense.Economy;
using TowerDefense.Game;
using TowerDefense.Population;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TowerDefense.UI
{
    /// <summary>
    /// 프로토타입용 임시 일자리 창. 연구 버튼 아래의 버튼이나 단축키로 열며, 주민을 먼저 보낼 자원의 순서와
    /// 가공 시설이 쓰지 않고 남길 원자재의 양을 바꾼다.
    /// 맵을 가리지 않는 작은 창이라 연 채로 설치할 수 있다. 정식 UI가 생기면 교체한다.
    /// </summary>
    public class JobPanel : MonoBehaviour, IMapOverlay
    {
        private const float ButtonHeight = 36f;
        private const float Width = 280f;
        private const float RowHeight = 30f;
        private const float ArrowWidth = 30f;
        private const float Padding = 8f;

        [SerializeField] private GameInput input;
        [SerializeField] private GameModeController modeController;
        [SerializeField] private PopulationSystem population;
        [SerializeField] private GameSetup setup;
        [SerializeField] private ResourceWallet wallet;
        [SerializeField] private ResearchButton researchButton;
        [SerializeField] private ResearchPanel researchPanel;
        [SerializeField] private ConstraintPanel constraintPanel;

        private GUIStyle label;

        public bool IsOpen { get; private set; }

        public bool IsVisible =>
            modeController.CurrentMode == GameMode.Build && !researchPanel.IsOpen && !constraintPanel.IsOpen;

        /// <summary>여닫는 버튼의 영역. GUI 좌표(왼쪽 위 기준).</summary>
        public Rect GetButtonRect()
        {
            Rect research = researchButton.GetRect();
            return new Rect(research.x, research.yMax + 6f, research.width, ButtonHeight);
        }

        /// <summary>연 창의 영역. 닫혀 있으면 빈 영역. GUI 좌표.</summary>
        public Rect GetPanelRect()
        {
            if (!IsOpen) return default;

            Rect button = GetButtonRect();
            int rows = population.JobOrder.Count + 1;
            if (Reserves.Count > 0) rows += Reserves.Count + 1;
            float height = RowHeight * rows + Padding * 2f;
            return new Rect(button.x, button.yMax + 6f, Width, height);
        }

        /// <summary>순서의 index번째 줄을 앞으로 올리는 버튼 영역. GUI 좌표.</summary>
        public Rect GetUpRect(int index)
        {
            Rect row = GetRowRect(index);
            return new Rect(row.xMax - ArrowWidth * 2f - 4f, row.y + 2f, ArrowWidth, row.height - 4f);
        }

        /// <summary>순서의 index번째 줄을 뒤로 내리는 버튼 영역. GUI 좌표.</summary>
        public Rect GetDownRect(int index)
        {
            Rect row = GetRowRect(index);
            return new Rect(row.xMax - ArrowWidth, row.y + 2f, ArrowWidth, row.height - 4f);
        }

        /// <summary>index번째 남길 양을 줄이는 버튼 영역. GUI 좌표.</summary>
        public Rect GetLessRect(int index)
        {
            return GetUpRect(GetReserveRow(index));
        }

        /// <summary>index번째 남길 양을 늘리는 버튼 영역. GUI 좌표.</summary>
        public Rect GetMoreRect(int index)
        {
            return GetDownRect(GetReserveRow(index));
        }

        private IReadOnlyList<ResourceAmount> Reserves => setup.Map.ProcessingReserves;

        // 남길 양의 줄은 일자리 순서와 안내 한 줄 아래에 있다
        private int GetReserveRow(int index)
        {
            return population.JobOrder.Count + 1 + index;
        }

        public void SetOpen(bool open)
        {
            IsOpen = open && IsVisible;
        }

        public bool IsPointerOver(Vector2 screenPoint)
        {
            if (!IsVisible) return false;

            Vector2 point = ToGui(screenPoint);
            return GetButtonRect().Contains(point) || GetPanelRect().Contains(point);
        }

        public void Click(Vector2 screenPoint)
        {
            if (!IsVisible) return;

            Vector2 point = ToGui(screenPoint);
            if (GetButtonRect().Contains(point))
            {
                SetOpen(!IsOpen);
                return;
            }
            if (!IsOpen) return;

            for (int i = 0; i < Reserves.Count; i++)
            {
                int step = GetLessRect(i).Contains(point) ? -1 : GetMoreRect(i).Contains(point) ? 1 : 0;
                if (step == 0) continue;

                ResourceDefinition kept = Reserves[i].resource;
                wallet.SetReserve(kept, wallet.GetReserve(kept) + step * setup.Map.ReserveStep);
                return;
            }
            for (int i = 0; i < population.JobOrder.Count; i++)
            {
                if (GetUpRect(i).Contains(point))
                {
                    population.MoveJob(population.JobOrder[i], -1);
                    return;
                }
                if (!GetDownRect(i).Contains(point)) continue;

                population.MoveJob(population.JobOrder[i], 1);
                return;
            }
        }

        private Rect GetRowRect(int index)
        {
            Rect panel = GetPanelRect();
            return new Rect(panel.x + Padding, panel.y + Padding + RowHeight * (index + 1),
                panel.width - Padding * 2f, RowHeight);
        }

        private static Vector2 ToGui(Vector2 screenPoint)
        {
            return new Vector2(screenPoint.x, Screen.height - screenPoint.y);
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

        private void OnGUI()
        {
            if (!IsVisible) return;

            label ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, wordWrap = false };
            GUI.Box(GetButtonRect(), IsOpen ? "일자리 닫기 (J)" : "일자리 (J)", GUI.skin.button);
            if (!IsOpen) return;

            Rect panel = GetPanelRect();
            GUI.Box(panel, GUIContent.none);
            GUI.Box(panel, GUIContent.none);
            GUI.Label(new Rect(panel.x + Padding, panel.y + Padding, panel.width - Padding * 2f, RowHeight),
                "위에 있는 곳부터 주민이 일합니다", label);
            for (int i = 0; i < population.JobOrder.Count; i++)
            {
                ResourceDefinition product = population.JobOrder[i];
                population.GetJobs(product, out int workers, out int required);
                Rect row = GetRowRect(i);
                GUI.Label(row, $"{i + 1}. {product.DisplayName}  ·  일손 {workers}/{required}", label);

                bool enabled = GUI.enabled;
                GUI.enabled = i > 0;
                GUI.Box(GetUpRect(i), "▲", GUI.skin.button);
                GUI.enabled = i < population.JobOrder.Count - 1;
                GUI.Box(GetDownRect(i), "▼", GUI.skin.button);
                GUI.enabled = enabled;
            }
            DrawReserves();
        }

        private void DrawReserves()
        {
            if (Reserves.Count == 0) return;

            GUI.Label(GetRowRect(population.JobOrder.Count), "가공에 쓰지 않고 남길 양", label);
            for (int i = 0; i < Reserves.Count; i++)
            {
                ResourceDefinition kept = Reserves[i].resource;
                int amount = wallet.GetReserve(kept);
                GUI.Label(GetRowRect(GetReserveRow(i)), $"{kept.DisplayName}  {amount}", label);

                bool enabled = GUI.enabled;
                GUI.enabled = amount > 0;
                GUI.Box(GetLessRect(i), "−", GUI.skin.button);
                GUI.enabled = enabled;
                GUI.Box(GetMoreRect(i), "+", GUI.skin.button);
            }
        }
    }
}
