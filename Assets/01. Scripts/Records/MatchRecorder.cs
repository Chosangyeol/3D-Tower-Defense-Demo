using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TowerDefense.Augments;
using TowerDefense.Combat;
using TowerDefense.Economy;
using TowerDefense.Enemies;
using TowerDefense.Game;
using TowerDefense.Nests;
using TowerDefense.Player;
using TowerDefense.Population;
using TowerDefense.Power;
using TowerDefense.Saving;
using TowerDefense.Spawning;
using TowerDefense.Upgrades;
using UnityEngine;

namespace TowerDefense.Records
{
    /// <summary>
    /// 이번 판을 기록한다: 전투의 수치와, 진행 데이터의 간격마다 남기는 창고와 마을의 상태. 시각은 판의 시간이라
    /// 일시정지한 동안은 흐르지 않는다. 판이 끝나면 마지막 상태를 남기고 결과(MatchReport)를 만들어 저장한다.
    /// </summary>
    // 생산과 분배가 끝난 뒤의 값을 남긴다
    [DefaultExecutionOrder(100)]
    public class MatchRecorder : MonoBehaviour
    {
        [SerializeField] private GameSetup setup;
        [SerializeField] private EnemyNavigation navigation;
        [SerializeField] private EnemySpawner spawner;
        [SerializeField] private MatchController match;
        [SerializeField] private ResourceWallet wallet;
        [SerializeField] private PopulationSystem population;
        [SerializeField] private PowerGrid power;
        [SerializeField] private NestSystem nests;
        [SerializeField] private PlayerLife life;
        [SerializeField] private Health baseHealth;
        [SerializeField] private RunConstraints constraints;
        [SerializeField] private AugmentSystem augments;
        [SerializeField] private ResearchState research;

        private readonly List<MatchSample> samples = new List<MatchSample>();
        private readonly Dictionary<ResourceDefinition, int> gained = new Dictionary<ResourceDefinition, int>();
        private float next;
        private int repelled;

        private float Interval => setup.Campaign.RecordSeconds;

        /// <summary>시각 순서의 기록.</summary>
        public IReadOnlyList<MatchSample> Samples => samples;
        /// <summary>끝난 판의 결과. 끝나기 전에는 null.</summary>
        public MatchReport Report { get; private set; }

        private void OnEnable()
        {
            wallet.Gained += OnGained;
            spawner.RaidCleared += OnRaidCleared;
            match.Ended += OnEnded;
        }

        private void OnDisable()
        {
            wallet.Gained -= OnGained;
            spawner.RaidCleared -= OnRaidCleared;
            match.Ended -= OnEnded;
        }

        private void Update()
        {
            if (!navigation.HasBase || match.Result != MatchResult.InProgress || spawner.Elapsed < next) return;

            Capture();
            // 늦어진 만큼 밀리지 않게 간격의 배수에 맞춘다
            next = (Mathf.Floor(spawner.Elapsed / Interval) + 1f) * Interval;
        }

        /// <summary>지금까지의 기록을 적는다.</summary>
        public void Capture(RecordState state)
        {
            state.samples = new List<MatchSample>(samples);
            foreach (KeyValuePair<ResourceDefinition, int> total in gained)
            {
                state.gained.Add(new Amount { resource = total.Key.name, amount = total.Value });
            }
            state.next = next;
            state.raidsRepelled = repelled;
        }

        public void Restore(RecordState state, DataCatalog catalog)
        {
            samples.Clear();
            samples.AddRange(state.samples);
            gained.Clear();
            foreach (ResourceAmount item in catalog.ToAmounts(state.gained)) gained[item.resource] = item.amount;
            next = state.next;
            repelled = state.raidsRepelled;
        }

        private void OnGained(ResourceDefinition resource, int amount)
        {
            gained.TryGetValue(resource, out int total);
            gained[resource] = total + amount;
        }

        private void OnRaidCleared(int raid)
        {
            repelled++;
        }

        private void OnEnded(MatchResult result)
        {
            // 바로 앞의 기록과 너무 가까우면 그것을 마지막 상태로 바꾼다
            if (samples.Count > 1 && spawner.Elapsed - samples[samples.Count - 1].time < Interval * 0.5f)
            {
                samples.RemoveAt(samples.Count - 1);
            }
            Capture();
            Report = CreateReport(result == MatchResult.Victory);
            RunRecord.AddReport(setup.Campaign, Report);
        }

        private void Capture()
        {
            // 자원의 순서는 창고의 목록을 따른다. 새 자원은 뒤에만 붙는다
            IReadOnlyList<ResourceDefinition> kinds = wallet.Kinds;
            samples.Add(new MatchSample
            {
                time = spawner.Elapsed,
                stock = kinds.Select(wallet.GetAmount).ToArray(),
                gained = kinds.Select(kind => gained.TryGetValue(kind, out int total) ? total : 0).ToArray(),
                residents = population.Residents,
                capacity = population.Capacity,
                powerDemand = power.Demand,
                powerSupply = power.Supply
            });
        }

        private MatchReport CreateReport(bool victory)
        {
            var report = new MatchReport
            {
                playedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
                victory = victory,
                seconds = spawner.Elapsed,
                score = constraints.Score,
                baseHealth = baseHealth.Current,
                baseMax = baseHealth.Max,
                kills = spawner.KilledCount,
                raidsRepelled = repelled,
                raidCount = spawner.RaidCount,
                nestsDestroyed = nests.TotalCount - nests.Nests.Count,
                nestsTotal = nests.TotalCount,
                deaths = life.Deaths,
                researchDone = research.Done.Count,
                researchTotal = research.All.Count,
                samples = new List<MatchSample>(samples),
                raidTimes = setup.Campaign.Raids.Take(spawner.StartedRaids).Select(raid => raid.Time).ToList()
            };
            foreach (ConstraintDefinition constraint in constraints.Active)
            {
                report.constraintIds.Add(constraint.name);
                report.constraintNames.Add(constraint.DisplayName);
            }
            foreach (AugmentDefinition augment in augments.Acquired)
            {
                report.augments.Add(new MatchReport.Augment
                {
                    name = augment.DisplayName,
                    count = augments.GetStacks(augment),
                    superior = augment.Tier == AugmentTier.Superior
                });
            }
            // 갈래마다 한 줄. 갈래는 처음 완료한 순서다
            foreach (IGrouping<ResearchBranchDefinition, UpgradeDefinition> branch
                     in research.Done.GroupBy(upgrade => upgrade.Branch))
            {
                report.research.Add(new MatchReport.Research
                {
                    branch = branch.Key != null ? $"{branch.Key.Tab.ToLabel()} · {branch.Key.DisplayName}" : "기타",
                    names = string.Join(", ", branch.Select(upgrade => upgrade.DisplayName))
                });
            }
            for (int i = 0; i < wallet.Kinds.Count; i++)
            {
                ResourceDefinition kind = wallet.Kinds[i];
                report.resources.Add(new MatchReport.Resource { name = kind.DisplayName, color = kind.Color });
                if (kind == setup.Map.Food) report.food = i;
            }
            return report;
        }
    }
}
