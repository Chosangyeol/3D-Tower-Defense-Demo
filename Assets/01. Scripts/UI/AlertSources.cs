using System.Collections.Generic;
using System.Linq;
using TowerDefense.Combat;
using TowerDefense.Economy;
using TowerDefense.Enemies;
using TowerDefense.Game;
using TowerDefense.Grid;
using TowerDefense.Nests;
using TowerDefense.Placement;
using TowerDefense.Player;
using TowerDefense.Spawning;
using TowerDefense.Structures;
using UnityEngine;

namespace TowerDefense.UI
{
    /// <summary>
    /// 알림 목록에 올릴 것을 정한다: 기지와 플레이어의 피격, 부서진 설치물, 대습격 격퇴와 보상, 부순 둥지,
    /// 떠도는 정예. 부서진 설치물은 몰아서 한 줄로 알리며, 그 알림이 남아 있는 동안 미니맵이 위치를 표시한다.
    /// 안개에 가려진 정예의 위치는 알려진 곳(나타날 곳)만 쓴다.
    /// </summary>
    public class AlertSources : MonoBehaviour
    {
        // 마지막으로 맞은 뒤 이 시간(게임 시간, 초) 동안 공격받고 있다고 알린다
        private const float BaseQuietSeconds = 5f;
        private const float PlayerQuietSeconds = 3f;
        private const float LongSeconds = 8f;
        private const string BaseId = "base";
        private const string PlayerId = "player";
        private const string LostId = "lost";

        [SerializeField] private AlertFeed feed;
        [SerializeField] private EnemySpawner spawner;
        [SerializeField] private RewardDispenser rewards;
        [SerializeField] private Health baseHealth;
        [SerializeField] private EnemyNavigation navigation;
        [SerializeField] private StructureBuilder builder;
        [SerializeField] private NestSystem nests;
        [SerializeField] private RoamingElites elites;
        [SerializeField] private BuildGrid grid;
        [SerializeField] private PlayerLife life;
        [SerializeField] private GameModeController modeController;

        private readonly List<Vector2Int> lostCells = new List<Vector2Int>();
        // 부서진 것의 이름과 수. 처음 부서진 순서다
        private readonly List<(string name, int count)> lostNames = new List<(string, int)>();
        // 지금 알리고 있는 정예
        private readonly Dictionary<RoamingElites.Visit, string> eliteIds
            = new Dictionary<RoamingElites.Visit, string>();
        private readonly List<RoamingElites.Visit> gone = new List<RoamingElites.Visit>();
        private float sinceBaseHit = float.MaxValue;
        private int eliteNumber;

        /// <summary>부서졌다고 알리고 있는 설치물이 있던 칸.</summary>
        public IReadOnlyList<Vector2Int> LostCells => lostCells;

        private void OnEnable()
        {
            baseHealth.Damaged += OnBaseDamaged;
            builder.Destroyed += OnStructureDestroyed;
            rewards.RaidRewarded += OnRaidRewarded;
            nests.NestDestroyed += OnNestDestroyed;
        }

        private void OnDisable()
        {
            baseHealth.Damaged -= OnBaseDamaged;
            builder.Destroyed -= OnStructureDestroyed;
            rewards.RaidRewarded -= OnRaidRewarded;
            nests.NestDestroyed -= OnNestDestroyed;
        }

        private void Update()
        {
            if (sinceBaseHit < float.MaxValue) sinceBaseHit += Time.deltaTime;
            RefreshBase();
            RefreshPlayer();
            RefreshElites();
            if (lostCells.Count > 0 && !feed.Contains(LostId))
            {
                lostCells.Clear();
                lostNames.Clear();
            }
        }

        private void OnBaseDamaged(Health health)
        {
            sinceBaseHit = 0f;
        }

        private void RefreshBase()
        {
            if (sinceBaseHit >= BaseQuietSeconds || !baseHealth.IsAlive)
            {
                feed.Release(BaseId);
                return;
            }
            feed.Hold(BaseId, $"기지가 공격받고 있습니다 · 체력 {Mathf.CeilToInt(baseHealth.Current)}/{baseHealth.Max:0}",
                AlertKind.Danger, navigation.Goal);
        }

