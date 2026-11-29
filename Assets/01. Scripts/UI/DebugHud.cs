using TowerDefense.Augments;
using TowerDefense.Base;
using TowerDefense.Combat;
using TowerDefense.Economy;
using TowerDefense.Enemies;
using TowerDefense.Game;
using TowerDefense.Magic;
using TowerDefense.Player;
using TowerDefense.Population;
using TowerDefense.Power;
using TowerDefense.Spawning;
using TowerDefense.World;
using UnityEngine;
using UnityEngine.Serialization;

namespace TowerDefense.UI
{
    /// <summary>
    /// 프로토타입용 임시 안내 UI. 정식 UI가 생기면 삭제한다.
    /// </summary>
    public class DebugHud : MonoBehaviour
    {
        /// <summary>왼쪽 위 안내 상자의 아래쪽 끝. GUI 좌표.</summary>
        public float Bottom { get; private set; } = 200f;

        [SerializeField] private GameModeController modeController;
        [FormerlySerializedAs("waveSpawner")]
        [SerializeField] private EnemySpawner spawner;
        [SerializeField] private PlayerMana playerMana;
        [SerializeField] private Health baseHealth;
        [SerializeField] private MatchController match;
        [SerializeField] private ResourceWallet wallet;
        [SerializeField] private GameSetup setup;
        [SerializeField] private RunConstraints constraints;
        [SerializeField] private ConstraintPanel constraintPanel;
        [SerializeField] private PlayerGatherer gatherer;
        [SerializeField] private AugmentSystem augments;
        [SerializeField] private PlayerAltarUser altarUser;
        [SerializeField] private RaidForecastView forecast;
        [SerializeField] private BaseSelector baseSelector;
        [SerializeField] private MapGenerator generator;
        [SerializeField] private GameSpeed speed;
        [SerializeField] private PowerGrid power;
        [SerializeField] private PopulationSystem population;

        private GUIStyle banner;

        // 조준한 자원 노드의 안내와 채집 진행도
        private void DrawGathering()
        {
            ResourceNode node = gatherer.Target;
            if (node == null) return;

            string resource = node.Definition.Resource.DisplayName;
            string message = node.IsAvailable
                ? $"E 길게: {resource} 채집 (남은 양 {node.Remaining})"
                : $"{resource} 고갈 · {Mathf.CeilToInt(node.TimeUntilRespawn)}초 뒤 재생";

            DrawAction(message, gatherer.Progress, node.Definition.Resource.Color);
        }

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

        private string DescribeAugments()
        {
            string text = "";
            foreach (AugmentDefinition augment in augments.Acquired)
            {
                text += text.Length > 0 ? ", " : "증강: ";
                int count = augments.GetStacks(augment);
                text += count > 1 ? $"{augment.DisplayName} ×{count}" : augment.DisplayName;
            }
            return text;
        }

        private string DescribeResources()
        {
            string text = "";
            foreach (ResourceDefinition kind in wallet.Kinds)
            {
                // 식량은 주민과 함께 아래 줄에 보여준다
                if (kind == population.Food) continue;
                if (text.Length > 0) text += " · ";
                text += $"{kind.DisplayName} {wallet.GetAmount(kind)}";
            }
            return text;
        }

        // 쓰는 마력과 공급하는 마력. 모자라면 붉게 보여준다
        private string DescribePower()
        {
            string use = $"마력 {power.Demand}/{power.Supply}";
            return power.Demand > power.Supply
                ? $"<color=#ff8a80>{use} · 부족: {Mathf.FloorToInt(power.Efficiency * 100f)}% 속도</color>"
                : use;
        }

