using System.Collections.Generic;
using System.Linq;
using TowerDefense.Combat;
using TowerDefense.Enemies;
using TowerDefense.Game;
using TowerDefense.Nests;
using TowerDefense.Spawning;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerDefense.UI
{
    /// <summary>
    /// 가운데 위의 진행 안내: 판의 시간, 기지 체력, 적과 둥지의 수, 상시 습격과 다음 대습격, 대습격·일시정지 알림,
    /// 정예의 예고, 살아 있는 보스의 체력.
    /// </summary>
    public class RaidStatusView : MonoBehaviour
    {
        private class BossRow
        {
            public VisualElement Panel;
            public Label Name;
            public VisualElement Fill;
        }

        [SerializeField] private HudRoot hud;
        [SerializeField] private EnemySpawner spawner;
        [SerializeField] private Health baseHealth;
        [SerializeField] private NestSystem nests;
        [SerializeField] private NestView nestView;
        [SerializeField] private RaidForecastView forecast;
        [SerializeField] private GameSpeed speed;
        [SerializeField] private RunConstraints constraints;
        [SerializeField] private ConstraintPanel constraintPanel;

        private readonly List<BossRow> bossRows = new List<BossRow>();
        private Label clock;
        private VisualElement baseFill;
        private Label counts;
        private Label raid;
        private Label ambient;
        private Label forecastLines;
        private Label banner;
        private Label elites;
        private VisualElement bosses;

        private void Start()
        {
            clock = hud.Find<Label>("clock");
            baseFill = hud.Find("base-fill");
            counts = hud.Find<Label>("counts");
            raid = hud.Find<Label>("raid");
            ambient = hud.Find<Label>("ambient");
            forecastLines = hud.Find<Label>("forecast");
            banner = hud.Find<Label>("banner");
            elites = hud.Find<Label>("elites");
            bosses = hud.Find("bosses");
        }

        private void LateUpdate()
        {
            // 흐른 시간은 내림한다
            int elapsed = Mathf.FloorToInt(spawner.Elapsed);
            clock.text = $"{elapsed / 60}:{elapsed % 60:00}";
            baseFill.style.width = Length.Percent(100f * baseHealth.Current / baseHealth.Max);
            counts.text = DescribeCounts();
            raid.text = spawner.NextRaid != null
                ? $"다음 대습격 {spawner.StartedRaids + 1}/{spawner.RaidCount} · {Clock(spawner.TimeUntilNextRaid)} 뒤"
                : "";
            HudRoot.Show(raid, spawner.NextRaid != null);
            ambient.text = DescribeAmbient();

            string lines = string.Join("\n",
                forecast.Forecast.Select(entrance => $"대습격 {entrance.Spawn.Name}: {entrance.DescribeEnemies()}"));
            forecastLines.text = lines;
            HudRoot.Show(forecastLines, lines.Length > 0);

            string message = DescribeBanner();
            banner.text = message;
            HudRoot.Show(banner, message.Length > 0);
            banner.EnableInClassList("banner--raid", !speed.IsStopped);

            string elite = nestView.DescribeElites();
            if (nestView.Notice.Length > 0) elite += (elite.Length > 0 ? "\n" : "") + nestView.Notice;
            elites.text = elite;
            HudRoot.Show(elites, elite.Length > 0);

            RefreshBosses();
        }

        private string DescribeCounts()
        {
            // 자리를 지키는 적은 몰려오는 적과 따로 센다
            int guarding = 0;
            foreach (Enemy enemy in Enemy.Active)
            {
                if (enemy.IsAlive && enemy.IsGuarding) guarding++;
            }
            string text = $"기지 {baseHealth.Current:0}/{baseHealth.Max:0} · 적 {spawner.AliveCount - guarding}"
                          + $" · 처치 {spawner.KilledCount}";
            if (nests.TotalCount > 0)
            {
                int active = nests.Nests.Count(nest => nest.IsActive);
                text += $" · 둥지 {nests.Nests.Count}/{nests.TotalCount} (활동 {active})";
            }
            if (constraints.Active.Count > 0)
            {
                text += $"\n제약 {constraints.Active.Count}개 · 난이도 {constraints.Score}";
            }
            if (constraintPanel.CanOpen) text += "\nK: 제약 선택";
            return text;
        }

        private string DescribeAmbient()
        {
            if (spawner.Elapsed < spawner.SpawnStartTime)
            {
                return $"적이 나오기까지 {Clock(spawner.SpawnStartTime - spawner.Elapsed)}";
            }
            string directions = string.Join(", ",
                spawner.GetAmbientSpawns(spawner.Elapsed).Select(spawn => spawn.Name));
            string kinds = string.Join(", ",
                spawner.GetAmbientEnemies(spawner.Elapsed).Select(enemy => enemy.DisplayName));
            return $"상시 습격: {directions} · {kinds}";
        }

        private string DescribeBanner()
        {
            if (speed.IsStopped) return "일시정지";
            if (!spawner.TryGetAlert(out int number, out _, out float secondsLeft)) return "";

            string name = number == spawner.RaidCount ? "마지막 대습격" : $"대습격 {number}";
            string directions = string.Join(", ", forecast.Forecast.Select(entrance => entrance.Spawn.Name));
            return secondsLeft > 0f
                ? $"{name} · {Clock(secondsLeft)} 뒤 · {directions}"
                : $"{name} 진행 중 · {directions}";
        }

        private void RefreshBosses()
        {
            int count = 0;
            foreach (Enemy enemy in Enemy.Active)
            {
                if (!enemy.IsAlive || !enemy.Definition.IsBoss) continue;

                if (count == bossRows.Count) bossRows.Add(CreateBossRow());
                BossRow row = bossRows[count++];
                HudRoot.Show(row.Panel, true);
                string state = enemy.Health.DamageMultiplier < 1f ? "  [보호막]" : "";
                if (enemy.IsSlowed) state += "  [감속]";
                if (enemy.Health.DamageBonus > 0f) state += "  [취약]";
                if (enemy.IsAttackingBase) state += "  [기지 공격 중]";
                row.Name.text = $"{enemy.Definition.DisplayName}  "
                                + $"{Mathf.CeilToInt(enemy.Health.Current)}/{enemy.Health.Max:0}{state}";
                row.Fill.style.width = Length.Percent(100f * enemy.Health.Current / enemy.Health.Max);
            }
            for (int i = count; i < bossRows.Count; i++) HudRoot.Show(bossRows[i].Panel, false);
        }

        private BossRow CreateBossRow()
        {
            var row = new BossRow
            {
                Panel = new VisualElement { pickingMode = PickingMode.Ignore },
                Name = new Label { pickingMode = PickingMode.Ignore },
                Fill = new VisualElement { pickingMode = PickingMode.Ignore }
            };
            row.Panel.AddToClassList("panel");
            row.Panel.AddToClassList("boss");
            row.Name.AddToClassList("text");
            row.Panel.Add(row.Name);
            var track = new VisualElement { pickingMode = PickingMode.Ignore };
            track.AddToClassList("bar");
            row.Fill.AddToClassList("bar__fill");
            track.Add(row.Fill);
            row.Panel.Add(track);
            bosses.Add(row.Panel);
            return row;
        }

        /// <summary>"12:05"처럼 남은 분과 초.</summary>
        private static string Clock(float seconds)
        {
            int total = Mathf.Max(Mathf.CeilToInt(seconds), 0);
            return $"{total / 60}:{total % 60:00}";
        }
    }
}
