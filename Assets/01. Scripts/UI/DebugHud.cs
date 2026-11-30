using TowerDefense.Combat;
using TowerDefense.Game;
using TowerDefense.Spawning;
using UnityEngine;
using UnityEngine.Serialization;

namespace TowerDefense.UI
{
    /// <summary>
    /// 프로토타입용 임시 화면 중 아직 옮기지 않은 것: 결과 화면. 정식 UI로 옮기면 삭제한다.
    /// </summary>
    public class DebugHud : MonoBehaviour
    {
        [FormerlySerializedAs("waveSpawner")]
        [SerializeField] private EnemySpawner spawner;
        [SerializeField] private Health baseHealth;
        [SerializeField] private MatchController match;
        [SerializeField] private GameSetup setup;
        [SerializeField] private RunConstraints constraints;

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

        /// <summary>"12:05"처럼 분과 초.</summary>
        private static string Clock(float seconds)
        {
            int total = Mathf.Max(Mathf.CeilToInt(seconds), 0);
            return $"{total / 60}:{total % 60:00}";
        }

        private void OnGUI()
        {
            if (match != null && match.Result != MatchResult.InProgress) DrawResult();
        }
    }
}