        // 전투 모드에서는 화면의 체력과 붉은 가장자리가 알려 준다
        private void RefreshPlayer()
        {
            if (modeController.CurrentMode != GameMode.Build || life.IsDead || life.TimeSinceHit >= PlayerQuietSeconds)
            {
                feed.Release(PlayerId);
                return;
            }
            feed.Hold(PlayerId,
                $"플레이어가 공격받고 있습니다 · 체력 {Mathf.CeilToInt(life.Health.Current)}/{life.Health.Max:0}",
                AlertKind.Danger, life.transform.position);
        }

        private void RefreshElites()
        {
            gone.Clear();
            foreach (RoamingElites.Visit visit in eliteIds.Keys) gone.Add(visit);
            foreach (RoamingElites.Visit visit in elites.Visits)
            {
                gone.Remove(visit);
                if (!eliteIds.TryGetValue(visit, out string id))
                {
                    id = $"elite-{++eliteNumber}";
                    eliteIds.Add(visit, id);
                }
                Enemy enemy = visit.Enemy;
                string text = enemy == null
                    ? $"정예 출현 {Clock(visit.Time - spawner.Elapsed)} 뒤 · 미니맵의 주황 십자"
                    : $"정예 출현 · {Clock(elites.GetStayLeft(visit))} 안에 처치하면 증강";
                Vector3 place = enemy != null && enemy.IsRevealed ? enemy.transform.position
                    : grid.CellToWorld(visit.Cell);
                feed.Hold(id, text, AlertKind.Warn, place);
            }
            foreach (RoamingElites.Visit visit in gone)
            {
                feed.Release(eliteIds[visit]);
                eliteIds.Remove(visit);
            }
        }

        private void OnStructureDestroyed(Structure structure)
        {
            // 앞의 알림이 사라진 뒤라면 새로 센다
            if (!feed.Contains(LostId))
            {
                lostCells.Clear();
                lostNames.Clear();
            }
            lostCells.Add(structure.Cell);
            string name = structure.Definition.DisplayName;
            int index = lostNames.FindIndex(entry => entry.name == name);
            if (index < 0) lostNames.Add((name, 1));
            else lostNames[index] = (name, lostNames[index].count + 1);

            string text = lostCells.Count == 1 ? $"{name}이(가) 부서졌습니다" : DescribeLost();
            feed.Post(LostId, text, AlertKind.Danger, grid.CellToWorld(structure.Cell), LongSeconds);
        }

        private string DescribeLost()
        {
            string names = "";
            foreach ((string name, int count) in lostNames)
            {
                if (names.Length > 0) names += ", ";
                names += $"{name} {count}";
            }
            return $"설치물 {lostCells.Count}개가 부서졌습니다 ({names})";
        }

        private void OnRaidRewarded(int raid, IReadOnlyList<ResourceAmount> reward)
        {
            string name = raid == spawner.RaidCount ? "마지막 대습격" : $"대습격 {raid}";
            bool gained = reward.Any(item => item.amount > 0);
            string text = gained ? $"{name} 격퇴 · {ResourceAmount.Describe(reward)}" : $"{name} 격퇴";
            feed.Post($"raid-{raid}", text, AlertKind.Good, null, LongSeconds);
        }

        private void OnNestDestroyed(Nest nest, IReadOnlyList<ResourceAmount> reward)
        {
            feed.Post($"nest-{nest.Cell}", $"{nest.Direction}쪽 둥지를 부쉈습니다 · {ResourceAmount.Describe(reward)}",
                AlertKind.Good, nest.transform.position, LongSeconds);
        }

        /// <summary>"12:05"처럼 남은 분과 초.</summary>
        private static string Clock(float seconds)
        {
            int total = Mathf.Max(Mathf.CeilToInt(seconds), 0);
            return $"{total / 60}:{total % 60:00}";
        }
    }
}
