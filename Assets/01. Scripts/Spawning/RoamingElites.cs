using System;
using System.Collections.Generic;
using TowerDefense.Enemies;
using TowerDefense.Game;
using TowerDefense.Grid;
using TowerDefense.Nests;
using TowerDefense.Saving;
using UnityEngine;
using Random = UnityEngine.Random;

namespace TowerDefense.Spawning
{
    /// <summary>
    /// 떠도는 정예. 진행 데이터의 시각마다 미리 알린 뒤 맵의 어딘가에 나타나 그곳을 지키다가, 정해진 시간이 지나면
    /// 기지로 전진한다. 전진하기 전에 처치하면 EliteHunted로 알린다. 시간은 상시 습격의 시간을 따른다.
    /// </summary>
    public class RoamingElites : MonoBehaviour
    {
        /// <summary>예고했거나 나타나 있는 정예 하나.</summary>
        public class Visit
        {
            internal Visit(float time, Vector2Int cell)
            {
                Time = time;
                Cell = cell;
            }

            /// <summary>나타나는 시각.</summary>
            public float Time { get; }
            public Vector2Int Cell { get; internal set; }
            /// <summary>나타난 정예. 나타나기 전에는 null.</summary>
            public Enemy Enemy { get; internal set; }
        }

        // 나타날 칸을 무작위로 찾는 횟수
        private const int SpotTries = 400;
        // 둥지에서 이 칸 수보다 가까운 곳에는 나타나지 않는다
        private const int NestClearance = 10;

        [SerializeField] private GameSetup setup;
        [SerializeField] private BuildGrid grid;
        [SerializeField] private EnemyNavigation navigation;
        [SerializeField] private EnemySpawner spawner;
        [SerializeField] private NestSystem nests;

        private readonly List<Visit> visits = new List<Visit>();
        private int next;

        private CampaignDefinition Campaign => setup.Campaign;

        /// <summary>예고했거나 아직 전진하지 않은 정예. 나타나는 순서다.</summary>
        public IReadOnlyList<Visit> Visits => visits;

        /// <summary>정예를 전진하기 전에 처치했을 때.</summary>
        public event Action<Enemy> EliteHunted;

        /// <summary>그 정예가 기지로 전진하기까지 남은 시간(초). 나타나기 전이면 머무는 시간 전체.</summary>
        public float GetStayLeft(Visit visit)
        {
            float waited = Mathf.Max(spawner.Elapsed - visit.Time, 0f);
            return Mathf.Max(Campaign.EliteStaySeconds - waited, 0f);
        }

        /// <param name="order">적은 순서의 적</param>
        public void Capture(CombatState state, List<Enemy> order)
        {
            state.nextElite = next;
            foreach (Visit visit in visits)
            {
                state.elites.Add(new EliteState
                {
                    time = visit.Time,
                    cell = visit.Cell,
                    enemy = visit.Enemy != null ? order.IndexOf(visit.Enemy) : -1
                });
            }
        }

        /// <param name="enemies">저장한 순서의 되살린 적</param>
        public void Restore(CombatState state, IReadOnlyList<Enemy> enemies)
        {
            visits.Clear();
            next = state.nextElite;
            foreach (EliteState saved in state.elites)
            {
                var visit = new Visit(saved.time, saved.cell);
                if (saved.enemy >= 0)
                {
                    // 나타났던 정예가 없으면 그 방문은 끝난 것이다
                    if (saved.enemy >= enemies.Count || enemies[saved.enemy] == null) continue;

                    visit.Enemy = enemies[saved.enemy];
                    visit.Enemy.Finished += OnEliteFinished;
                }
                visits.Add(visit);
            }
        }

        private void Update()
        {
            if (!navigation.HasBase || Time.deltaTime <= 0f || Campaign.Elite == null) return;

            float time = spawner.Elapsed;
            IReadOnlyList<float> times = Campaign.EliteTimes;
            while (next < times.Count && time >= times[next] - Campaign.EliteWarningSeconds)
            {
                if (TryFindSpot(out Vector2Int spot)) visits.Add(new Visit(times[next], spot));
                else Debug.LogWarning("[정예] 나타날 곳을 찾지 못했습니다", this);
                next++;
            }

            for (int i = visits.Count - 1; i >= 0; i--)
            {
                Visit visit = visits[i];
                if (visit.Enemy == null)
                {
                    if (time >= visit.Time) Appear(visit);
                }
                else if (time >= visit.Time + Campaign.EliteStaySeconds)
                {
                    visit.Enemy.Finished -= OnEliteFinished;
                    visit.Enemy.March();
                    visits.RemoveAt(i);
                }
            }
        }

        private void Appear(Visit visit)
        {
            // 예고한 뒤에 그곳에 무언가 지었으면 가까운 곳에 나타난다
            Vector3 position = navigation.Resolve(grid.CellToWorld(visit.Cell),
                Campaign.Elite.Prefab.CollisionRadius);
            Enemy enemy = spawner.SpawnOutside(Campaign.Elite, position);
            if (enemy == null) return;

            enemy.Guard(position, grid.WorldToCell(position));
            enemy.Finished += OnEliteFinished;
            visit.Enemy = enemy;
        }

        private void OnEliteFinished(Enemy enemy, EnemyOutcome outcome)
        {
            enemy.Finished -= OnEliteFinished;
            visits.RemoveAll(visit => visit.Enemy == enemy);
            if (outcome == EnemyOutcome.Killed) EliteHunted?.Invoke(enemy);
        }

        // 기지와 정한 거리만큼 떨어지고 둥지에서 먼, 둘레가 트인 평지
        private bool TryFindSpot(out Vector2Int spot)
        {
            Vector2Int center = navigation.BaseCell;
            for (int tries = 0; tries < SpotTries; tries++)
            {
                float angle = Random.value * Mathf.PI * 2f;
                float distance = Random.Range(Campaign.EliteNearDistance, Campaign.EliteFarDistance);
                spot = center + new Vector2Int(Mathf.RoundToInt(Mathf.Cos(angle) * distance),
                    Mathf.RoundToInt(Mathf.Sin(angle) * distance));
                if (IsOpenSpot(spot)) return true;
            }
            spot = default;
            return false;
        }

        private bool IsOpenSpot(Vector2Int spot)
        {
            for (int y = -1; y <= 1; y++)
            {
                for (int x = -1; x <= 1; x++)
                {
                    Vector2Int cell = spot + new Vector2Int(x, y);
                    if (!grid.Contains(cell) || navigation.IsSolid(cell)) return false;
                }
            }
            foreach (Nest nest in nests.Nests)
            {
                if ((nest.Cell - spot).sqrMagnitude < NestClearance * NestClearance) return false;
            }
            // 물과 바위에 둘러싸여 기지로 갈 수 없는 곳은 피한다
            return navigation.CanReachBase(spot);
        }
    }
}
