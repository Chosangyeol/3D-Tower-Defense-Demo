using TowerDefense.Economy;
using UnityEngine.UIElements;

namespace TowerDefense.UI
{
    /// <summary>자원의 색 표시와 글자를 함께 보여주는 작은 화면 요소.</summary>
    public class ResourceChip : VisualElement
    {
        private readonly Label label;

        public ResourceDefinition Resource { get; }

        /// <param name="small">비용처럼 작게 보여줄지 여부</param>
        public ResourceChip(ResourceDefinition resource, bool small = false)
        {
            Resource = resource;
            AddToClassList("chip");
            if (small) AddToClassList("chip--small");
            pickingMode = PickingMode.Ignore;

            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("chip__icon");
            icon.style.backgroundColor = resource.Color;
            Add(icon);
            label = new Label { pickingMode = PickingMode.Ignore };
            label.AddToClassList("text");
            Add(label);
        }

        /// <param name="warn">모자라는 것처럼 눈에 띄게 할지 여부</param>
        public void Set(string text, bool warn = false)
        {
            label.text = text;
            label.EnableInClassList("warn", warn);
        }
    }
}
