using System.Collections.Generic;
using TowerDefense.Buildings;
using TowerDefense.Game;
using TowerDefense.Grid;
using TowerDefense.Placement;
using TowerDefense.Structures;
using TowerDefense.Vision;
using UnityEngine;
using UnityEngine.Rendering;

namespace TowerDefense.UI
{
    /// <summary>
    /// 프로토타입용 임시 채집 범위 표시. 주변의 노드를 세는 시설을 설치하거나 선택하면 범위의 칸을 칠하고,
    /// 세는 노드와 다른 시설이 이미 세는 노드를 다른 색으로 보여준다. 셀 노드가 없는 시설 위에는 글자를 띄운다.
    /// 정식 UI가 생기면 교체한다.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class HarvestView : MonoBehaviour
    {
        // 바닥 칠의 종류. 순서는 머티리얼 목록과 같다
        private enum Area
        {
            Range,   // 범위 안의 칸
            Counted, // 이 시설이 세는 노드
            Taken    // 범위 안이지만 다른 시설이 세는 노드
        }

        private const float LabelWidth = 76f;
        private const float LabelHeight = 20f;

        [SerializeField] private HarvestSystem harvest;
        [SerializeField] private BuildGrid grid;
        [SerializeField] private PlacementController placement;
        [SerializeField] private StructureRegistry registry;
        [SerializeField] private GameModeController modeController;
        [SerializeField] private Camera viewCamera;
        [SerializeField] private ResearchPanel researchPanel;
        [SerializeField] private HudRoot hud;
        [Tooltip("안개 속의 칸을 가리키면 노드를 알려주지 않는다")]
        [SerializeField] private FogOfWar fog;
        [Tooltip("바닥 칠의 높이. 마력 표시와 경로 표시보다 높아야 보인다")]
        [SerializeField] private float heightOffset = 0.1f;
        [SerializeField, Range(0.1f, 1f)] private float rangeFill = 0.5f;
        [SerializeField, Range(0.1f, 1f)] private float nodeFill = 0.96f;
        [Tooltip("설치물의 바닥에서 이만큼 위에 글자를 띄운다. 마력 표시의 글자보다 위")]
        [SerializeField, Min(0f)] private float labelHeight = 4.2f;
        [Header("바닥 색")]
        [SerializeField] private Material rangeMaterial;
        [SerializeField] private Material countedMaterial;
        [SerializeField] private Material takenMaterial;

        private readonly List<Vector2Int> counted = new List<Vector2Int>();
        // 지금 칠한 것을 만든 상태. 달라지면 다시 칠한다
        private (int version, ProductionBuildingDefinition definition, Vector2Int cell, ProductionBuilding facility)
            drawn = (-1, null, default, null);
        private Mesh mesh;
        private GUIStyle label;

        /// <summary>바닥에 칠한 범위의 가운데 칸. 칠하지 않았으면 null.</summary>
        public Vector2Int? ShownCell => drawn.definition != null ? drawn.cell : (Vector2Int?)null;
        /// <summary>지금 칠한, 세는 노드의 수.</summary>
        public int ShownCount => counted.Count;

        private void Awake()
        {
            var meshRenderer = GetComponent<MeshRenderer>();
            meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            meshRenderer.sharedMaterials = new[] { rangeMaterial, countedMaterial, takenMaterial };
            mesh = new Mesh { name = "HarvestArea" };
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }

        private void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
        }

        // 설치 모드와 선택이 정해진 뒤에 칠한다
        private void LateUpdate()
        {
            ProductionBuildingDefinition definition = null;
            ProductionBuilding facility = null;
            Vector2Int cell = default;
            if (modeController.CurrentMode == GameMode.Build)
            {
                if (placement.Placing is ProductionBuildingDefinition placing && placing.Harvests
                    && placement.PreviewCell != null && fog.IsVisible(placement.PreviewCell.Value))
                {
                    definition = placing;
                    cell = placement.PreviewCell.Value;
                }
                else if (placement.Placing == null && placement.Selected is ProductionBuilding selected
                         && selected.Definition.Harvests)
                {
                    definition = selected.Definition;
                    cell = selected.Cell;
                    facility = selected;
                }
            }

            harvest.Refresh();
            var state = (harvest.Version, definition, cell, facility);
            if (state == drawn) return;

            drawn = state;
            Draw(definition, cell, facility);
        }

