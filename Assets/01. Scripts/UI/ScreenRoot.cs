using UnityEngine;
using UnityEngine.UIElements;

namespace TowerDefense.UI
{
    /// <summary>
    /// UI Toolkit 화면의 뿌리. 이름으로 화면 요소를 찾아 주고, 보이고 숨긴다. 시작 화면의 씬은 이것을 그대로 쓰고,
    /// 게임 씬은 플레이 화면의 일을 더한 HudRoot를 쓴다.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class ScreenRoot : MonoBehaviour
    {
        private UIDocument document;

        protected VisualElement Root => (document != null ? document : document = GetComponent<UIDocument>())
            .rootVisualElement;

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

        /// <summary>요소를 보이거나 숨긴다. motion 클래스가 붙은 요소는 움직임을 보여준다(UiMotion).</summary>
        public static void Show(VisualElement element, bool shown)
        {
            if (element == null) return;

            if (element.ClassListContains(UiMotion.Motion)) UiMotion.Show(element, shown);
            else element.EnableInClassList("hidden", !shown);
        }
    }
}
