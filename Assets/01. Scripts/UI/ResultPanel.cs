using TowerDefense.Controls;
using TowerDefense.Game;
using TowerDefense.Records;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerDefense.UI
{
    /// <summary>
    /// 판이 끝나면 전체 화면으로 보여주는 결과: 승패와 시간, 지금까지의 최고 기록, 이번 판의 기록(ReportView),
    /// 바로 다시 시작·제약 바꿔 시작·시작 화면으로. 바로 다시 시작은 다시 시작 키로도 한다.
    /// </summary>
    public class ResultPanel : MonoBehaviour
    {
        [SerializeField] private HudRoot hud;
        [SerializeField] private GameInput input;
        [SerializeField] private MatchController match;
        [SerializeField] private GameSetup setup;
        [SerializeField] private MatchRecorder recorder;

        private VisualElement screen;
        private bool built;

        /// <summary>결과를 보여주는 중인지 여부.</summary>
        public bool IsOpen => match.Result != MatchResult.InProgress;
        /// <summary>이번 판의 기록을 보여주는 화면 요소.</summary>
        public ReportView Report { get; private set; }
        public Button RestartButton { get; private set; }
        public Button ReselectButton { get; private set; }
        public Button TitleButton { get; private set; }

        private void Start()
        {
            screen = hud.Find("result-screen");
            Report = new ReportView();
            hud.Find("result-report").Add(Report);

            VisualElement footer = hud.Find("result-buttons");
            RestartButton = ScreenParts.Button("", () => match.Restart(SceneEntry.Play));
            ReselectButton = ScreenParts.Button("제약 바꿔 시작", () => match.Restart(SceneEntry.Constraints));
            TitleButton = ScreenParts.Button("시작 화면으로", () => match.Restart(SceneEntry.Title));
            footer.Add(RestartButton);
            footer.Add(ReselectButton);
            footer.Add(TitleButton);
        }

        private void LateUpdate()
        {
            HudRoot.Show(screen, IsOpen);
            if (!IsOpen) return;

            // 기록은 판이 끝나는 순간에 만들어진다
            if (!built && recorder.Report != null) Build(recorder.Report);
            RestartButton.text = $"바로 다시 시작  {input.KeyText(input.Restart)}";
            HudRoot.Show(ReselectButton, RunRecord.IsConstraintUnlocked(setup.Campaign));
            Report.UpdateColors();
        }

        // 끝난 판의 내용은 바뀌지 않으므로 한 번만 채운다
        private void Build(MatchReport report)
        {
            built = true;
            CampaignDefinition campaign = setup.Campaign;
            string time = ScreenParts.Clock(report.seconds);

            Label title = hud.Find<Label>("result-title");
            title.text = report.victory ? "클리어!" : "패배";
            title.EnableInClassList("result__title--victory", report.victory);
            hud.Find<Label>("result-summary").text = report.victory
                ? $"{time} · 남은 기지 체력 {Mathf.CeilToInt(report.baseHealth)}/{report.baseMax:0} · 난이도 {report.score}"
                : $"{time} 버팀 · 기지가 파괴되었습니다 · 난이도 {report.score}";
            string records = $"가장 오래 버틴 시간 {ScreenParts.Clock(RunRecord.BestSeconds(campaign))} · "
                             + $"클리어 {RunRecord.ClearCount(campaign)}회 · 최고 난이도 {RunRecord.BestScore(campaign)}";
            if (report.victory && RunRecord.ClearCount(campaign) == 1) records += " · 제약이 해금되었습니다";
            hud.Find<Label>("result-records").text = records;
            Report.Show(report);
        }
    }
}
