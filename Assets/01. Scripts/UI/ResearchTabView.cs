using TowerDefense.Controls;
using TowerDefense.Structures;
using TowerDefense.Upgrades;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerDefense.UI
{
    /// <summary>연구소의 "연구" 탭. 진행 상황을 보여주고 연구 화면을 연다.</summary>
    public class ResearchTabView : StructureTab
    {
        [SerializeField] private HudRoot hud;
        [SerializeField] private ResearchState research;
        [SerializeField] private ResearchPanel panel;
        [SerializeField] private GameInput input;

        private Label progress;

        public override string Title => "연구";
        /// <summary>연구 화면 열기 버튼.</summary>
        public Button OpenButton { get; private set; }

        public override bool AppliesTo(Structure structure)
        {
            return structure != null && structure.Definition == research.Lab;
        }

        public override VisualElement CreateContent()
        {
            var content = new VisualElement { pickingMode = PickingMode.Ignore };
            progress = new Label { pickingMode = PickingMode.Ignore };
            progress.AddToClassList("text");
            content.Add(progress);
            OpenButton = new Button(() =>
            {
                if (hud.CanControl) panel.SetOpen(true);
            }) { focusable = false };
            OpenButton.AddToClassList("td-button");
            OpenButton.AddToClassList("window__wide");
            content.Add(OpenButton);
            return content;
        }

        public override void Refresh(Structure structure)
        {
            int completed = 0;
            foreach (UpgradeDefinition upgrade in research.All)
            {
                if (research.IsCompleted(upgrade)) completed++;
            }
            progress.text = $"완료한 연구 {completed}/{research.All.Count}";
            OpenButton.text = $"연구 화면 열기 ({input.KeyText(input.Research)})";
        }
    }
}
