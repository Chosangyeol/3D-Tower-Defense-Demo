using System.Collections.Generic;
using TowerDefense.Economy;
using TowerDefense.Enemies;
using TowerDefense.Game;
using TowerDefense.Nests;
using TowerDefense.Spawning;
using UnityEngine;

namespace TowerDefense.UI
{
    /// <summary>
    /// 프로토타입용 임시 화면. 둥지의 레벨과 체력, 정예의 체력과 전진까지 남은 시간을 그 위에 보여주고,
    /// 정예의 예고와 둥지를 부숴 얻은 자원을 화면에 알린다. 정식 UI가 생기면 교체한다.
    /// </summary>
    public class NestView : MonoBehaviour
    {
        private const float LabelWidth = 170f;
        private const float BarWidth = 90f;
        // 둥지와 정예의 글자를 바닥에서 띄우는 높이
        private const float NestHeight = 6f;
        private const float EliteHeight = 3.2f;
        // 전투 모드에서는 이만큼 가까운 것만 보여준다
        private const float CombatRange = 90f;
        // 알림을 보여주는 시간(게임 속도와 상관없음)
        private const float NoticeSeconds = 4f;

        [SerializeField] private GameSetup setup;
        [SerializeField] private NestSystem nests;
        [SerializeField] private RoamingElites elites;
        [SerializeField] private EnemySpawner spawner;
        [SerializeField] private GameModeController modeController;
        [SerializeField] private Camera viewCamera;
        [SerializeField] private ResearchPanel researchPanel;
        [SerializeField] private ConstraintPanel constraintPanel;

        private GUIStyle label;
        private GUIStyle banner;
        private string notice = "";
        private float noticeUntil;

        /// <summary>지금 보여주는 알림. 없으면 빈 글자.</summary>
        public string Notice => Time.unscaledTime < noticeUntil ? notice : "";

        /// <summary>예고했거나 나타나 있는 정예의 안내. 없으면 빈 글자.</summary>
        public string DescribeElites()
        {
            string text = "";
            foreach (RoamingElites.Visit visit in elites.Visits)
            {
                if (text.Length > 0) text += "\n";
                text += visit.Enemy == null
                    ? $"정예 출현 {Clock(visit.Time - spawner.Elapsed)} 뒤 · 미니맵의 주황 십자"
                    : $"정예 출현 · {Clock(elites.GetStayLeft(visit))} 안에 처치하면 증강";
            }
            return text;
        }

        private void OnEnable()
        {
            nests.NestDestroyed += OnNestDestroyed;
        }

        private void OnDisable()
        {
            nests.NestDestroyed -= OnNestDestroyed;
        }

        private void OnNestDestroyed(Nest nest, IReadOnlyList<ResourceAmount> reward)
        {
            notice = $"{nest.Direction}쪽 둥지를 부쉈습니다 · {ResourceAmount.Describe(reward)}";
            noticeUntil = Time.unscaledTime + NoticeSeconds;
        }

        private void OnGUI()
        {
            if (researchPanel.IsOpen || constraintPanel.IsOpen) return;

            label ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerCenter, fontStyle = FontStyle.Bold };
            // 다른 화면과 안내보다 뒤에 그린다
            GUI.depth = 21;
            foreach (Nest nest in nests.Nests)
            {
                string state = nest.IsActive ? "" : " (조용함)";
                DrawMarker(nest.transform.position + Vector3.up * NestHeight, $"둥지 Lv.{nest.Level}{state}",
                    nest.Health.Current, nest.Health.Max, new Color(0.75f, 0.35f, 0.9f));
            }
            foreach (Enemy enemy in Enemy.Active)
            {
                if (!enemy.IsAlive || !IsElite(enemy)) continue;

                DrawMarker(enemy.transform.position + Vector3.up * EliteHeight, "정예", enemy.Health.Current,
                    enemy.Health.Max, new Color(1f, 0.68f, 0.1f));
            }

            GUI.depth = 0;
            string message = DescribeElites();
            if (Notice.Length > 0) message += (message.Length > 0 ? "\n" : "") + Notice;
            if (message.Length == 0) return;

            banner ??= new GUIStyle(GUI.skin.box) { fontSize = 15, alignment = TextAnchor.MiddleCenter };
            Vector2 size = banner.CalcSize(new GUIContent(message));
            // 맨 위의 대습격 안내와 보스 체력 아래, 미니맵 왼쪽에 놓는다
            GUI.Box(new Rect((Screen.width - size.x - 32f) * 0.5f, Screen.height * 0.17f, size.x + 32f, size.y + 12f),
                message, banner);
        }

        // 정예는 떠도는 것과 둥지를 지키는 것이 있다
        private bool IsElite(Enemy enemy)
        {
            NestDefinition nest = setup.Map.Nest;
            return enemy.Definition == setup.Campaign.Elite || (nest != null && enemy.Definition == nest.Elite);
        }

        private void DrawMarker(Vector3 position, string text, float health, float max, Color color)
        {
            if (modeController.CurrentMode == GameMode.Combat
                && (position - viewCamera.transform.position).sqrMagnitude > CombatRange * CombatRange) return;

            Vector3 screen = viewCamera.WorldToScreenPoint(position);
            if (screen.z <= 0f) return;

            float x = screen.x;
            float y = Screen.height - screen.y;
            GUI.Label(new Rect(x - LabelWidth * 0.5f, y - 38f, LabelWidth, 34f),
                $"{text}\n{Mathf.CeilToInt(health)}/{Mathf.CeilToInt(max)}", label);
            Color previous = GUI.color;
            GUI.color = new Color(0.05f, 0.05f, 0.05f, 0.85f);
            GUI.DrawTexture(new Rect(x - BarWidth * 0.5f, y - 2f, BarWidth, 6f), Texture2D.whiteTexture);
            GUI.color = color;
            GUI.DrawTexture(new Rect(x - BarWidth * 0.5f + 1f, y - 1f, (BarWidth - 2f) * (health / max), 4f),
                Texture2D.whiteTexture);
            GUI.color = previous;
        }

        private static string Clock(float seconds)
        {
            int total = Mathf.Max(Mathf.CeilToInt(seconds), 0);
            return $"{total / 60}:{total % 60:00}";
        }
    }
}
