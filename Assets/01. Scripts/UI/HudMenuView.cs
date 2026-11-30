using TowerDefense.Augments;
using TowerDefense.Controls;
using TowerDefense.Game;
using TowerDefense.Structures;
using TowerDefense.Upgrades;
using TowerDefense.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace TowerDefense.UI
{
    /// <summary>
    /// 플레이 화면의 나머지: 왼쪽의 연구·일자리 버튼, 왼쪽 아래의 얻은 증강, 오른쪽 아래의 접어 두는 조작 안내.
    /// </summary>
    public class HudMenuView : MonoBehaviour
    {
        [SerializeField] private HudRoot hud;
        [SerializeField] private GameInput input;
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
            researchButton.text = research.HasLab ? $"연구 ({input.KeyText(input.Research)})" : "연구 · 연구소 필요";
            researchButton.EnableInClassList("td-button--off", !research.HasLab);
            string jobKey = input.KeyText(input.Jobs);
            jobButton.text = jobPanel.IsOpen ? $"일자리 닫기 ({jobKey})" : $"일자리 ({jobKey})";
            jobButton.EnableInClassList("td-button--on", jobPanel.IsOpen);

            helpButton.EnableInClassList("td-button--on", IsHelpOpen);
            HudRoot.Show(help, IsHelpOpen);
            help.text = (build ? DescribeBuildKeys() : DescribeCombatKeys()) + $"\n맵 번호 {generator.Seed}";
            // 전투 모드에서는 화면 아래를 스킬이 쓴다
            HudRoot.Show(hud.Find("bottom-right"), build);

            string acquired = DescribeAugments();
            augmentList.text = acquired;
            HudRoot.Show(augmentList, build && acquired.Length > 0);
        }

        // 바꾼 키를 따라 적는다
        private string DescribeBuildKeys()
        {
            string categories = $"{Key(input.Category(BuildCategory.Basic))}/{Key(input.Category(BuildCategory.Tower))}/"
                                + $"{Key(input.Category(BuildCategory.Production))}/"
                                + $"{Key(input.Category(BuildCategory.Special))}";
            return $"{Directions(input.Pan)}·화면 가장자리·미니맵: 이동 · 휠: 줌 · "
                   + $"{input.Rotate.GetBindingDisplayString(1)}/{input.Rotate.GetBindingDisplayString(2)}: 회전\n"
                   + $"{categories}: 건물 분류 · {Key(input.Slot(0))}~{Key(input.Slot(GameInput.SlotCount - 1))}: 설치\n"
                   + $"{Key(input.KeepPlacing)}+클릭: 연속 설치 · 우클릭/ESC: 취소·접기 · ESC: 메뉴\n"
                   + $"설치물 클릭: 선택 · {Key(input.Research)}: 연구 · {Key(input.Jobs)}: 일자리 · "
                   + $"{Key(input.ToggleMode)}: 전투 모드\n"
                   + $"{Key(input.ToggleSpeed)}: 2배속 · {Key(input.TogglePause)}: 일시정지";
        }

        private string DescribeCombatKeys()
        {
            return $"{Directions(input.Move)}: 이동 · {Key(input.Sprint)}: 달리기 · {Key(input.Jump)}: 점프 · 마우스: 시점\n"
                   + $"{Key(input.Cast)}: 마법 · 화면의 스킬 키: 지원 스킬\n"
                   + $"{Key(input.ToggleMode)}: 배치 모드 · ESC: 메뉴";
        }

        private string Key(InputAction action)
        {
            return input.KeyText(action);
        }

        // 위·아래·왼쪽·오른쪽의 키. 처음 하나는 합친 입력 자체다
        private static string Directions(InputAction action)
        {
            return action.GetBindingDisplayString(1) + action.GetBindingDisplayString(3)
                   + action.GetBindingDisplayString(2) + action.GetBindingDisplayString(4);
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
