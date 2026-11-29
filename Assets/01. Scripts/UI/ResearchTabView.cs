using TowerDefense.Structures;
using TowerDefense.Upgrades;
using UnityEngine;

namespace TowerDefense.UI
{
    /// <summary>연구소의 "연구" 탭. 진행 상황을 보여주고 연구 화면을 연다.</summary>
    public class ResearchTabView : StructureTab
    {
        [SerializeField] private ResearchState research;
        [SerializeField] private ResearchPanel panel;

        public override string Title => "연구";

        /// <summary>연구 화면 열기 버튼 영역.</summary>
        public Rect GetOpenRect(Rect area)
        {
            return new Rect(area.x, area.yMax - 30f, area.width, 28f);
        }

        public override bool AppliesTo(Structure structure)
        {
            return structure != null && structure.Definition == research.Lab;
        }

        public override void Draw(Rect area, Structure structure, GUIStyle text)
        {
            int completed = 0;
            foreach (UpgradeDefinition upgrade in research.All)
            {
                if (research.IsCompleted(upgrade)) completed++;
            }
            GUI.Label(new Rect(area.x, area.y, area.width, 40f), $"완료한 연구 {completed}/{research.All.Count}", text);
            GUI.Box(GetOpenRect(area), "연구 화면 열기 (U)", GUI.skin.button);
        }

        public override void Click(Vector2 point, Rect area, Structure structure)
        {
            if (GetOpenRect(area).Contains(point)) panel.SetOpen(true);
        }
    }
}
