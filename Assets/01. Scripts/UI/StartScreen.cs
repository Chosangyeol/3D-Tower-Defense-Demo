using System.Collections.Generic;
using System.Linq;
using TowerDefense.Controls;
using TowerDefense.Game;
using TowerDefense.Records;
using TowerDefense.Saving;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace TowerDefense.UI
{
    /// <summary>시작 화면의 면.</summary>
    public enum StartPage
    {
        Main,        // 가운데의 메뉴
        Constraints, // 게임 시작 뒤의 제약 선택
        Records      // 지난 판의 기록
    }

    /// <summary>
    /// 게임을 켜면 나오는 시작 화면. 게임 씬과 나뉜 씬에 있으며, 판의 시간은 게임 씬을 불러온 뒤부터 흐른다.
    /// 메뉴는 게임 시작, 이어하기(저장한 판이 있을 때 켜짐), 기록, 설정, 종료다. 저장한 판이 있는데 새 판을 시작하면
    /// 사라진다고 묻고 지운다.
    /// 한 번 클리어했으면 게임 시작에서 제약을 고른다. 고른 제약은 게임 씬이 만들어질 때 적용된다.
    /// 이 씬의 메뉴 키(ESC)는 여기에서 받아 위에 열린 것부터 닫는다.
    /// </summary>
    public class StartScreen : MonoBehaviour
    {
        [SerializeField] private ScreenRoot screens;
        [SerializeField] private GameContentDefinition content;
        [SerializeField] private GameInput input;
        [SerializeField] private SettingsPanel settings;

        private readonly List<Button> constraintButtons = new List<Button>();
        private readonly List<Button> recordButtons = new List<Button>();
        private List<ConstraintDefinition> selected = new List<ConstraintDefinition>();
        private List<MatchReport> history = new List<MatchReport>();
        private VisualElement screen;
        private VisualElement main;
        private VisualElement constraintPage;
        private VisualElement recordPage;
        private VisualElement constraintList;
        private VisualElement recordList;
        private Label score;
        private Label recordSummary;
        private Label recordEmpty;
        private Label recordTitle;
        private VisualElement confirm;
        private Label continueInfo;
        private SaveSlot slot;
        // 이어할 수 있는 저장. 없으면 null
        private MatchSave saved;
        // 지난 프레임에 키를 바꾸는 중이었는지
        private bool wasRebinding;

        private CampaignDefinition Campaign => content.Campaign;

        public StartPage Page { get; private set; }
        public Button StartButton { get; private set; }
        public Button ContinueButton { get; private set; }
        public Button RecordsButton { get; private set; }
        public Button SettingsButton { get; private set; }
        public Button QuitButton { get; private set; }
        /// <summary>저장한 판이 사라진다고 묻는 중인지 여부.</summary>
        public bool IsAsking { get; private set; }
        public Button DiscardButton { get; private set; }
        public Button KeepButton { get; private set; }
        /// <summary>제약을 고른 뒤 시작하는 버튼.</summary>
        public Button LaunchButton { get; private set; }
        public Button ConstraintBackButton { get; private set; }
        public Button RecordBackButton { get; private set; }
        /// <summary>고른 지난 판의 기록을 보여주는 화면 요소.</summary>
        public ReportView Report { get; private set; }

        public Button GetConstraintButton(int index) => constraintButtons[index];
        public Button GetRecordButton(int index) => recordButtons[index];
        public int RecordCount => recordButtons.Count;

        /// <summary>게임 시작. 제약을 고를 수 있으면 고르는 면으로 가고, 아니면 바로 시작한다.</summary>
        public void Begin()
        {
            if (RunRecord.IsConstraintUnlocked(Campaign)) ShowConstraints();
            else Launch();
        }

        /// <summary>고른 제약으로 판을 시작한다.</summary>
        public void Launch()
        {
            // 저장 칸은 하나라 새 판을 시작하면 저장한 판이 사라진다
            if (slot.Exists)
            {
                Ask(true);
                return;
            }
            if (Page == StartPage.Constraints) RunRecord.SaveSelection(Campaign, selected);
            SceneStart.Load(SceneEntry.Play);
        }

        /// <summary>저장한 판을 이어서 한다. 이어할 수 있는 저장이 없으면 아무 일도 없다.</summary>
        public void Continue()
        {
            if (saved == null) return;

            // 메뉴를 보여준 뒤에 데이터가 바뀌었을 수 있어 다시 확인한다
            string problem = slot.FindProblem(saved);
            if (problem != null)
            {
                saved = null;
                ShowContinue(problem);
                return;
            }
            SceneStart.Resume = saved;
            SceneStart.Load(SceneEntry.Continue);
        }

        /// <summary>묻는 중이면 그만두고, 메뉴가 아닌 면이면 메뉴로 돌아간다. 할 것이 없었으면 false.</summary>
        public bool Back()
        {
            if (IsAsking)
            {
                Ask(false);
                return true;
            }
            if (Page == StartPage.Main) return false;

            Show(StartPage.Main);
            return true;
        }

        public void ShowConstraints()
        {
            selected = RunRecord.SelectedConstraints(Campaign);
            Show(StartPage.Constraints);
        }

        public void ShowRecords()
        {
            history = RunRecord.History(Campaign);
            recordList.Clear();
            recordButtons.Clear();
            for (int i = 0; i < history.Count; i++)
            {
                int index = i;
                MatchReport report = history[i];
                string result = report.victory ? "클리어" : "패배";
                Button button = ScreenParts.Button(
                    $"{result} · {ScreenParts.Clock(report.seconds)} · 난이도 {report.score}\n"
                    + $"{report.playedAt} · 처치 {report.kills:#,0}", () => SelectRecord(index), "record");
                button.EnableInClassList("record--victory", report.victory);
                recordButtons.Add(button);
                recordList.Add(button);
            }
            recordSummary.text = $"클리어 {RunRecord.ClearCount(Campaign)}회 · "
                                 + $"가장 오래 버틴 시간 {ScreenParts.Clock(RunRecord.BestSeconds(Campaign))} · "
                                 + $"최고 난이도 {RunRecord.BestScore(Campaign)}";
            ScreenRoot.Show(recordEmpty, history.Count == 0);
            ScreenRoot.Show(Report, history.Count > 0);
            ScreenRoot.Show(recordTitle, history.Count > 0);
            if (history.Count > 0) SelectRecord(0);
            Show(StartPage.Records);
        }

        /// <summary>지난 판 하나를 골라 보여준다. 최근 것이 0번이다.</summary>
        public void SelectRecord(int index)
        {
            if (index < 0 || index >= history.Count) return;

            for (int i = 0; i < recordButtons.Count; i++)
            {
                recordButtons[i].EnableInClassList("td-button--on", i == index);
            }
            MatchReport report = history[index];
            string result = report.victory ? "클리어" : "패배";
            recordTitle.text = $"{report.playedAt} · {result} · {ScreenParts.Clock(report.seconds)} · "
                               + $"난이도 {report.score}";
            Report.Show(report);
        }

        private void Awake()
        {
            slot = new SaveSlot(content);
        }

        private void OnEnable()
        {
            input.Menu.performed += OnMenu;
        }

        private void OnDisable()
        {
            input.Menu.performed -= OnMenu;
        }

        private void Start()
        {
            // 전투 모드에서 판이 끝나 돌아왔어도 포인터를 쓸 수 있게 한다
            Time.timeScale = 1f;
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;

            screen = screens.Find("start-screen");
            main = screens.Find("start-main");
            constraintPage = screens.Find("start-constraints");
            recordPage = screens.Find("start-records");
            confirm = screens.Find("start-confirm");
            BuildConfirm();
            BuildMain();
            BuildConstraints();
            BuildRecords();

            ScreenRoot.Show(screen, true);
            bool reselect = SceneStart.Take() == SceneEntry.Constraints;
            if (reselect && RunRecord.IsConstraintUnlocked(Campaign)) ShowConstraints();
            else Show(StartPage.Main);
        }

        private void LateUpdate()
        {
            wasRebinding = input.IsRebinding;
            if (Page == StartPage.Constraints) RefreshConstraints();
            if (Page == StartPage.Records) Report.UpdateColors();
        }

        private void OnMenu(InputAction.CallbackContext context)
        {
            // 키를 바꾸는 중의 ESC는 취소다
            if (wasRebinding || input.IsRebinding) return;

            if (settings.IsOpen) settings.Close();
            else Back();
        }

        private void Show(StartPage page)
        {
            Page = page;
            IsAsking = false;
            Apply();
            if (page == StartPage.Constraints) RefreshConstraints();
            if (page == StartPage.Main) RefreshContinue();
        }

        private void Ask(bool asking)
        {
            IsAsking = asking;
            Apply();
        }

        // 묻는 동안에는 면을 감춘다
        private void Apply()
        {
            ScreenRoot.Show(main, !IsAsking && Page == StartPage.Main);
            ScreenRoot.Show(constraintPage, !IsAsking && Page == StartPage.Constraints);
            ScreenRoot.Show(recordPage, !IsAsking && Page == StartPage.Records);
            ScreenRoot.Show(confirm, IsAsking);
        }

        private void Discard()
        {
            slot.Delete();
            Ask(false);
            Launch();
        }

        // 저장 파일은 메뉴를 보여줄 때만 읽는다
        private void RefreshContinue()
        {
            saved = slot.Read(out string problem);
            ShowContinue(problem);
        }

        private void ShowContinue(string problem)
        {
            ContinueButton.EnableInClassList("td-button--off", saved == null);
            string text = problem != null ? $"이어할 수 없습니다: {problem}"
                : saved != null
                    ? $"{ScreenParts.Clock(saved.clock.elapsed)} · 난이도 {saved.score} · {saved.savedAt} 저장"
                    : "";
            continueInfo.text = text;
            continueInfo.EnableInClassList("warn", problem != null);
            ScreenRoot.Show(continueInfo, text.Length > 0);
        }

        private void BuildMain()
        {
            StartButton = ScreenParts.Button("게임 시작", Begin, "start__button");
            ContinueButton = ScreenParts.Button("이어하기", Continue, "start__button");
            RecordsButton = ScreenParts.Button("기록", ShowRecords, "start__button");
            SettingsButton = ScreenParts.Button("설정", () => settings.Open(), "start__button");
            QuitButton = ScreenParts.Button("종료", Quit, "start__button");
            foreach (Button button in new[] { StartButton, ContinueButton, RecordsButton, SettingsButton, QuitButton })
            {
                main.Add(button);
            }
            continueInfo = ScreenParts.Label("", "muted", "start__continue");
            main.Insert(main.IndexOf(ContinueButton) + 1, continueInfo);
        }

        private void BuildConfirm()
        {
            confirm.Add(ScreenParts.Label("새 판을 시작할까요?", "pause__question"));
            confirm.Add(ScreenParts.Label("저장한 판이 사라집니다", "warn", "pause__question"));
            VisualElement row = ScreenParts.Group("row", "pause__answers");
            KeepButton = ScreenParts.Button("아니요  ESC", () => Ask(false), "pause__answer");
            DiscardButton = ScreenParts.Button("예", Discard, "pause__answer");
            row.Add(KeepButton);
            row.Add(DiscardButton);
            confirm.Add(row);
        }

        private void BuildConstraints()
        {
            constraintPage.Add(ScreenParts.Label("제약 선택", "bold", "screen__title"));
            constraintPage.Add(ScreenParts.Label("고른 제약만큼 어려워지고 난이도 점수가 오릅니다", "muted"));
            constraintList = ScreenParts.Group("constraint-list");
            constraintPage.Add(constraintList);
            foreach (ConstraintDefinition constraint in Campaign.Constraints)
            {
                if (constraint == null) continue;

                ConstraintDefinition picked = constraint;
                Button button = ScreenParts.Button("", () =>
                {
                    if (!selected.Remove(picked)) selected.Add(picked);
                }, "constraint");
                button.Add(ScreenParts.Label($"{constraint.DisplayName}  (+{constraint.Score})", "bold"));
                button.Add(ScreenParts.Label(constraint.Description, "constraint__description"));
                button.userData = constraint;
                constraintButtons.Add(button);
                constraintList.Add(button);
            }
            score = ScreenParts.Label("", "gold", "constraint__score");
            constraintPage.Add(score);
            VisualElement footer = ScreenParts.Group("row", "start__footer");
            ConstraintBackButton = ScreenParts.Button("뒤로  ESC", () => Back(), "start__footer-button");
            LaunchButton = ScreenParts.Button("시작", Launch, "start__footer-button");
            footer.Add(ConstraintBackButton);
            footer.Add(LaunchButton);
            constraintPage.Add(footer);
        }

        private void RefreshConstraints()
        {
            foreach (Button button in constraintButtons)
            {
                button.EnableInClassList("td-button--on", selected.Contains((ConstraintDefinition)button.userData));
            }
            score.text = $"난이도 {selected.Sum(constraint => constraint.Score)}";
        }

        private void BuildRecords()
        {
            VisualElement header = ScreenParts.Group("screen__header");
            header.Add(ScreenParts.Label("기록", "bold", "screen__title"));
            recordSummary = ScreenParts.Label("", "muted", "records__summary");
            header.Add(recordSummary);
            RecordBackButton = ScreenParts.Button("뒤로  ESC", () => Back());
            header.Add(RecordBackButton);
            recordPage.Add(header);

            VisualElement body = ScreenParts.Group("records__body");
            recordPage.Add(body);
            var scroll = new ScrollView();
            scroll.AddToClassList("panel");
            scroll.AddToClassList("records__list");
            recordList = scroll.contentContainer;
            body.Add(scroll);
            VisualElement detail = ScreenParts.Group("records__detail");
            recordTitle = ScreenParts.Label("", "records__title");
            recordEmpty = ScreenParts.Label("아직 끝낸 판이 없습니다", "muted", "records__empty");
            Report = new ReportView();
            detail.Add(recordTitle);
            detail.Add(recordEmpty);
            detail.Add(Report);
            body.Add(detail);
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
