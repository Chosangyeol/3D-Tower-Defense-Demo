using UnityEngine.UIElements;

namespace TowerDefense.UI
{
    /// <summary>
    /// 화면 요소가 나타나고 사라지는 움직임. motion 클래스가 붙은 요소만 움직이며, 어떻게 움직일지는 테마에서 정한다.
    /// 나타날 때는 motion--out(시작 모양)을 입힌 채 보인 뒤 벗기고, 사라질 때는 motion--out을 입히고 전환이 끝난
    /// 다음에 감춘다. motion-enter가 함께 있으면 사라질 때는 바로 감춘다(같은 자리를 바꿔 쓰는 것).
    /// 화면의 전환은 게임 시간과 상관없이 흐르므로 게임이 멈춘 동안에도 움직인다.
    /// </summary>
    public static class UiMotion
    {
        public const string Motion = "motion";
        private const string EnterOnly = "motion-enter";
        private const string Hidden = "hidden";
        private const string Out = "motion--out";
        private const string Instant = "motion--instant";
        private const string Leaving = "motion--leaving";
        // 시작 모양이 한 번 계산된 다음에 벗겨야 전환이 일어난다
        private const long SettleMs = 16;

        /// <summary>요소를 보이거나 숨긴다. 매 프레임 불러도 된다.</summary>
        public static void Show(VisualElement element, bool shown)
        {
            if (shown)
            {
                if (element.ClassListContains(Hidden))
                {
                    element.RemoveFromClassList(Hidden);
                    Appear(element);
                }
                else if (element.ClassListContains(Leaving))
                {
                    // 사라지던 것을 되돌린다
                    element.RemoveFromClassList(Leaving);
                    element.RemoveFromClassList(Out);
                }
                return;
            }
            if (element.ClassListContains(Hidden) || element.ClassListContains(Leaving)) return;

            if (element.ClassListContains(EnterOnly))
            {
                element.RemoveFromClassList(Out);
                element.RemoveFromClassList(Instant);
                element.AddToClassList(Hidden);
                return;
            }
            element.AddToClassList(Leaving);
            element.RemoveFromClassList(Instant);
            element.AddToClassList(Out);
            element.schedule.Execute(() =>
            {
                if (!element.ClassListContains(Leaving)) return;

                element.RemoveFromClassList(Leaving);
                element.RemoveFromClassList(Out);
                element.AddToClassList(Hidden);
            }).StartingIn((long)(Seconds(element) * 1000f));
        }

        /// <summary>지금부터 나타나는 움직임을 보여준다. 새로 만든 요소에도 쓴다.</summary>
        public static void Appear(VisualElement element)
        {
            element.AddToClassList(Instant);
            element.AddToClassList(Out);
            element.schedule.Execute(() =>
            {
                element.RemoveFromClassList(Instant);
                if (!element.ClassListContains(Leaving)) element.RemoveFromClassList(Out);
            }).StartingIn(SettleMs);
        }

        /// <summary>사라지는 모양을 입히거나 벗긴다. 요소를 치우는 때는 부르는 쪽이 정한다.</summary>
        public static void Fade(VisualElement element, bool faded)
        {
            element.EnableInClassList(Out, faded);
        }

        /// <summary>그 요소의 전환에 걸리는 시간(초). 테마가 정한 값이다.</summary>
        public static float Seconds(VisualElement element)
        {
            float longest = 0f;
            foreach (TimeValue time in element.resolvedStyle.transitionDuration)
            {
                float seconds = time.unit == TimeUnit.Millisecond ? time.value / 1000f : time.value;
                if (seconds > longest) longest = seconds;
            }
            return longest;
        }
    }
}
