using UnityEngine;
using UnityEngine.UIElements;

namespace TowerDefense.Options
{
    /// <summary>
    /// 개인 설정 중 엔진에 적용해야 하는 것: 화면 크기 배율, 해상도·전체 화면, 수직 동기화.
    /// 패널 설정은 에셋이 바뀌지 않게 사본을 만들어 쓴다. 해상도와 수직 동기화는 고른 적이 있을 때만 바꾼다.
    /// </summary>
    // 화면이 요소를 찾기 전에 패널 설정을 사본으로 바꾼다
    [DefaultExecutionOrder(-500)]
    public class SettingsApplier : MonoBehaviour
    {
        [SerializeField] private UIDocument document;

        private PanelSettings panel;
        private Vector2Int reference;
        // 프로젝트의 수직 동기화 값. 품질 설정은 씬이 바뀌어도 남으므로 처음에 한 번만 읽는다
        private static int? originalVSync;
        // 저장한 해상도를 적용한 적이 있는지 여부. 기본값으로 되돌릴 때 화면도 되돌린다
        private bool customDisplay;

        /// <summary>실행 중에 쓰는 패널 설정의 사본.</summary>
        public PanelSettings Panel => panel;

        private void Awake()
        {
            if (originalVSync == null) originalVSync = QualitySettings.vSyncCount;
            panel = Instantiate(document.panelSettings);
            panel.name = document.panelSettings.name;
            reference = panel.referenceResolution;
            document.panelSettings = panel;
            ApplyScale();
            ApplyDisplay();
        }

        private void OnEnable()
        {
            UserSettings.Changed += OnChanged;
        }

        private void OnDisable()
        {
            UserSettings.Changed -= OnChanged;
        }

        private void OnDestroy()
        {
            if (Application.isEditor) QualitySettings.vSyncCount = originalVSync.Value;
            if (panel != null) Destroy(panel);
        }

        private void OnChanged()
        {
            ApplyScale();
            ApplyDisplay();
        }

        // 기준 해상도를 줄이면 그만큼 크게 보인다
        private void ApplyScale()
        {
            float scale = UserSettings.UiScale;
            var wanted = new Vector2Int(Mathf.RoundToInt(reference.x / scale), Mathf.RoundToInt(reference.y / scale));
            if (panel.referenceResolution != wanted) panel.referenceResolution = wanted;
        }

        private void ApplyDisplay()
        {
            if (UserSettings.HasVSync) QualitySettings.vSyncCount = UserSettings.VSync ? 1 : 0;
            else QualitySettings.vSyncCount = originalVSync.Value;
            if (!UserSettings.HasResolution)
            {
                // 기본값은 모니터의 해상도로 하는 전체 화면이다
                if (customDisplay)
                {
                    Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight,
                        FullScreenMode.FullScreenWindow);
                }
                customDisplay = false;
                return;
            }
            customDisplay = true;

            Vector2Int size = UserSettings.Resolution;
            FullScreenMode mode = UserSettings.FullScreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            if (size.x != Screen.width || size.y != Screen.height || mode != Screen.fullScreenMode)
            {
                Screen.SetResolution(size.x, size.y, mode);
            }
        }
    }
}
