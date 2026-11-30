using UnityEngine;
using UnityEngine.UIElements;

namespace TowerDefense.UI
{
    /// <summary>
    /// 맵 위의 표시를 놓는 화면 층. 맵의 위치를 화면의 점으로 바꾸고, 그 점의 위에 내용을 놓는 자리를 만든다.
    /// 이 층은 다른 화면보다 뒤에 그려지며, 표시는 클릭을 가로채지 않는다.
    /// 표시를 옮기는 쪽은 카메라가 움직인 뒤에 실행되어야 한다(실행 순서 Order).
    /// </summary>
    public class MapMarkerLayer : MonoBehaviour
    {
        /// <summary>표시를 옮기는 컴포넌트의 실행 순서. 카메라(Cinemachine)가 움직인 뒤다.</summary>
        public const int Order = 10000;

        [SerializeField] private HudRoot hud;
        [SerializeField] private Camera viewCamera;

        private VisualElement layer;

        private VisualElement Layer => layer ?? (layer = hud.Find("world"));

        /// <summary>층의 크기 (패널 좌표). 아직 배치되지 않았으면 빈 크기.</summary>
        public Vector2 Size
        {
            get
            {
                Rect area = Layer.layout;
                return float.IsNaN(area.width) ? Vector2.zero : area.size;
            }
        }

        /// <summary>내용을 담은 자리를 만든다. 내용은 자리의 점 위쪽 가운데에 온다.</summary>
        public VisualElement Create(VisualElement body)
        {
            var anchor = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
            anchor.AddToClassList("anchor");
            body.pickingMode = PickingMode.Ignore;
            body.AddToClassList("anchor__body");
            anchor.Add(body);
            Layer.Add(anchor);
            return anchor;
        }

        /// <summary>맵의 위치를 층의 점(패널 좌표)으로 바꾼다. 카메라 뒤쪽이면 false.</summary>
        public bool TryProject(Vector3 world, out Vector2 point)
        {
            point = default;
            IPanel panel = Layer.panel;
            if (panel == null || viewCamera.WorldToViewportPoint(world).z <= 0f) return false;

            point = RuntimePanelUtils.CameraTransformWorldToPanel(panel, world, viewCamera);
            return true;
        }

        /// <summary>화면 좌표(왼쪽 아래 기준)를 층의 점으로 바꾼다.</summary>
        public Vector2 ScreenToPoint(Vector2 screenPoint)
        {
            IPanel panel = Layer.panel;
            if (panel == null) return default;

            return RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screenPoint.x, Screen.height - screenPoint.y));
        }

        public static void Place(VisualElement anchor, Vector2 point)
        {
            anchor.style.translate = new Translate(point.x, point.y);
        }
    }
}
