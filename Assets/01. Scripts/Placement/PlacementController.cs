using System;
using System.Collections.Generic;
using TowerDefense.Base;
using TowerDefense.Controls;
using TowerDefense.Game;
using TowerDefense.Grid;
using TowerDefense.Structures;
using TowerDefense.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TowerDefense.Placement
{
    /// <summary>
    /// 배치 모드의 조작 흐름. 평소에는 설치한 것을 클릭해 선택한다. 하단 막대에서 분류를 펼친 뒤
    /// 칸이나 숫자 키로 설치 모드에 들어간다.
    /// 설치 모드에서는 가리킨 칸에 미리보기를 보여주며, 설치하면 설치 모드가 풀린다 (연속 설치 키를 누르면 유지).
    /// 벽처럼 이어 짓는 것은 누른 채 끌면 지나는 칸에 설치하고, 손을 떼면 설치 모드가 풀린다.
    /// 타워와 건물처럼 설치물이면 모두 같은 흐름을 쓴다. 판을 시작해 기지를 놓기 전에는 클릭을 기지 선택에 넘긴다.
    /// </summary>
    public class PlacementController : MonoBehaviour
    {
        [SerializeField] private GameInput input;
        [SerializeField] private GameModeController modeController;
        [SerializeField] private BuildGrid grid;
        [SerializeField] private Camera viewCamera;
        [SerializeField] private BuildMenu menu;
        [SerializeField] private StructureBuilder builder;
        [SerializeField] private PlacementPreview preview;
        [SerializeField] private BuildBar bar;
        [SerializeField] private StructureWindow window;
        [SerializeField] private ResearchButton researchButton;
        [SerializeField] private ResearchPanel researchPanel;
        [SerializeField] private ConstraintPanel constraintPanel;
        [SerializeField] private JobPanel jobPanel;
        [SerializeField] private BaseSelector baseSelector;
        [SerializeField] private Minimap minimap;

        private static readonly BuildCategory[] Categories =
            { BuildCategory.Basic, BuildCategory.Tower, BuildCategory.Special };

        // 끌어서 설치하는 중의 상태
        private StructureDefinition dragging;
        private Vector2Int dragCell;
        private bool dragPlaced;

        /// <summary>설치하려고 고른 것. 설치 모드가 아니면 null.</summary>
        public StructureDefinition Placing { get; private set; }
        /// <summary>선택한 설치물. 없으면 null.</summary>
        public Structure Selected { get; private set; }
        /// <summary>설치 모드에서 미리보기를 보여주는 칸. 없으면 null.</summary>
        public Vector2Int? PreviewCell { get; private set; }
        /// <summary>설치 막대에서 펼친 분류. 접혀 있으면 null.</summary>
        public BuildCategory? OpenCategory { get; private set; }

        /// <summary>설치 모드에 들어간다. 해금했고 설치 수 제한에 걸리지 않은 것만 고를 수 있다.</summary>
        public bool BeginPlacing(StructureDefinition definition)
        {
            if (modeController.CurrentMode != GameMode.Build || constraintPanel.IsOpen || baseSelector.IsSelecting)
            {
                return false;
            }
            if (definition == null || definition.Prefab == null || !builder.IsUnlocked(definition)
                || builder.IsAtLimit(definition)) return false;

            researchPanel.SetOpen(false);
            Selected = null;
            OpenCategory = definition.Category;
            Placing = definition;
            return true;
        }

        /// <summary>분류를 펼치거나, 펼친 분류를 다시 고르면 접는다. 설치 모드와 선택은 끝낸다.</summary>
        public void ToggleCategory(BuildCategory category)
        {
            if (modeController.CurrentMode != GameMode.Build || constraintPanel.IsOpen || baseSelector.IsSelecting) return;

            researchPanel.SetOpen(false);
            bool close = OpenCategory == category;
            Clear();
            if (!close) OpenCategory = category;
        }

        /// <summary>설치 모드에 들어가거나, 같은 것을 다시 고르면 설치 모드를 끝낸다.</summary>
        public void TogglePlacing(StructureDefinition definition)
        {
            if (definition != null && definition == Placing) Placing = null;
            else BeginPlacing(definition);
        }

        /// <summary>한 단계 되돌린다: 설치 모드를 끝내고, 아니면 선택을 풀고, 아니면 펼친 분류를 접는다.</summary>
        public void Back()
        {
            if (Placing != null) Placing = null;
            else if (Selected != null) Selected = null;
            else OpenCategory = null;
        }

        /// <summary>설치 모드와 선택을 끝내고 분류를 접는다.</summary>
        public void Clear()
        {
            dragging = null;
            Placing = null;
            Selected = null;
            OpenCategory = null;
        }

        /// <summary>선택한 설치물을 제거하고 환급받는다.</summary>
        public bool RemoveSelected()
        {
            if (Selected == null || !builder.TryRemove(Selected)) return false;

            Selected = null;
            return true;
        }

        /// <summary>선택을 다른 설치물로 바꾼다. 같은 칸의 벽과 그 위의 타워를 오갈 때 쓴다.</summary>
        public void Select(Structure structure)
        {
            if (Selected != null && structure != null) Selected = structure;
        }

        private void OnEnable()
        {
            for (int i = 0; i < GameInput.SlotCount; i++)
            {
                input.Slot(i).performed += OnSlot;
            }
            foreach (BuildCategory category in Categories)
            {
                input.Category(category).performed += OnCategory;
            }
            modeController.ModeChanged += OnModeChanged;
        }

        private void OnDisable()
        {
            for (int i = 0; i < GameInput.SlotCount; i++)
            {
                input.Slot(i).performed -= OnSlot;
            }
            foreach (BuildCategory category in Categories)
            {
                input.Category(category).performed -= OnCategory;
            }
            modeController.ModeChanged -= OnModeChanged;
            Clear();
            if (preview != null) preview.Hide();
        }

        // 숫자 키는 펼친 분류의 칸을 고른다
        private void OnSlot(InputAction.CallbackContext context)
        {
            if (OpenCategory == null) return;

            List<StructureDefinition> entries = menu.GetEntries(OpenCategory.Value);
            for (int i = 0; i < GameInput.SlotCount && i < entries.Count; i++)
            {
                if (input.Slot(i) == context.action) TogglePlacing(entries[i]);
            }
        }

        private void OnCategory(InputAction.CallbackContext context)
        {
            foreach (BuildCategory category in Categories)
            {
                if (input.Category(category) == context.action) ToggleCategory(category);
            }
        }

        private void OnModeChanged(GameMode mode)
        {
            Clear();
        }

        // 화면과 맵의 클릭을 한곳에서 처리해, 한 번의 클릭이 양쪽에 전달되지 않게 한다
        private void Update()
        {
            PreviewCell = null;
            if (modeController.CurrentMode != GameMode.Build)
            {
                preview.Hide();
                return;
            }

            // 연구 화면을 열면 모두 접는다. 다른 선택 화면이 열린 동안에는 상태를 그대로 둔다
            if (researchPanel.IsOpen) Clear();
            if (input.IsMenuOnly || researchPanel.IsOpen || constraintPanel.IsOpen)
            {
                preview.Hide();
                baseSelector.Hide();
                return;
            }

            if (input.Cancel.WasPressedThisFrame()) Back();
            // 화면 위나 맵 밖에서 손을 떼도 끌기를 끝낸다
            if (dragging != null && (dragging != Placing || !input.Place.IsPressed())) EndDrag();

            Vector2 pointer = input.Point.ReadValue<Vector2>();
            bool pressed = input.Place.WasPressedThisFrame();

            IMapOverlay overlay = FindOverlay(pointer);
            if (overlay != null)
            {
                if (pressed) overlay.Click(pointer);
                ShowSelected();
                return;
            }

            bool onGrid = TryGetPointedCell(pointer, out Vector2Int cell);
            if (baseSelector.IsSelecting)
            {
                baseSelector.Point(onGrid, cell, pressed);
                return;
            }
            if (Placing != null) UpdatePlacing(onGrid, cell, pressed);
            else UpdateSelecting(onGrid, cell, pressed);
        }

        private IMapOverlay FindOverlay(Vector2 pointer)
        {
            if (window.IsPointerOver(pointer)) return window;
            if (bar.IsPointerOver(pointer)) return bar;
            if (jobPanel.IsPointerOver(pointer)) return jobPanel;
            if (minimap.IsPointerOver(pointer)) return minimap;
            return researchButton.IsPointerOver(pointer) ? (IMapOverlay)researchButton : null;
        }

        private void UpdatePlacing(bool onGrid, Vector2Int cell, bool pressed)
        {
            if (!onGrid)
            {
                preview.Hide();
                return;
            }

            // 이미 설치한 칸에서는 그것의 범위를 보여준다. 그 위에 올릴 수 있으면 고스트를 보여준다
            if (!builder.TryGetSupport(Placing, cell, out _)
                && builder.TryGetTopStructure(cell, out Structure occupied))
            {
                preview.ShowRange(grid.CellToWorld(cell), occupied.Range);
            }
            else
            {
                PreviewCell = cell;
                bool buildable = builder.CanPlace(Placing, cell) && builder.CanAfford(Placing);
                preview.ShowGhost(Placing, grid.CellToWorld(cell), builder.GetPlacePosition(Placing, cell),
                    buildable, builder.GetRange(Placing));
            }

            if (Placing.DragPlace)
            {
                Drag(cell, pressed);
                return;
            }
            // 설치하지 못하면 설치 모드에 남는다
            if (!pressed || !builder.TryPlace(Placing, cell)) return;

            if (!input.KeepPlacing.IsPressed() || builder.IsAtLimit(Placing)) Placing = null;
        }

        private void Drag(Vector2Int cell, bool pressed)
        {
            if (pressed)
            {
                dragging = Placing;
                dragCell = cell;
                dragPlaced = builder.TryPlace(Placing, cell);
                return;
            }
            if (dragging == null) return;

            // 빠르게 끌어도 끊기지 않게, 지난 칸부터 상하좌우로 이어 가며 설치한다
            while (dragCell != cell)
            {
                Vector2Int delta = cell - dragCell;
                if (Mathf.Abs(delta.x) >= Mathf.Abs(delta.y)) dragCell.x += Math.Sign(delta.x);
                else dragCell.y += Math.Sign(delta.y);
                dragPlaced |= builder.TryPlace(dragging, dragCell);
            }
        }

        private void EndDrag()
        {
            bool finished = dragPlaced && dragging == Placing && !input.KeepPlacing.IsPressed();
            dragging = null;
            dragPlaced = false;
            if (finished) Placing = null;
        }

        private void UpdateSelecting(bool onGrid, Vector2Int cell, bool pressed)
        {
            Structure hovered = null;
            if (onGrid) builder.TryGetTopStructure(cell, out hovered);
            // 빈 곳을 클릭하면 선택이 풀린다. 설치물을 선택하면 창이 가려지지 않게 목록을 접는다
            if (pressed)
            {
                Selected = hovered;
                if (hovered != null) OpenCategory = null;
            }

            if (Selected == null && hovered != null) preview.ShowRange(grid.CellToWorld(cell), hovered.Range);
            else ShowSelected();
        }

        private void ShowSelected()
        {
            if (Selected != null) preview.ShowRange(grid.CellToWorld(Selected.Cell), Selected.Range);
            else preview.Hide();
        }

        private bool TryGetPointedCell(Vector2 pointer, out Vector2Int cell)
        {
            cell = default;
            if (!viewCamera.pixelRect.Contains(pointer)) return false;

            Ray ray = viewCamera.ScreenPointToRay(pointer);
            // 고르거나 타워를 놓을 때는, 벽 위에 보이는 것을 가리키면 뒤쪽 칸이 아니라 그 벽의 칸으로 본다
            if ((Placing == null || Placing.Mountable) && builder.TryGetElevatedCell(ray, out cell)) return true;

            // 그 밖에는 콜라이더 대신 그리드 높이의 평면과 교차시켜 타워에 가려지지 않게 한다
            var plane = new Plane(Vector3.up, grid.transform.position);
            if (!plane.Raycast(ray, out float distance)) return false;

            cell = grid.WorldToCell(ray.GetPoint(distance));
            return grid.Contains(cell);
        }
    }
}
