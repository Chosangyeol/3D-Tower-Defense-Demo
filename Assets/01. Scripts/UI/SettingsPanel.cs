using System;
using System.Collections.Generic;
using System.Linq;
using TowerDefense.Controls;
using TowerDefense.Options;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UIElements;

namespace TowerDefense.UI
{
    /// <summary>설정 화면의 탭.</summary>
    public enum SettingsTab
    {
        Controls,  // 시점
        Display,   // 화면
        Interface, // 글자 크기와 탑뷰 이동
        Keys       // 키
    }

    /// <summary>
    /// 개인 설정 화면. 시작 화면과 게임 중의 메뉴가 함께 쓴다. 바꾸면 바로 적용하고 저장한다.
    /// "기본값으로"는 키 탭에서는 키를, 다른 탭에서는 나머지 설정 전체를 되돌린다.
    /// </summary>
    public class SettingsPanel : MonoBehaviour
    {
        // 키를 바꾼 직후의 클릭은 받지 않는다. 새 키로 누른 클릭이 다시 기다리게 만들지 않는다
        private const float AfterRebind = 0.3f;

        private static readonly (SettingsTab tab, string label)[] Tabs =
        {
            (SettingsTab.Controls, "조작"), (SettingsTab.Display, "화면"), (SettingsTab.Interface, "인터페이스"),
            (SettingsTab.Keys, "키 설정")
        };

        [FormerlySerializedAs("hud")]
        [SerializeField] private ScreenRoot screens;
        [SerializeField] private GameInput input;

        private readonly Dictionary<SettingsTab, Button> tabButtons = new Dictionary<SettingsTab, Button>();
        // 지금 탭의 값을 화면에 맞추는 일
        private readonly List<Action> refreshers = new List<Action>();
        private readonly Dictionary<GameInput.KeyEntry, Button> keyButtons =
            new Dictionary<GameInput.KeyEntry, Button>();
        private VisualElement screen;
        private VisualElement body;
        private Label message;
        private GameInput.KeyEntry waiting;
        private float reboundAt = float.MinValue;

        public bool IsOpen { get; private set; }
        public SettingsTab Tab { get; private set; }
        public Button CloseButton { get; private set; }
        public Button ResetButton { get; private set; }
        /// <summary>키를 바꾼 결과나 쓸 수 없는 이유.</summary>
        public string Message => message.text;

        public Button GetTabButton(SettingsTab tab) => tabButtons[tab];

        /// <summary>지금 탭에서 그 조작의 키 버튼. 없으면 null.</summary>
        public Button GetKeyButton(GameInput.KeyEntry entry)
        {
            return keyButtons.TryGetValue(entry, out Button button) ? button : null;
        }

        public void Open()
        {
            IsOpen = true;
            ScreenRoot.Show(screen, true);
            Select(Tab);
        }

        public void Close()
        {
            input.CancelRebind();
            IsOpen = false;
            ScreenRoot.Show(screen, false);
        }

        public void Select(SettingsTab tab)
        {
            input.CancelRebind();
            Tab = tab;
            waiting = null;
            message.text = "";
            foreach (KeyValuePair<SettingsTab, Button> pair in tabButtons)
            {
                pair.Value.EnableInClassList("td-button--on", pair.Key == tab);
            }
            body.Clear();
            refreshers.Clear();
            keyButtons.Clear();
            switch (tab)
            {
                case SettingsTab.Controls: BuildControls(); break;
                case SettingsTab.Display: BuildDisplay(); break;
                case SettingsTab.Interface: BuildInterface(); break;
                default: BuildKeys(); break;
            }
            Refresh();
        }

        private void Start()
        {
            screen = screens.Find("settings-screen");
            body = screens.Find<ScrollView>("settings-body").contentContainer;
            message = screens.Find<Label>("settings-message");
            VisualElement tabs = screens.Find("settings-tabs");
            foreach ((SettingsTab tab, string label) in Tabs)
            {
                SettingsTab picked = tab;
                Button button = ScreenParts.Button(label, () => Select(picked), "settings__tab");
                tabButtons.Add(tab, button);
                tabs.Add(button);
            }
            VisualElement footer = screens.Find("settings-footer");
            ResetButton = ScreenParts.Button("기본값으로", ResetCurrent, "settings__footer-button");
            CloseButton = ScreenParts.Button("닫기  ESC", Close, "settings__footer-button");
            footer.Add(ResetButton);
            footer.Add(CloseButton);
        }

        private void LateUpdate()
        {
            if (IsOpen) Refresh();
        }

        private void Refresh()
        {
            foreach (Action refresh in refreshers) refresh();
        }

        private void ResetCurrent()
        {
            input.CancelRebind();
            switch (Tab)
            {
                case SettingsTab.Controls: UserSettings.ResetControls(); break;
                case SettingsTab.Display: UserSettings.ResetDisplay(); break;
                case SettingsTab.Interface: UserSettings.ResetInterface(); break;
                default: input.ResetBindings(); break;
            }
            Select(Tab);
        }

