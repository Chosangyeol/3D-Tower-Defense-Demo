using System.Collections.Generic;
using TowerDefense.Enemies;
using TowerDefense.Game;
using TowerDefense.Spawning;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UIElements;

namespace TowerDefense.UI
{
    /// <summary>
    /// 습격 예고. 상시 습격의 적이 나오는 가장자리를 바닥에 표시하고,
    /// 대습격을 알리는 동안에는 오는 가장자리를 칠하고 그 위에 방향만 알린다. 종류, 수, 몰려나오는 구간은 알리지 않는다.
    /// </summary>
    [DefaultExecutionOrder(MapMarkerLayer.Order)]
    public class RaidForecastView : MonoBehaviour
    {
        // 화면 가장자리와 글자 사이, 겹친 글자 사이의 간격 (패널 좌표)
        private const float Margin = 8f;
        private const float Gap = 2f;

        // 글자가 피해야 하는 위쪽의 화면 요소. 아래로 밀기 때문에 위에 있는 것부터 적는다
        private static readonly string[] TopPanels = { "top-left", "status", "banner", "death", "bosses" };

        [FormerlySerializedAs("waveSpawner")]
        [SerializeField] private EnemySpawner spawner;
        [FormerlySerializedAs("paths")]
        [SerializeField] private EnemyNavigation navigation;
        [SerializeField] private GameModeController modeController;
        [Tooltip("탑뷰에서 글자가 위쪽의 화면과 미니맵을 가리지 않게 피한다")]
        [SerializeField] private HudRoot hud;
        [SerializeField] private MapMarkerLayer layer;
        [Tooltip("나오는 가장자리의 가운데에서 이만큼 위에 글자를 띄운다")]
        [SerializeField, Min(0f)] private float height = 2.5f;

        private readonly List<VisualElement> labels = new List<VisualElement>();
        private readonly List<Rect> placed = new List<Rect>();
        private List<SpawnPoint> sides = new List<SpawnPoint>();
        private List<SpawnPoint> ambient = new List<SpawnPoint>();
        // 지금 보여주는 것을 만든 상태. 달라지면 다시 만든다
        private (int raid, int directions) shown = (-1, -1);

        /// <summary>알리는 대습격이 오는 가장자리. 알리는 대습격이 없으면 비어 있다.</summary>
        public IReadOnlyList<SpawnPoint> Sides
        {
            get
            {
                Refresh();
                return sides;
            }
        }

        /// <summary>대습격이 오는 가장자리 위의 글자.</summary>
        public static string Describe(SpawnPoint side)
        {
            return $"{side.Name} · 대습격";
        }

        private void Update()
        {
            Refresh();
            navigation.ShowSpawns(ambient, sides);
        }

        private void Refresh()
        {
            spawner.TryGetAlert(out int number, out _, out _);
            // 적이 나오기 전에는 처음에 나올 곳을 미리 보여준다
            float time = Mathf.Max(spawner.Elapsed, spawner.SpawnStartTime);
            List<SpawnPoint> spawns = spawner.GetAmbientSpawns(time);
            var state = (number, spawns.Count);
            if (state == shown) return;

            shown = state;
            ambient = spawns;
            sides = spawner.GetRaidSides(number);
        }

        private void LateUpdate()
        {
            while (labels.Count < sides.Count) labels.Add(CreateLabel());

            placed.Clear();
            for (int i = 0; i < labels.Count; i++)
            {
                VisualElement anchor = labels[i];
                var label = (Label)anchor[0];
                bool wanted = i < sides.Count && hud.IsVisible;
                if (wanted) label.text = Describe(sides[i]);

                Rect area = default;
                bool visible = wanted && TryGetArea(sides[i], label.layout.size, out area);
                // 크기를 재야 하므로 감추는 동안에도 배치는 해 둔다
                anchor.style.visibility = visible ? Visibility.Visible : Visibility.Hidden;
                if (!visible) continue;

                // 가까운 글자끼리 겹치면 아래로 민다
                for (int other = 0; other < placed.Count; other++)
                {
                    if (!area.Overlaps(placed[other])) continue;

                    area.y = placed[other].yMax + Gap;
                    other = -1;
                }
                placed.Add(area);
                MapMarkerLayer.Place(anchor, new Vector2(area.center.x, area.yMax));
            }
        }

        private VisualElement CreateLabel()
        {
            var label = new Label();
            label.AddToClassList("text");
            label.AddToClassList("bold");
            label.AddToClassList("tag");
            label.AddToClassList("tag--raid");
            VisualElement anchor = layer.Create(label);
            anchor.style.visibility = Visibility.Hidden;
            return anchor;
        }

        // 탑뷰에서는 화면 밖의 것도 가장자리에 보여주고, 1인칭에서는 보이는 방향일 때만 보여준다
        private bool TryGetArea(SpawnPoint spawn, Vector2 size, out Rect area)
        {
            area = default;
            if (float.IsNaN(size.x) || size.x <= 0f) return false;
            if (!layer.TryProject(spawn.Position + Vector3.up * height, out Vector2 point)) return false;

            area = new Rect(point.x - size.x * 0.5f, point.y - size.y, size.x, size.y);
            Vector2 screen = layer.Size;
            // 미니맵과 그 아래의 알림 목록
            Rect map = hud.Find("top-right").worldBound;
            if (modeController.CurrentMode != GameMode.Build)
            {
                bool onScreen = area.Overlaps(new Rect(Vector2.zero, screen));
                if (area.Overlaps(map)) area.x = map.x - size.x - Margin;
                return onScreen;
            }

            area.x = Mathf.Clamp(area.x, Margin, screen.x - size.x - Margin);
            area.y = Mathf.Clamp(area.y, Margin, screen.y - size.y - Margin);
            foreach (string panel in TopPanels)
            {
                VisualElement found = hud.Find(panel);
                if (found.resolvedStyle.display == DisplayStyle.None) continue;

                Rect taken = found.worldBound;
                if (area.Overlaps(taken)) area.y = taken.yMax + Gap;
            }
            if (area.Overlaps(map)) area.x = map.x - size.x - Margin;
            return true;
        }
    }
}
