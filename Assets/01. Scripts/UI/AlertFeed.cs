using System.Collections.Generic;
using TowerDefense.CameraSystem;
using TowerDefense.Controls;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerDefense.UI
{
    /// <summary>알림의 종류. 테두리의 색이 다르다.</summary>
    public enum AlertKind
    {
        Good,   // 얻은 것, 막아 낸 것
        Warn,   // 놓치지 말아야 할 것
        Danger  // 지금 잃고 있는 것
    }

    /// <summary>
    /// 미니맵 아래의 알림 목록. 알림은 잠시 보였다가 사라지는 것(Post)과, 거두기 전까지 남는 것(Hold)이 있다.
    /// 남는 것이 위에 오고, 그 아래에 새로 알린 것부터 놓는다. 위치가 있는 알림은 배치 모드에서 누르면 그곳을 본다.
    /// 무엇을 알릴지는 AlertSources 등 알리는 쪽이 정한다. 같은 이름(id)으로 다시 알리면 그 알림을 고친다.
    /// 선택 화면이 게임을 멈추거나 화면을 감춘 동안에는 남은 시간이 줄지 않는다. 시간은 게임 속도와 상관없다.
    /// </summary>
    public class AlertFeed : MonoBehaviour
    {
        /// <summary>한 번에 보여주는 알림의 수.</summary>
        public const int MaxShown = 5;
        private const float DefaultSeconds = 6f;

        private class Alert
        {
            public string Id;
            public bool Held;
            public float Left;
            // 사라지는 중이면 치울 시각(unscaled). 아니면 0
            public float GoneAt;
            public Vector3? Place;
            public Button Row;
        }

        [SerializeField] private HudRoot hud;
        [SerializeField] private GameInput input;
        [SerializeField] private TopDownCameraController cameraRig;

        // 남는 알림은 알린 순서, 사라지는 알림은 새로 알린 것부터
        private readonly List<Alert> held = new List<Alert>();
        private readonly List<Alert> timed = new List<Alert>();
        private VisualElement list;

        private VisualElement List => list ?? (list = hud.Find("alerts"));

        /// <summary>잠시 보여주는 알림. 같은 이름의 알림이 있으면 내용을 바꾸고 처음부터 다시 보여준다.</summary>
        /// <param name="place">눌렀을 때 볼 위치. 없으면 누를 수 없다</param>
        public void Post(string id, string text, AlertKind kind, Vector3? place = null, float seconds = DefaultSeconds)
        {
            Alert alert = Take(timed, id) ?? Take(held, id) ?? Create(id);
            alert.Held = false;
            alert.Left = seconds;
            Keep(alert);
            timed.Insert(0, alert);
            Set(alert, text, kind, place);
        }

        /// <summary>Release로 거두기 전까지 남는 알림. 상태가 이어지는 동안 매 프레임 불러도 된다.</summary>
        public void Hold(string id, string text, AlertKind kind, Vector3? place = null)
        {
            Alert alert = Find(held, id);
            if (alert == null)
            {
                alert = Take(timed, id) ?? Create(id);
                alert.Held = true;
                held.Add(alert);
            }
            Keep(alert);
            Set(alert, text, kind, place);
        }

        /// <summary>그 이름의 남는 알림을 거둔다. 없으면 아무 일도 없다. 줄은 흐려진 뒤에 치운다.</summary>
        public void Release(string id)
        {
            Alert alert = Find(held, id);
            if (alert != null) Leave(alert);
        }

        /// <summary>그 이름의 알림이 아직 있는지 여부. 자리가 없어 보이지 않는 것도 포함하고, 사라지는 중인 것은 뺀다.</summary>
        public bool Contains(string id)
        {
            Alert alert = Find(held, id) ?? Find(timed, id);
            return alert != null && alert.GoneAt <= 0f;
        }

        /// <summary>그 이름의 알림이 보이고 있으면 그 줄을 돌려준다. 없으면 null.</summary>
        public Button GetRow(string id)
        {
            Alert alert = Find(held, id) ?? Find(timed, id);
            return alert != null && alert.Row.parent != null ? alert.Row : null;
        }

        private void LateUpdate()
        {
            if (hud.IsVisible && !input.IsMenuOnly)
            {
                foreach (Alert alert in timed)
                {
                    alert.Left -= Time.unscaledDeltaTime;
                    if (alert.Left <= 0f) Leave(alert);
                }
            }
            Remove(held);
            Remove(timed);
            Arrange();
        }

        // 흐려지기 시작한다. 이미 사라지는 중이면 그대로 둔다
        private static void Leave(Alert alert)
        {
            if (alert.GoneAt > 0f) return;

            alert.GoneAt = Time.unscaledTime + UiMotion.Seconds(alert.Row);
            UiMotion.Fade(alert.Row, true);
        }

        // 사라지던 알림을 다시 알리면 되돌린다
        private static void Keep(Alert alert)
        {
            if (alert.GoneAt <= 0f) return;

            alert.GoneAt = 0f;
            UiMotion.Fade(alert.Row, false);
        }

        private static void Remove(List<Alert> alerts)
        {
            for (int i = alerts.Count - 1; i >= 0; i--)
            {
                if (alerts[i].GoneAt <= 0f || Time.unscaledTime < alerts[i].GoneAt) continue;

                alerts[i].Row.RemoveFromHierarchy();
                alerts.RemoveAt(i);
            }
        }

        // 보여줄 순서대로 줄을 놓는다. 자리가 바뀌지 않는 줄은 건드리지 않아, 누르는 동안에도 그대로 있다
        private void Arrange()
        {
            int index = 0;
            index = Arrange(held, index);
            index = Arrange(timed, index);
            while (List.childCount > index) List.RemoveAt(List.childCount - 1);
        }

        private int Arrange(List<Alert> alerts, int index)
        {
            foreach (Alert alert in alerts)
            {
                if (index >= MaxShown) break;
                if (index >= List.childCount || List[index] != alert.Row) List.Insert(index, alert.Row);
                index++;
            }
            return index;
        }

        private Alert Create(string id)
        {
            var alert = new Alert { Id = id };
            alert.Row = new Button(() =>
            {
                if (hud.CanControl && alert.Place.HasValue) cameraRig.Focus(alert.Place.Value);
            }) { focusable = false };
            alert.Row.AddToClassList("alert");
            alert.Row.AddToClassList(UiMotion.Motion);
            alert.Row.AddToClassList("motion-side");
            UiMotion.Appear(alert.Row);
            return alert;
        }

        private static void Set(Alert alert, string text, AlertKind kind, Vector3? place)
        {
            alert.Row.text = text;
            alert.Place = place;
            alert.Row.EnableInClassList("alert--link", place.HasValue);
            // 볼 곳이 없는 알림은 뒤의 맵 클릭을 막지 않는다
            alert.Row.pickingMode = place.HasValue ? PickingMode.Position : PickingMode.Ignore;
            alert.Row.EnableInClassList("alert--good", kind == AlertKind.Good);
            alert.Row.EnableInClassList("alert--warn", kind == AlertKind.Warn);
            alert.Row.EnableInClassList("alert--danger", kind == AlertKind.Danger);
        }

        private static Alert Find(List<Alert> alerts, string id)
        {
            foreach (Alert alert in alerts)
            {
                if (alert.Id == id) return alert;
            }
            return null;
        }

        private static Alert Take(List<Alert> alerts, string id)
        {
            Alert alert = Find(alerts, id);
            if (alert != null) alerts.Remove(alert);
            return alert;
        }
    }
}
