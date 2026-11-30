using TowerDefense.Augments;
using TowerDefense.Combat;
using TowerDefense.Economy;
using TowerDefense.Game;
using TowerDefense.Magic;
using TowerDefense.Player;
using TowerDefense.Spawning;
using UnityEngine;
using UnityEngine.Serialization;

namespace TowerDefense.UI
{
    /// <summary>
    /// 프로토타입용 임시 화면 중 아직 옮기지 않은 것: 전투 모드의 조준점·마나·제단 안내와 결과 화면.
    /// 정식 UI로 옮기면 삭제한다.
    /// </summary>
    public class DebugHud : MonoBehaviour
    {
        [SerializeField] private GameModeController modeController;
        [FormerlySerializedAs("waveSpawner")]
        [SerializeField] private EnemySpawner spawner;
        [SerializeField] private PlayerMana playerMana;
        [SerializeField] private Health baseHealth;
        [SerializeField] private MatchController match;
        [SerializeField] private GameSetup setup;
        [SerializeField] private RunConstraints constraints;
        [SerializeField] private PlayerAltarUser altarUser;

        // 조준한 제단의 비용 안내와 구매 진행도
        private void DrawAltar()
        {
            AugmentAltar altar = altarUser.Target;
            if (altar == null) return;

            string cost = ResourceAmount.Describe(altar.GetCost());
            string message = !altar.HasStock ? "제단: 얻을 수 있는 증강이 없습니다"
                : altar.CanPurchase ? $"E 길게: 증강 구매 ({cost})"
                : $"제단: 자원 부족 ({cost})";
            DrawAction(message, altarUser.Progress, new Color(0.8f, 0.5f, 1f));
        }

        // 조준점 아래의 행동 안내와 진행 막대
        private static void DrawAction(string message, float progress, Color barColor)
        {
            var area = new Rect(Screen.width * 0.5f - 160f, Screen.height * 0.5f + 30f, 320f, 24f);
            GUI.Box(area, message);
            if (progress <= 0f) return;

            Color previous = GUI.color;
            GUI.color = barColor;
            GUI.DrawTexture(new Rect(area.x, area.yMax + 2f, area.width * progress, 6f), Texture2D.whiteTexture);
            GUI.color = previous;
        }

        private void DrawResult()
        {
            // 아래쪽의 제약 화면과 겹치지 않도록 위에 놓는다
            var area = new Rect(Screen.width * 0.5f - 170f, 110f, 340f, 160f);
            bool victory = match.Result == MatchResult.Victory;
            CampaignDefinition campaign = setup.Campaign;
            string time = Clock(spawner.Elapsed);
            string message = victory
                ? $"클리어! · {time}\n남은 기지 체력 {baseHealth.Current}/{baseHealth.Max} · 난이도 {constraints.Score}"
                : $"패배 · {time} 버팀\n기지가 파괴되었습니다";
            message += $"\n가장 오래 버틴 시간 {Clock(RunRecord.BestSeconds(campaign))} · 클리어 {RunRecord.ClearCount(campaign)}회"
                       + $" · 최고 난이도 {RunRecord.BestScore(campaign)}";
            if (victory && RunRecord.ClearCount(campaign) == 1) message += "\n제약이 해금되었습니다";
            GUI.Box(area, message);

            if (GUI.Button(new Rect(area.x + 70f, area.yMax - 42f, 160f, 30f), "다시 시작 (R)"))
            {
                match.Restart();
            }
        }

        private void DrawMana()
        {
            const float width = 260f;
            var area = new Rect((Screen.width - width) * 0.5f, Screen.height - 40f, width, 24f);
            GUI.Box(area, GUIContent.none);

            Color previous = GUI.color;
            GUI.color = new Color(0.25f, 0.55f, 1f);
            float fill = playerMana.Current / playerMana.Max;
            GUI.DrawTexture(new Rect(area.x + 2f, area.y + 2f, (area.width - 4f) * fill, area.height - 4f), Texture2D.whiteTexture);
            GUI.color = previous;

            GUI.Label(new Rect(area.x + 8f, area.y + 2f, area.width, area.height), $"마나 {Mathf.FloorToInt(playerMana.Current)}/{playerMana.Max}");
        }

        /// <summary>"12:05"처럼 분과 초.</summary>
        private static string Clock(float seconds)
        {
            int total = Mathf.Max(Mathf.CeilToInt(seconds), 0);
            return $"{total / 60}:{total % 60:00}";
        }

        private void OnGUI()
        {
            if (modeController == null) return;

            if (match != null && match.Result != MatchResult.InProgress)
            {
                DrawResult();
                return;
            }
            if (modeController.CurrentMode == GameMode.Build) return;

            // 조준점
            GUI.Label(new Rect(Screen.width * 0.5f - 4f, Screen.height * 0.5f - 11f, 20f, 20f), "+");
            if (playerMana != null) DrawMana();
            if (altarUser != null) DrawAltar();
        }
    }
}