        private void BuildControls()
        {
            AddChoice("view", "전투 시점", () => UserSettings.FirstPerson ? "1인칭" : "3인칭",
                () => UserSettings.FirstPerson = !UserSettings.FirstPerson);
            AddStepper("look", "시점 감도", () => $"{UserSettings.LookSensitivity:0.0}배",
                step => UserSettings.LookSensitivity += step * 0.1f);
            AddToggle("invert", "상하 반전", () => UserSettings.InvertY, value => UserSettings.InvertY = value);
        }

        private void BuildDisplay()
        {
            // 같은 크기에 주사율만 다른 것은 하나로 본다
            List<Vector2Int> sizes = Screen.resolutions.Select(r => new Vector2Int(r.width, r.height)).Distinct()
                .OrderBy(size => size.x).ThenBy(size => size.y).ToList();
            AddStepper("resolution", "해상도",
                () => $"{UserSettings.Resolution.x} × {UserSettings.Resolution.y}",
                step =>
                {
                    if (sizes.Count == 0) return;

                    Vector2Int now = UserSettings.Resolution;
                    // 목록에 없는 크기면 가장 가까운 것에서 옮긴다
                    int index = sizes.FindIndex(size => size.x > now.x || (size.x == now.x && size.y >= now.y));
                    if (index < 0) index = sizes.Count - 1;
                    UserSettings.Resolution = sizes[Mathf.Clamp(index + step, 0, sizes.Count - 1)];
                });
            AddToggle("fullscreen", "전체 화면", () => UserSettings.FullScreen, value => UserSettings.FullScreen = value);
            AddToggle("vsync", "수직 동기화", () => UserSettings.VSync, value => UserSettings.VSync = value);
        }

        private void BuildInterface()
        {
            AddStepper("uiScale", "화면 글자·패널 크기", () => $"{UserSettings.UiScale * 100f:0}%",
                step => UserSettings.UiScale += step * 0.1f);
            AddToggle("edge", "화면 가장자리로 시점 이동", () => UserSettings.EdgeScroll,
                value => UserSettings.EdgeScroll = value);
            AddStepper("pan", "탑뷰 이동 속도", () => $"{UserSettings.PanSpeed:0.0}배",
                step => UserSettings.PanSpeed += step * 0.1f);
        }

        private void BuildKeys()
        {
            body.Add(ScreenParts.Label(
                "바꿀 조작의 키를 누른 뒤 새 키를 누르세요. ESC는 취소입니다. 마우스 클릭의 설치·선택과 ESC는 고정입니다",
                "muted", "settings__hint"));
            string group = null;
            foreach (GameInput.KeyEntry entry in input.Keys)
            {
                if (entry.Group != group)
                {
                    group = entry.Group;
                    body.Add(ScreenParts.Label(group, "bold", "settings__group"));
                }
                GameInput.KeyEntry picked = entry;
                VisualElement row = ScreenParts.Group("setting");
                row.Add(ScreenParts.Label(entry.Label, "setting__name"));
                Button button = ScreenParts.Button("", () => Rebind(picked), "setting__key");
                row.Add(button);
                body.Add(row);
                keyButtons.Add(entry, button);
                refreshers.Add(() =>
                {
                    button.text = waiting == picked ? "키를 누르세요…" : picked.Text;
                    button.EnableInClassList("td-button--on", waiting == picked);
                });
            }
        }

        private void Rebind(GameInput.KeyEntry entry)
        {
            if (input.IsRebinding || Time.unscaledTime - reboundAt < AfterRebind) return;

            waiting = entry;
            message.text = "";
            input.StartRebind(entry, result =>
            {
                reboundAt = Time.unscaledTime;
                if (waiting == entry) waiting = null;
                message.text = result ?? "";
            }, () =>
            {
                if (waiting == entry) waiting = null;
            });
        }

        private void AddStepper(string id, string label, Func<string> value, Action<int> step)
        {
            VisualElement row = ScreenParts.Group("setting");
            row.Add(ScreenParts.Label(label, "setting__name"));
            Button minus = ScreenParts.Button("−", () => step(-1), "setting__step");
            minus.name = id + "-minus";
            Label text = ScreenParts.Label("", "setting__value");
            text.name = id + "-value";
            Button plus = ScreenParts.Button("+", () => step(1), "setting__step");
            plus.name = id + "-plus";
            row.Add(minus);
            row.Add(text);
            row.Add(plus);
            body.Add(row);
            refreshers.Add(() => text.text = value());
        }

        // 누를 때마다 다음 것으로 바뀌는 항목
        private void AddChoice(string id, string label, Func<string> value, Action next)
        {
            VisualElement row = ScreenParts.Group("setting");
            row.Add(ScreenParts.Label(label, "setting__name"));
            Button choice = ScreenParts.Button("", next, "setting__toggle");
            choice.name = id;
            row.Add(choice);
            body.Add(row);
            refreshers.Add(() => choice.text = value());
        }

        private void AddToggle(string id, string label, Func<bool> value, Action<bool> set)
        {
            VisualElement row = ScreenParts.Group("setting");
            row.Add(ScreenParts.Label(label, "setting__name"));
            Button toggle = ScreenParts.Button("", () => set(!value()), "setting__toggle");
            toggle.name = id;
            row.Add(toggle);
            body.Add(row);
            refreshers.Add(() =>
            {
                toggle.text = value() ? "켜짐" : "꺼짐";
                toggle.EnableInClassList("td-button--on", value());
            });
        }
    }
}
