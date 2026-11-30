using System;
using UnityEngine.UIElements;

namespace TowerDefense.UI
{
    /// <summary>시작 화면, 메뉴, 설정처럼 코드에서 만드는 화면의 글자와 버튼.</summary>
    public static class ScreenParts
    {
        public static Label Label(string text, params string[] styles)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList("text");
            foreach (string style in styles) label.AddToClassList(style);
            return label;
        }

        // 키보드로는 누를 수 없게 한다. Space 같은 단축키가 버튼을 누르지 않아야 한다
        public static Button Button(string text, Action clicked, params string[] styles)
        {
            var button = new Button(clicked) { focusable = false, text = text };
            button.AddToClassList("td-button");
            foreach (string style in styles) button.AddToClassList(style);
            return button;
        }

        public static VisualElement Group(params string[] styles)
        {
            var element = new VisualElement { pickingMode = PickingMode.Ignore };
            foreach (string style in styles) element.AddToClassList(style);
            return element;
        }

        /// <summary>"12:05"처럼 분과 초. 흐른 시간은 내림한다.</summary>
        public static string Clock(float seconds)
        {
            int total = UnityEngine.Mathf.Max(UnityEngine.Mathf.FloorToInt(seconds), 0);
            return $"{total / 60}:{total % 60:00}";
        }
    }
}
