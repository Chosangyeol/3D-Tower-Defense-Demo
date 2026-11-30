using TowerDefense.Structures;
using UnityEngine;

namespace TowerDefense.UI
{
    /// <summary>
    /// 프로토타입용 임시 체력 막대. 다친 설치물 위에 보여준다. 정식 UI가 생기면 교체한다.
    /// </summary>
    public class StructureHealthBars : MonoBehaviour
    {
        private const float Width = 44f;
        private const float Height = 6f;

        [SerializeField] private StructureRegistry registry;
        [SerializeField] private Camera viewCamera;
        [SerializeField] private ResearchPanel researchPanel;
        [SerializeField] private HudRoot hud;
        [Tooltip("설치물의 바닥에서 이만큼 위에 띄운다")]
        [SerializeField, Min(0f)] private float height = 2.8f;

        private void OnGUI()
        {
            if (researchPanel.IsOpen) return;

            // 다른 화면과 안내보다 뒤에 그린다
            GUI.depth = 20;
            Color previous = GUI.color;
            foreach (Structure structure in registry.Placed)
            {
                if (!structure.IsDamaged) continue;

                // 위에 타워가 있으면 타워에 가리지 않게 그만큼 높이 띄운다
                float lift = height + (structure.Rider != null ? structure.Definition.MountHeight : 0f);
                Vector3 screen = viewCamera.WorldToScreenPoint(structure.transform.position + Vector3.up * lift);
                if (screen.z <= 0f) continue;

                var area = new Rect(screen.x - Width * 0.5f, Screen.height - screen.y, Width, Height);
                if (hud.Covers(area.center)) continue;

                float ratio = structure.Health.Current / structure.Health.Max;
                GUI.color = new Color(0.05f, 0.05f, 0.05f, 0.85f);
                GUI.DrawTexture(area, Texture2D.whiteTexture);
                GUI.color = Color.Lerp(new Color(0.9f, 0.25f, 0.2f), new Color(0.35f, 0.85f, 0.35f), ratio);
                GUI.DrawTexture(new Rect(area.x + 1f, area.y + 1f, (area.width - 2f) * ratio, area.height - 2f),
                    Texture2D.whiteTexture);
            }
            GUI.color = previous;
        }
    }
}
