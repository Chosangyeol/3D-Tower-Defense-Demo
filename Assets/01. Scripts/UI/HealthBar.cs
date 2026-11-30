using UnityEngine;
using UnityEngine.UIElements;

namespace TowerDefense.UI
{
    /// <summary>설치물의 체력 막대를 채운다. 남은 체력에 따라 색이 달라지며, 색은 테마에 있다.</summary>
    public static class HealthBar
    {
        private const float Low = 0.35f;
        private const float Middle = 0.7f;

        /// <param name="fill">막대의 채워지는 부분</param>
        /// <param name="ratio">남은 체력의 비율</param>
        public static void Fill(VisualElement fill, float ratio)
        {
            ratio = Mathf.Clamp01(ratio);
            fill.style.width = Length.Percent(100f * ratio);
            fill.EnableInClassList("bar__fill--good", ratio >= Middle);
            fill.EnableInClassList("bar__fill--middle", ratio >= Low && ratio < Middle);
        }
    }
}
