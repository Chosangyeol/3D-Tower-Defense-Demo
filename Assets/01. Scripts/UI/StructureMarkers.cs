using System.Collections.Generic;
using TowerDefense.Buildings;
using TowerDefense.Controls;
using TowerDefense.Game;
using TowerDefense.Placement;
using TowerDefense.Structures;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerDefense.UI
{
    /// <summary>
    /// 설치물 위의 표시. 다친 설치물에는 체력 막대를, 문제가 있는 설치물에는 아이콘을 띄운다. 아이콘이나 그
    /// 설치물을 가리키면(전투 모드에서는 조준점으로) 이유를 글자로 보여준다.
    /// 벽 위에 타워가 있으면 두 가지를 벽의 표시 하나에 모은다.
    /// </summary>
    [DefaultExecutionOrder(MapMarkerLayer.Order)]
    public class StructureMarkers : MonoBehaviour
    {
        private class Marker
        {
            public VisualElement Anchor;
            public Label Note;
            public VisualElement Icons;
            public VisualElement Bar;
            public VisualElement Fill;
            public readonly List<WarningIcon> Pool = new List<WarningIcon>();
            // 이번 프레임에 쓰였는지 여부
            public bool Used;
        }

        private struct Warning
        {
            public StructureWarning Kind;
            public string Text;
            public Color Color;
        }

        [SerializeField] private StructureRegistry registry;
        [SerializeField] private HudRoot hud;
        [SerializeField] private MapMarkerLayer layer;
        [SerializeField] private PlacementController placement;
        [SerializeField] private GameModeController modeController;
        [SerializeField] private GameInput input;
        [Tooltip("설치물의 바닥에서 이만큼 위에 띄운다")]
        [SerializeField, Min(0f)] private float height = 2.8f;

        private readonly Dictionary<Structure, Marker> markers = new Dictionary<Structure, Marker>();
        private readonly List<Structure> unused = new List<Structure>();
        private readonly List<Warning> warnings = new List<Warning>();

        /// <summary>
        /// 그 설치물(벽 위의 타워는 벽)의 표시를 찾는다. 표시가 없으면 false.
        /// </summary>
        /// <param name="body">표시 전체. 안의 이름은 note(글자), icons(아이콘), bar(체력 막대)</param>
        public bool TryGetMarker(Structure structure, out VisualElement body)
        {
            body = null;
            if (structure == null || !markers.TryGetValue(structure, out Marker marker)) return false;

            body = marker.Anchor[0];
            return true;
        }

        private void LateUpdate()
        {
            foreach (Marker marker in markers.Values) marker.Used = false;
            if (hud.IsVisible)
            {
                Vector2 pointer = layer.ScreenToPoint(modeController.CurrentMode == GameMode.Build
                    ? input.Point.ReadValue<Vector2>()
                    : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));
                foreach (Structure structure in registry.Placed)
                {
                    // 올라간 것은 받치는 것의 표시에 모은다
                    if (structure != null && structure.Support == null) Refresh(structure, pointer);
                }
            }
            RemoveUnused();
        }

        private void Refresh(Structure structure, Vector2 pointer)
        {
            warnings.Clear();
            Collect(structure);
            Structure rider = structure.Rider;
            if (rider != null) Collect(rider);
            if (!structure.IsDamaged && warnings.Count == 0) return;

            // 위에 타워가 있으면 타워에 가리지 않게 그만큼 높이 띄운다
            float lift = height + (rider != null ? structure.Definition.MountHeight : 0f);
            if (!layer.TryProject(structure.transform.position + Vector3.up * lift, out Vector2 point)) return;

            if (!markers.TryGetValue(structure, out Marker marker))
            {
                marker = CreateMarker();
                markers.Add(structure, marker);
            }
            marker.Used = true;
            MapMarkerLayer.Place(marker.Anchor, point);

            HudRoot.Show(marker.Bar, structure.IsDamaged);
            if (structure.IsDamaged)
            {
                HealthBar.Fill(marker.Fill, structure.Health.Current / structure.Health.Max);
            }
            ShowWarnings(marker);

            bool build = modeController.CurrentMode == GameMode.Build;
            Structure hovered = build ? placement.Hovered : null;
            bool pointed = warnings.Count > 0
                           && ((hovered != null && (hovered == structure || hovered == rider))
                               || marker.Icons.worldBound.Contains(pointer));
            HudRoot.Show(marker.Note, pointed);
            if (pointed) marker.Note.text = Describe();
        }

        private void Collect(Structure structure)
        {
            if (structure.PowerUse > 0 && !structure.IsPowered)
            {
                Add(StructureWarning.NoPower, "마력 없음");
            }
            else if (structure.Definition.GetPowerSupply(structure.Level) > 0 && !structure.IsConnectedSource)
            {
                Add(StructureWarning.Unlinked, "연결 안 됨");
            }
            if (structure is ProductionBuilding facility && !facility.HasWork)
            {
                var resource = facility.Definition.Harvest;
                Add(StructureWarning.NoNode, $"{resource.DisplayName} 없음", resource.Resource.Color);
            }
        }

        // 벽과 그 위의 타워가 같은 문제를 가지면 한 번만 적는다
        private void Add(StructureWarning kind, string text, Color color = default)
        {
            foreach (Warning warning in warnings)
            {
                if (warning.Kind == kind) return;
            }
            warnings.Add(new Warning { Kind = kind, Text = text, Color = color });
        }

        private string Describe()
        {
            string text = "";
            foreach (Warning warning in warnings)
            {
                text += (text.Length > 0 ? " · " : "") + warning.Text;
            }
            return text;
        }

        private void ShowWarnings(Marker marker)
        {
            HudRoot.Show(marker.Icons, warnings.Count > 0);
            while (marker.Pool.Count < warnings.Count)
            {
                var icon = new WarningIcon();
                marker.Pool.Add(icon);
                marker.Icons.Add(icon);
            }
            for (int i = 0; i < marker.Pool.Count; i++)
            {
                bool shown = i < warnings.Count;
                HudRoot.Show(marker.Pool[i], shown);
                if (!shown) continue;

                Warning warning = warnings[i];
                WarningIcon icon = marker.Pool[i];
                // 달라졌을 때만 다시 그린다
                if (icon.userData is StructureWarning kind && kind == warning.Kind) continue;

                icon.userData = warning.Kind;
                icon.Set(warning.Kind, warning.Color);
            }
        }

        private Marker CreateMarker()
        {
            var body = new VisualElement();
            var marker = new Marker
            {
                Note = new Label { name = "note", pickingMode = PickingMode.Ignore },
                Icons = new VisualElement { name = "icons", pickingMode = PickingMode.Ignore },
                Bar = new VisualElement { name = "bar", pickingMode = PickingMode.Ignore },
                Fill = new VisualElement { pickingMode = PickingMode.Ignore }
            };
            marker.Note.AddToClassList("text");
            marker.Note.AddToClassList("marker__note");
            marker.Icons.AddToClassList("marker__icons");
            marker.Bar.AddToClassList("marker__bar");
            marker.Fill.AddToClassList("bar__fill");
            marker.Bar.Add(marker.Fill);
            body.Add(marker.Note);
            body.Add(marker.Icons);
            body.Add(marker.Bar);
            marker.Anchor = layer.Create(body);
            return marker;
        }

        // 팔리거나 부서졌거나 알릴 것이 없어진 설치물의 표시를 없앤다
        private void RemoveUnused()
        {
            unused.Clear();
            foreach (KeyValuePair<Structure, Marker> pair in markers)
            {
                if (!pair.Value.Used) unused.Add(pair.Key);
            }
            foreach (Structure structure in unused)
            {
                markers[structure].Anchor.RemoveFromHierarchy();
                markers.Remove(structure);
            }
        }
    }
}
