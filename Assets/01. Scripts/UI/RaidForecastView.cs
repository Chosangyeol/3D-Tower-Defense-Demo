using System.Collections.Generic;
using TowerDefense.Effects;
using TowerDefense.Enemies;
using TowerDefense.Game;
using TowerDefense.Spawning;
using UnityEngine;
using UnityEngine.Serialization;

namespace TowerDefense.UI
{
    /// <summary>
    /// 프로토타입용 임시 습격 예고. 상시 습격의 적이 지날 길을 바닥에 보여주고(설치하면 바로 바뀐다),
    /// 대습격을 알리는 동안에는 그 적의 길과, 몰려나오는 구간 위에 적의 종류와 수를 보여준다.
    /// 정식 UI가 생기면 교체한다.
    /// </summary>
    public class RaidForecastView : MonoBehaviour
    {
        private const float Margin = 8f;
        private const float Gap = 2f;
        private const float Padding = 16f;
        private const float LabelHeight = 24f;
        // 왼쪽 위의 안내와 버튼이 차지하는 폭
        private const float HudWidth = 478f;
        // 화면 위 가운데의 대습격 알림이 차지하는 크기
        private const float BannerWidth = 520f;
        private const float BannerBottom = 52f;

        [FormerlySerializedAs("waveSpawner")]
        [SerializeField] private EnemySpawner spawner;
        [FormerlySerializedAs("paths")]
        [SerializeField] private EnemyNavigation navigation;
        [SerializeField] private RunModifiers modifiers;
        [SerializeField] private GameModeController modeController;
        [SerializeField] private Camera viewCamera;
        [Tooltip("탑뷰에서 글자가 왼쪽 위의 안내와 그 아래의 버튼을 가리지 않게 피한다")]
        [SerializeField] private JobPanel jobPanel;
        [Tooltip("글자가 미니맵을 가리지 않게 피한다")]
        [SerializeField] private Minimap minimap;
        [Tooltip("나오는 구간의 가운데에서 이만큼 위에 글자를 띄운다")]
        [SerializeField, Min(0f)] private float height = 2.5f;

        private List<SpawnForecast> forecast = new List<SpawnForecast>();
        private readonly List<RouteRequest> routes = new List<RouteRequest>();
        private bool stale = true;
        // 지금 보여주는 것을 만든 상태. 달라지면 다시 만든다
        private (int raid, int directions, int enemies) shown;
        private GUIStyle label;

        /// <summary>알리는 대습격의 곳별 적. 알리는 대습격이 없으면 비어 있다.</summary>
        public IReadOnlyList<SpawnForecast> Forecast
        {
            get
            {
                Refresh();
                return forecast;
            }
        }

        /// <summary>나오는 가장자리 위의 글자.</summary>
        public static string Describe(SpawnForecast entrance)
        {
            return $"{entrance.Spawn.Name} · {entrance.DescribeEnemies()}";
        }

        private void OnEnable()
        {
            modifiers.Changed += Invalidate;
            stale = true;
        }

        private void OnDisable()
        {
            modifiers.Changed -= Invalidate;
        }

        private void Update()
        {
            Refresh();
            // 설치하거나 제거하면 길이 바뀐다
            navigation.ShowRoutes(routes);
        }

        // 효과가 바뀌면 적의 수가 달라질 수 있다
        private void Invalidate()
        {
            stale = true;
        }

        private void Refresh()
        {
            spawner.TryGetAlert(out int number, out RaidDefinition raid, out _);
            // 적이 나오기 전에는 처음에 나올 곳을 미리 보여준다
            float time = Mathf.Max(spawner.Elapsed, spawner.SpawnStartTime);
            List<SpawnPoint> spawns = spawner.GetAmbientSpawns(time);
            List<EnemyDefinition> enemies = spawner.GetAmbientEnemies(time);
            var state = (number, spawns.Count, enemies.Count);
            if (!stale && state == shown) return;

            stale = false;
            shown = state;
            forecast = spawner.GetForecast(number);
            routes.Clear();
            foreach (SpawnPoint spawn in spawns)
            {
                foreach (EnemyDefinition enemy in enemies) routes.Add(new RouteRequest(spawn, enemy));
            }
            foreach (SpawnForecast entrance in forecast)
            {
                foreach (SpawnForecast.Entry entry in entrance.Entries)
                {
                    var request = new RouteRequest(entrance.Spawn, entry.Enemy);
                    if (!routes.Contains(request)) routes.Add(request);
                }
            }
        }

        private void OnGUI()
        {
            if (forecast.Count == 0) return;

            EnsureStyle();

            // 다른 화면과 안내보다 뒤에 그린다
            GUI.depth = 10;
            var placed = new List<Rect>();
            foreach (SpawnForecast entrance in forecast)
            {
                var content = new GUIContent(Describe(entrance));
                if (!TryGetLabelRect(entrance.Spawn, label.CalcSize(content).x + Padding, out Rect area)) continue;

                // 가까운 글자끼리 겹치면 아래로 민다
                for (int i = 0; i < placed.Count; i++)
                {
                    if (!area.Overlaps(placed[i])) continue;

                    area.y = placed[i].yMax + Gap;
                    i = -1;
                }
                placed.Add(area);

                // 밝은 하늘이나 길 위에서도 읽히게 어두운 바탕을 깐다
                Color previous = GUI.color;
                GUI.color = new Color(0.06f, 0.07f, 0.09f, 0.85f);
                GUI.DrawTexture(area, Texture2D.whiteTexture);
                GUI.color = previous;
                GUI.Label(area, content, label);
            }
        }

        private void EnsureStyle()
        {
            if (label != null) return;

            label = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                wordWrap = false
            };
            var text = new Color(1f, 0.8f, 0.4f);
            label.normal.textColor = text;
            label.hover.textColor = text;
        }

        // 탑뷰에서는 화면 밖의 것도 가장자리에 보여주고, 1인칭에서는 보이는 방향일 때만 보여준다
        private bool TryGetLabelRect(SpawnPoint spawn, float width, out Rect area)
        {
            area = default;
            Vector3 screen = viewCamera.WorldToScreenPoint(spawn.Position + Vector3.up * height);
            if (screen.z <= 0f) return false;

            area = new Rect(screen.x - width * 0.5f, Screen.height - screen.y - LabelHeight, width, LabelHeight);
            Rect map = minimap.GetRect();
            if (modeController.CurrentMode != GameMode.Build)
            {
                bool onScreen = area.Overlaps(new Rect(0f, 0f, Screen.width, Screen.height));
                if (area.Overlaps(map)) area.x = map.x - width - Margin;
                return onScreen;
            }

            area.x = Mathf.Clamp(area.x, Margin, Screen.width - width - Margin);
            area.y = Mathf.Clamp(area.y, Margin, Screen.height - LabelHeight - Margin);
            var hud = new Rect(0f, 0f, HudWidth, jobPanel.GetButtonRect().yMax + Margin);
            if (area.Overlaps(hud)) area.y = hud.yMax;
            var banner = new Rect((Screen.width - BannerWidth) * 0.5f, 0f, BannerWidth, BannerBottom);
            if (area.Overlaps(banner)) area.y = banner.yMax;
            if (area.Overlaps(map)) area.x = map.x - width - Margin;
            return true;
        }
    }
}
