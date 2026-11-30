using System.Collections.Generic;
using System.Linq;
using TowerDefense.Combat;
using TowerDefense.Controls;
using TowerDefense.Enemies;
using TowerDefense.Game;
using TowerDefense.Nests;
using TowerDefense.Player;
using TowerDefense.Spawning;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace TowerDefense.UI
{
    /// <summary>
    /// 가운데 위의 진행 안내: 판의 시간, 기지 체력, 처치와 둥지의 수, 상시 습격의 방향과 다음 대습격,
    /// 대습격(방향만)·일시정지·쓰러짐의 큰 알림, 보이는 보스의 체력. 안개에 가려진 적의 수와 종류는 알리지 않는다.
    /// 전투 모드에서는 시간, 기지 체력, 다음 대습격만 남긴다(테마의 hud--combat). 그 밖의 알림은 미니맵 아래의
    /// 알림 목록(AlertFeed)이 보여준다.
    /// </summary>
    public class RaidStatusView : MonoBehaviour
    {
        private class BossRow
        {
            public VisualElement Panel;
            public Label Name;
            public VisualElement Fill;
        }

        // 쓰러진 동안 전투 모드로 바꾸려 할 때의 안내를 보여주는 시간
        private const float LockedSeconds = 2f;

        [SerializeField] private HudRoot hud;
        [SerializeField] private EnemySpawner spawner;
        [SerializeField] private Health baseHealth;
        [SerializeField] private NestSystem nests;
        [SerializeField] private RaidForecastView forecast;
        [SerializeField] private GameSpeed speed;
        [SerializeField] private RunConstraints constraints;
        [SerializeField] private ConstraintPanel constraintPanel;
        [SerializeField] private GameInput input;
        [SerializeField] private GameModeController modeController;
        [SerializeField] private PlayerLife life;

        private readonly List<BossRow> bossRows = new List<BossRow>();
        private Label clock;
        private VisualElement baseFill;
        private Label counts;
        private Label raid;
        private Label ambient;
        private Label banner;
        private Label death;
        private VisualElement bosses;
        private float lockedUntil;

        private void Start()
        {
            clock = hud.Find<Label>("clock");
            baseFill = hud.Find("base-fill");
            counts = hud.Find<Label>("counts");
            raid = hud.Find<Label>("raid");
            ambient = hud.Find<Label>("ambient");
            banner = hud.Find<Label>("banner");
            death = hud.Find<Label>("death");
            bosses = hud.Find("bosses");
        }

        private void OnEnable()
        {
            input.ToggleMode.performed += OnToggleMode;
        }

        private void OnDisable()
        {
            input.ToggleMode.performed -= OnToggleMode;
        }

        private void OnToggleMode(InputAction.CallbackContext context)
        {
            if (life.IsDead) lockedUntil = Time.unscaledTime + LockedSeconds;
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

            string message = DescribeBanner();
            banner.text = message;
            HudRoot.Show(banner, message.Length > 0);
            banner.EnableInClassList("banner--raid", !speed.IsStopped);

            RefreshDeath();
            RefreshBosses();
        }

        private void RefreshDeath()
        {
            HudRoot.Show(death, life.IsDead);
            if (!life.IsDead) return;

            string text = $"쓰러졌습니다 · {Mathf.CeilToInt(life.RespawnRemaining)}초 뒤 기지에서 부활";
            if (Time.unscaledTime < lockedUntil) text += "\n부활한 뒤에 전투 모드로 바꿀 수 있습니다";
            death.text = text;
        }

        private string DescribeCounts()
        {
            string text = $"기지 {baseHealth.Current:0}/{baseHealth.Max:0}";
            if (modeController.CurrentMode == GameMode.Combat) return text;

            text += $" · 처치 {spawner.KilledCount}";
            if (nests.TotalCount > 0) text += $" · 남은 둥지 {nests.Nests.Count}/{nests.TotalCount}";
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
            return $"상시 습격: {directions}";
        }

        private string DescribeBanner()
        {
            if (speed.IsStopped) return "일시정지";
            if (!spawner.TryGetAlert(out int number, out _, out float secondsLeft)) return "";

            string name = number == spawner.RaidCount ? "마지막 대습격" : $"대습격 {number}";
            string directions = string.Join(", ", forecast.Sides.Select(side => side.Name));
            return secondsLeft > 0f
                ? $"{name} · {Clock(secondsLeft)} 뒤 · {directions}"
                : $"{name} 진행 중 · {directions}";
        }

        private void RefreshBosses()
        {
            int count = 0;
            foreach (Enemy enemy in Enemy.Active)
            {
                if (!enemy.IsAlive || !enemy.IsRevealed || !enemy.Definition.IsBoss) continue;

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
