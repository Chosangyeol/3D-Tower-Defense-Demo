using System;
using TowerDefense.Controls;
using TowerDefense.Game;
using TowerDefense.Placement;
using TowerDefense.Saving;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace TowerDefense.UI
{
    /// <summary>
    /// 게임 씬의 메뉴 키(ESC)를 맡는 곳과, 게임 중의 메뉴. 메뉴 키는 위에 열린 것부터 닫는다: 설정, 확인 창, 메뉴.
    /// 닫을 것(설치 모드·선택·펼친 분류·연구·일자리)이 없으면 메뉴를 열고 게임을 멈춘다.
    /// 증강을 고르는 동안과 판이 끝난 뒤에는 열지 않는다. 시작 화면으로 갈 때는 판을 저장하고, 진행 중인 판을
    /// 버리는 것(다시 시작)은 한 번 더 묻고 저장도 지운다.
    /// </summary>
    public class PauseMenu : MonoBehaviour
    {
        [SerializeField] private HudRoot hud;
        [SerializeField] private GameInput input;
        [SerializeField] private GamePause pause;
        [SerializeField] private MatchController match;
        [SerializeField] private GameSetup setup;
        [SerializeField] private GameModeController modeController;
        [SerializeField] private SettingsPanel settings;
        [SerializeField] private ResearchPanel research;
        [SerializeField] private JobPanel jobs;
        [SerializeField] private PlacementController placement;
        [SerializeField] private MatchSaver saver;

        private VisualElement screen;
        private VisualElement menu;
        private VisualElement confirm;
        private Label question;
        private Action confirmed;
        // 지난 프레임에 다른 것이 닫을 수 있는 상태였는지. 같은 키를 받는 쪽이 먼저 닫아도 메뉴가 열리지 않게 한다
        private bool wasClosable;
        private bool wasRebinding;

        public bool IsOpen { get; private set; }
        /// <summary>확인 창이 떠 있는지 여부.</summary>
        public bool IsAsking => confirmed != null;
        public Button ResumeButton { get; private set; }
        public Button SettingsButton { get; private set; }
        public Button RestartButton { get; private set; }
        public Button ReselectButton { get; private set; }
        public Button TitleButton { get; private set; }
        public Button YesButton { get; private set; }
        public Button NoButton { get; private set; }

        /// <summary>게임을 멈추고 메뉴를 연다. 판이 끝났거나 다른 것이 게임을 멈췄으면 열지 않는다.</summary>
        public bool Open()
        {
            if (IsOpen || pause.IsPaused || match.Result != MatchResult.InProgress) return false;

            IsOpen = true;
            confirmed = null;
            pause.SetPaused(true);
            Apply();
            return true;
        }

        public void Close()
        {
            if (!IsOpen) return;

            IsOpen = false;
            confirmed = null;
            pause.SetPaused(false);
            Apply();
        }

        private void Start()
        {
            screen = hud.Find("pause-screen");
            menu = hud.Find("pause-menu");
            confirm = hud.Find("pause-confirm");

            menu.Add(ScreenParts.Label("메뉴", "bold", "screen__title", "pause__title"));
            ResumeButton = ScreenParts.Button("계속하기  ESC", Close, "pause__button");
            SettingsButton = ScreenParts.Button("설정", () => settings.Open(), "pause__button");
            RestartButton = ScreenParts.Button("바로 다시 시작",
                () => Ask("같은 제약으로 처음부터 다시 시작할까요?", SceneEntry.Play), "pause__button");
            ReselectButton = ScreenParts.Button("제약 바꿔 시작",
                () => Ask("제약을 다시 고르고 처음부터 시작할까요?", SceneEntry.Constraints), "pause__button");
            TitleButton = ScreenParts.Button("저장하고 시작 화면으로", LeaveToTitle, "pause__button");
            foreach (Button button in new[]
                     { ResumeButton, SettingsButton, RestartButton, ReselectButton, TitleButton })
            {
                menu.Add(button);
            }

            question = ScreenParts.Label("", "pause__question");
            confirm.Add(question);
            confirm.Add(ScreenParts.Label("진행 중인 판이 사라집니다", "warn", "pause__question"));
            VisualElement row = ScreenParts.Group("row", "pause__answers");
            NoButton = ScreenParts.Button("아니요  ESC", () => Answer(false), "pause__answer");
            YesButton = ScreenParts.Button("예", () => Answer(true), "pause__answer");
            row.Add(NoButton);
            row.Add(YesButton);
            confirm.Add(row);
            Apply();
        }

        private void OnEnable()
        {
            input.Menu.performed += OnMenu;
            match.Ended += OnMatchEnded;
        }

        private void OnDisable()
        {
            input.Menu.performed -= OnMenu;
            match.Ended -= OnMatchEnded;
        }

        // 메뉴를 연 프레임에 판이 끝나면 결과 화면을 위해 닫는다
        private void OnMatchEnded(MatchResult result)
        {
            if (!IsOpen) return;

            settings.Close();
            Close();
        }

        private void LateUpdate()
        {
            wasRebinding = input.IsRebinding;
            wasClosable = research.IsOpen || jobs.IsOpen
                          || (modeController.CurrentMode == GameMode.Build
                              && (placement.Placing != null || placement.Selected != null
                                                            || placement.OpenCategory != null));
            Apply();
        }

        private void OnMenu(InputAction.CallbackContext context)
        {
            // 키를 바꾸는 중의 ESC는 취소다
            if (wasRebinding || input.IsRebinding) return;

            if (settings.IsOpen) settings.Close();
            else if (IsAsking) Answer(false);
            else if (IsOpen) Close();
            else if (!wasClosable) Open();
        }

        // 저장하지 못하면 판을 잃게 되므로 그때만 묻는다
        private void LeaveToTitle()
        {
            if (saver.Save()) match.Restart(SceneEntry.Title);
            else Ask("저장하지 못했습니다. 그래도 시작 화면으로 갈까요?", SceneEntry.Title);
        }

        private void Ask(string text, SceneEntry entry)
        {
            question.text = text;
            confirmed = () =>
            {
                // 새 판을 고른 것은 지금 판과 저장을 버리는 것이다
                if (entry != SceneEntry.Title) saver.DeleteSave();
                match.Restart(entry);
            };
            Apply();
        }

        private void Answer(bool yes)
        {
            Action action = confirmed;
            confirmed = null;
            Apply();
            if (yes) action?.Invoke();
        }

        private void Apply()
        {
            if (screen == null) return;

            HudRoot.Show(screen, IsOpen);
            HudRoot.Show(menu, !IsAsking);
            HudRoot.Show(confirm, IsAsking);
            HudRoot.Show(ReselectButton, RunRecord.IsConstraintUnlocked(setup.Campaign));
        }
    }
}