        // 주민, 일손, 식량. 식량이 모자라면 붉게 보여준다
        private string DescribePopulation()
        {
            float balance = population.GetFoodBalance();
            string change = balance.ToString("+0.#;-0.#;0", System.Globalization.CultureInfo.InvariantCulture);
            string text = $"주민 {population.Residents}/{population.Capacity} · 일손 {population.Working}/{population.Needed}"
                          + $" · 식량 {population.FoodStock} ({change}/{population.FoodSeconds:0.#}초)";
            return population.IsHungry ? $"<color=#ff8a80>{text}\n식량 부족: 생산 절반, 주민 증가 중단</color>" : text;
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

        private string DescribeProgress()
        {
            string health = baseHealth != null ? $" · 기지 체력 {baseHealth.Current}/{baseHealth.Max}" : "";
            int elapsed = Mathf.FloorToInt(spawner.Elapsed);
            string text = $"시간 {elapsed / 60}:{elapsed % 60:00} · 적 {spawner.AliveCount} · 처치 {spawner.KilledCount}{health}";
            if (baseSelector.IsSelecting) return text;

            if (spawner.Elapsed < spawner.SpawnStartTime)
            {
                text += $"\n적이 나오기까지 {Clock(spawner.SpawnStartTime - spawner.Elapsed)}";
            }
            else
            {
                string directions = "";
                foreach (SpawnPoint spawn in spawner.GetAmbientSpawns(spawner.Elapsed))
                {
                    directions += (directions.Length > 0 ? ", " : "") + spawn.Name;
                }
                string kinds = "";
                foreach (EnemyDefinition enemy in spawner.GetAmbientEnemies(spawner.Elapsed))
                {
                    kinds += (kinds.Length > 0 ? ", " : "") + enemy.DisplayName;
                }
                text += $"\n상시 습격: {directions} · {kinds}";
            }
            if (spawner.NextRaid != null)
            {
                text += $"\n다음 대습격 {spawner.StartedRaids + 1}/{spawner.RaidCount} · {Clock(spawner.TimeUntilNextRaid)} 뒤";
            }
            foreach (SpawnForecast entrance in forecast.Forecast)
            {
                text += $"\n대습격 {entrance.Spawn.Name}: {entrance.DescribeEnemies()}";
            }
            return text;
        }

        // 대습격 예고와 일시정지는 두 모드에서 모두 화면 위 가운데에 보여준다
        private void DrawBanner(float y)
        {
            string message = "";
            if (speed.IsStopped) message = "일시정지";
            else if (spawner.TryGetAlert(out int number, out _, out float secondsLeft))
            {
                string name = number == spawner.RaidCount ? "마지막 대습격" : $"대습격 {number}";
                string directions = "";
                foreach (SpawnForecast entrance in forecast.Forecast)
                {
                    directions += (directions.Length > 0 ? ", " : "") + entrance.Spawn.Name;
                }
                message = secondsLeft > 0f ? $"{name} · {Clock(secondsLeft)} 뒤 · {directions}" : $"{name} 진행 중 · {directions}";
            }
            if (message.Length == 0) return;

            banner ??= new GUIStyle(GUI.skin.box) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            float width = banner.CalcSize(new GUIContent(message)).x + 32f;
            GUI.Box(new Rect((Screen.width - width) * 0.5f, y, width, 34f), message, banner);
        }

        // 살아 있는 보스의 이름과 체력 막대를 화면 위 가운데에 보여준다
        private float DrawBosses()
        {
            float width = Mathf.Min(520f, Screen.width * 0.4f);
            float y = 10f;
            foreach (Enemy enemy in Enemy.Active)
            {
                if (!enemy.IsAlive || !enemy.Definition.IsBoss) continue;

                var area = new Rect((Screen.width - width) * 0.5f, y, width, 40f);
                GUI.Box(area, GUIContent.none);
                string state = enemy.Health.DamageMultiplier < 1f ? "  [보호막]" : "";
                if (enemy.IsSlowed) state += "  [감속]";
                if (enemy.Health.DamageBonus > 0f) state += "  [취약]";
                if (enemy.IsAttackingBase) state += "  [기지 공격 중]";
                GUI.Label(new Rect(area.x + 8f, area.y + 2f, area.width, 20f),
                    $"{enemy.Definition.DisplayName}  {Mathf.CeilToInt(enemy.Health.Current)}/{enemy.Health.Max}{state}");

                Color previous = GUI.color;
                GUI.color = new Color(0.85f, 0.2f, 0.25f);
                float fill = enemy.Health.Current / enemy.Health.Max;
                GUI.DrawTexture(new Rect(area.x + 4f, area.y + 24f, (area.width - 8f) * fill, 12f), Texture2D.whiteTexture);
                GUI.color = previous;
                y += 46f;
            }
            return y;
        }

        private void OnGUI()
        {
            if (modeController == null) return;

            bool build = modeController.CurrentMode == GameMode.Build;
            string text = build
                ? "[배치 모드]\nWASD/화면 가장자리/미니맵: 이동 · 휠: 줌 · Q/E: 회전\nZ/X/V: 건물 분류 · 1~9: 설치 · Shift+클릭: 연속 설치 · 우클릭/ESC: 취소·접기\n설치물 클릭: 선택 · U: 연구 · J: 일자리 · Tab: 전투 모드\nF: 2배속 · Space: 일시정지"
                : "[전투 모드]\nWASD: 이동 · Shift: 달리기 · Space: 점프 · 마우스: 시점\n좌클릭: 마법 · E: 채집 · Tab: 배치 모드";

            if (baseSelector.IsSelecting)
            {
                text = "[기지 놓기]\nWASD/화면 가장자리: 이동 · 휠: 줌 · Q/E: 회전\n밝게 표시한 구역에서 기지를 놓을 칸을 클릭하세요";
            }

            if (spawner != null) text += "\n" + DescribeProgress();
            if (constraints.Active.Count > 0) text += $"\n제약 {constraints.Active.Count}개 · 난이도 {constraints.Score}";
            if (match.Result == MatchResult.InProgress && constraintPanel.CanOpen) text += "\nC: 제약 선택";
            if (wallet != null) text += "\n" + DescribeResources();
            if (!baseSelector.IsSelecting) text += "\n" + DescribePower() + "\n" + DescribePopulation();
            if (augments.Acquired.Count > 0) text += "\n" + DescribeAugments();
            text += $"\n맵 번호 {generator.Seed}";

            // 줄 수에 맞춰 상자 높이를 정한다
            float height = GUI.skin.box.CalcHeight(new GUIContent(text), 460f);
            GUI.Box(new Rect(10, 10, 460f, height + 4f), text);
            Bottom = 14f + height;

            float below = DrawBosses();

            if (match != null && match.Result != MatchResult.InProgress)
            {
                DrawResult();
                return;
            }
            DrawBanner(below);

            if (!build)
            {
                // 조준점
                GUI.Label(new Rect(Screen.width * 0.5f - 4f, Screen.height * 0.5f - 11f, 20f, 20f), "+");
                if (playerMana != null) DrawMana();
                if (gatherer != null) DrawGathering();
                if (altarUser != null) DrawAltar();
            }
        }
    }
}
