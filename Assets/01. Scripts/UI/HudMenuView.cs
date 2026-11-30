using TowerDefense.Augments;
using TowerDefense.Game;
using TowerDefense.Upgrades;
using TowerDefense.World;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerDefense.UI
{
    /// <summary>
    /// 플레이 화면의 나머지: 왼쪽의 연구·일자리 버튼, 왼쪽 아래의 얻은 증강, 오른쪽 아래의 접어 두는 조작 안내.
    /// </summary>
    public class HudMenuView : MonoBehaviour
    {
        private const string BuildHelp =
            "WASD·화면 가장자리·미니맵: 이동 · 휠: 줌 · Q/E: 회전\nZ/X/C/V: 건물 분류 · 1~9: 설치\n"
            + "Shift+클릭: 연속 설치 · 우클릭/ESC: 취소·접기\n설치물 클릭: 선택 · U: 연구 · J: 일자리 · Tab: 전투 모드\n"
            + "F: 2배속 · Space: 일시정지";
        private const string CombatHelp =
            "WASD: 이동 · Shift: 달리기 · Space: 점프 · 마우스: 시점\n좌클릭: 마법 · 화면의 스킬 키: 지원 스킬\n"
            + "Tab: 배치 모드";

        [SerializeField] private HudRoot hud;
        [SerializeField] private GameModeController modeController;
        [SerializeField] private ResearchState research;
        [SerializeField] private ResearchPanel researchPanel;
        [SerializeField] private JobPanel jobPanel;
        [SerializeField] private AugmentSystem augments;
        [SerializeField] private MapGenerator generator;

        private Button researchButton;
        private Button jobButton;
        private Button helpButton;
        private Label help;
        private Label augmentList;

        public bool IsHelpOpen { get; private set; }

        /// <summary>일자리 버튼의 영역. 화면 좌표(왼쪽 위 기준). 아직 배치되지 않았으면 빈 영역.</summary>
        public Rect JobButtonRect => hud.GetScreenRect(jobButton);

        private void Start()
        {
            researchButton = hud.Find<Button>("research");
            jobButton = hud.Find<Button>("jobs");
            helpButton = hud.Find<Button>("help-button");
            help = hud.Find<Label>("help");
            augmentList = hud.Find<Label>("augments");

            researchButton.clicked += OnResearch;
            jobButton.clicked += OnJobs;
            helpButton.clicked += OnHelp;
        }

        private void OnResearch()
        {
            if (hud.CanControl) researchPanel.SetOpen(true);
        }

        private void OnJobs()
        {
            if (hud.CanControl) jobPanel.SetOpen(!jobPanel.IsOpen);
        }

        private void OnHelp()
        {
            IsHelpOpen = !IsHelpOpen;
        }

        private void LateUpdate()
        {
            bool build = modeController.CurrentMode == GameMode.Build;
            HudRoot.Show(hud.Find("menu-column"), build);
            researchButton.text = research.HasLab ? "연구 (U)" : "연구 · 연구소 필요";
            researchButton.EnableInClassList("td-button--off", !research.HasLab);
            jobButton.text = jobPanel.IsOpen ? "일자리 닫기 (J)" : "일자리 (J)";
            jobButton.EnableInClassList("td-button--on", jobPanel.IsOpen);

            helpButton.EnableInClassList("td-button--on", IsHelpOpen);
            HudRoot.Show(help, IsHelpOpen);
            help.text = (build ? BuildHelp : CombatHelp) + $"\n맵 번호 {generator.Seed}";
            // 전투 모드에서는 화면 아래를 스킬이 쓴다
            HudRoot.Show(hud.Find("bottom-right"), build);

            string acquired = DescribeAugments();
            augmentList.text = acquired;
            HudRoot.Show(augmentList, build && acquired.Length > 0);
        }

        private string DescribeAugments()
        {
            string text = "";
            foreach (AugmentDefinition augment in augments.Acquired)
            {
                int count = augments.GetStacks(augment);
                text += $"\n{augment.DisplayName}{(count > 1 ? $" ×{count}" : "")}";
            }
            return text.Length > 0 ? "증강" + text : "";
        }
    }
}
