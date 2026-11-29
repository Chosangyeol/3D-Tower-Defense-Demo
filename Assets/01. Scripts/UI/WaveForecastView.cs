using System.Collections.Generic;
using TowerDefense.Effects;
using TowerDefense.Enemies;
using TowerDefense.Game;
using TowerDefense.Waves;
using UnityEngine;
using UnityEngine.Serialization;

namespace TowerDefense.UI
{
    /// <summary>
    /// 프로토타입용 임시 웨이브 예고. 준비 시간에 다음 웨이브의 적이 지날 길과 비행 경로를 보여주고
    /// (설치하면 바로 바뀐다), 나오는 곳 위에 적의 종류와 수를 보여준다. 정식 UI가 생기면 교체한다.
    /// </summary>
    public class WaveForecastView : MonoBehaviour
    {
        private const float Margin = 8f;
        private const float Gap = 2f;
        private const float Padding = 16f;
        private const float LabelHeight = 24f;
        // 왼쪽 위의 안내와 연구 버튼이 차지하는 폭
        private const float HudWidth = 478f;

        [SerializeField] private WaveSpawner waveSpawner;
        [FormerlySerializedAs("paths")]
        [SerializeField] private EnemyNavigation navigation;
        [SerializeField] private RunModifiers modifiers;
        [SerializeField] private GameModeController modeController;
        [SerializeField] private Camera viewCamera;
        [Tooltip("탑뷰에서 글자가 왼쪽 위의 안내와 이 버튼을 가리지 않게 피한다")]
        [SerializeField] private ResearchButton researchButton;
        [Tooltip("나오는 칸에서 이만큼 위에 글자를 띄운다")]
        [SerializeField, Min(0f)] private float height = 2.5f;

        private List<SpawnForecast> forecast = new List<SpawnForecast>();
        private readonly List<SpawnPoint> next = new List<SpawnPoint>();
        private readonly List<SpawnPoint> nextFlying = new List<SpawnPoint>();
        private bool stale = true;
        private int shownWave;
        private bool shownPreparing;
        private GUIStyle label;

        /// <summary>준비 시간에는 다음 웨이브의 곳별 적. 웨이브 중에는 비어 있다.</summary>
        public IReadOnlyList<SpawnForecast> Forecast
        {
            get
            {
                Refresh();
                return forecast;
            }
        }

        /// <summary>나오는 곳 위의 글자.</summary>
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
            navigation.ShowRoutes(next, nextFlying);
        }

        // 효과가 바뀌면 적의 수가 달라질 수 있다
        private void Invalidate()
        {
            stale = true;
        }

        private void Refresh()
        {
            if (!stale && shownWave == waveSpawner.StartedWaves && shownPreparing == waveSpawner.IsPreparing) return;

            stale = false;
            shownWave = waveSpawner.StartedWaves;
            shownPreparing = waveSpawner.IsPreparing;
            forecast = shownPreparing ? waveSpawner.GetNextWaveForecast() : new List<SpawnForecast>();
            next.Clear();
            nextFlying.Clear();
            foreach (SpawnForecast entrance in forecast)
            {
                if (entrance.HasGround) next.Add(entrance.Spawn);
                if (entrance.HasFlying) nextFlying.Add(entrance.Spawn);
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
            if (modeController.CurrentMode != GameMode.Build) return area.Overlaps(new Rect(0f, 0f, Screen.width, Screen.height));

            area.x = Mathf.Clamp(area.x, Margin, Screen.width - width - Margin);
            area.y = Mathf.Clamp(area.y, Margin, Screen.height - LabelHeight - Margin);
            var hud = new Rect(0f, 0f, HudWidth, researchButton.GetRect().yMax + Margin);
            if (area.Overlaps(hud)) area.y = hud.yMax;
            return true;
        }
    }
}