        private void Draw(ProductionBuildingDefinition definition, Vector2Int center, ProductionBuilding facility)
        {
            var vertices = new List<Vector3>();
            var triangles = new[] { new List<int>(), new List<int>(), new List<int>() };
            counted.Clear();
            if (definition != null)
            {
                if (facility == null) harvest.GetAvailable(definition, center, counted);
                int radius = definition.HarvestRadius;
                for (int y = -radius; y <= radius; y++)
                {
                    for (int x = -radius; x <= radius; x++)
                    {
                        var cell = center + new Vector2Int(x, y);
                        if (!grid.Contains(cell) || !definition.Reaches(center, cell)) continue;

                        ProductionBuilding owner = harvest.GetOwner(cell);
                        if (facility != null && owner == facility) counted.Add(cell);

                        if (counted.Contains(cell)) AddTile(cell, nodeFill, triangles[(int)Area.Counted]);
                        else if (owner != null && harvest.HasNode(cell, definition.Harvest))
                        {
                            AddTile(cell, nodeFill, triangles[(int)Area.Taken]);
                        }
                        else AddTile(cell, rangeFill, triangles[(int)Area.Range]);
                    }
                }
            }

            mesh.Clear();
            mesh.subMeshCount = triangles.Length;
            mesh.SetVertices(vertices);
            for (int m = 0; m < triangles.Length; m++) mesh.SetTriangles(triangles[m], m);
            mesh.RecalculateNormals();

            void AddTile(Vector2Int cell, float fill, List<int> target)
            {
                Vector3 middle = grid.CellToWorld(cell) + Vector3.up * heightOffset;
                float half = grid.CellSize * fill * 0.5f;
                int v = vertices.Count;
                vertices.Add(transform.InverseTransformPoint(middle + new Vector3(-half, 0f, -half)));
                vertices.Add(transform.InverseTransformPoint(middle + new Vector3(-half, 0f, half)));
                vertices.Add(transform.InverseTransformPoint(middle + new Vector3(half, 0f, half)));
                vertices.Add(transform.InverseTransformPoint(middle + new Vector3(half, 0f, -half)));
                target.AddRange(new[] { v, v + 1, v + 2, v, v + 2, v + 3 });
            }
        }

        private void OnGUI()
        {
            if (researchPanel.IsOpen) return;

            // 다른 화면과 안내보다 뒤에 그린다
            GUI.depth = 20;
            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label)
                    { alignment = TextAnchor.MiddleCenter, fontSize = 11, fontStyle = FontStyle.Bold, wordWrap = false };
                label.normal.textColor = new Color(1f, 0.75f, 0.4f);
                label.hover.textColor = label.normal.textColor;
            }

            foreach (Structure structure in registry.Placed)
            {
                string message = GetWarning(structure);
                if (message == null) continue;

                Vector3 screen = viewCamera.WorldToScreenPoint(structure.transform.position + Vector3.up * labelHeight);
                if (screen.z <= 0f) continue;

                var area = new Rect(screen.x - LabelWidth * 0.5f, Screen.height - screen.y - LabelHeight, LabelWidth,
                    LabelHeight);
                if (hud.Covers(area.center)) continue;

                Color previous = GUI.color;
                GUI.color = new Color(0.06f, 0.07f, 0.09f, 0.85f);
                GUI.DrawTexture(area, Texture2D.whiteTexture);
                GUI.color = previous;
                GUI.Label(area, message, label);
            }
        }

        /// <summary>설치물 위에 띄울 글자. 문제가 없으면 null.</summary>
        public static string GetWarning(Structure structure)
        {
            return structure is ProductionBuilding facility && !facility.HasWork
                ? $"{facility.Definition.Harvest.DisplayName} 없음"
                : null;
        }
    }
}
