using System.Collections.Generic;
using TowerDefense.Economy;
using TowerDefense.Enemies;
using TowerDefense.Game;
using TowerDefense.Nests;
using TowerDefense.Player;
using TowerDefense.Population;
using TowerDefense.Power;
using TowerDefense.Spawning;
using UnityEngine;

namespace TowerDefense.Records
{
    /// <summary>한 시각의 창고와 마을의 상태.</summary>
    public class MatchSample
    {
        private readonly Dictionary<ResourceDefinition, int> stock;
        private readonly Dictionary<ResourceDefinition, int> gained;

        public MatchSample(float time, Dictionary<ResourceDefinition, int> stock,
            Dictionary<ResourceDefinition, int> gained)
        {
            Time = time;
            this.stock = stock;
            this.gained = gained;
        }

        /// <summary>판의 시각(초).</summary>
        public float Time { get; }
        public int Residents { get; set; }
        public int Capacity { get; set; }
        public int PowerDemand { get; set; }
        public int PowerSupply { get; set; }

        /// <summary>창고에 있던 양.</summary>
        public int GetStock(ResourceDefinition resource)
        {
            return stock.TryGetValue(resource, out int amount) ? amount : 0;
        }

        /// <summary>그때까지 새로 얻은 양의 합.</summary>
        public int GetGained(ResourceDefinition resource)
        {
            return gained.TryGetValue(resource, out int amount) ? amount : 0;
        }
    }

    /// <summary>
    /// 결과 화면에 보여줄 이번 판의 기록: 전투의 수치와, 진행 데이터의 간격마다 남긴 창고와 마을의 상태.
    /// 시각은 판의 시간이라 일시정지한 동안은 흐르지 않는다. 판이 끝나면 마지막 상태를 한 번 더 남긴다.
    /// 판 사이에는 남기지 않는다.
    /// </summary>
    // 생산과 분배가 끝난 뒤의 값을 남긴다
    [DefaultExecutionOrder(100)]
    public class MatchRecorder : MonoBehaviour
    {
        /// <summary>획득 속도는 지난 이만큼(초)의 평균이다.</summary>
        public const float RateSeconds = 60f;

        [SerializeField] private GameSetup setup;
        [SerializeField] private EnemyNavigation navigation;
        [SerializeField] private EnemySpawner spawner;
        [SerializeField] private MatchController match;
        [SerializeField] private ResourceWallet wallet;
        [SerializeField] private PopulationSystem population;
        [SerializeField] private PowerGrid power;
        [SerializeField] private NestSystem nests;
        [SerializeField] private PlayerLife life;

        private readonly List<MatchSample> samples = new List<MatchSample>();
        private readonly Dictionary<ResourceDefinition, int> gained = new Dictionary<ResourceDefinition, int>();
        private float next;

        private float Interval => setup.Campaign.RecordSeconds;

        /// <summary>시각 순서의 기록.</summary>
        public IReadOnlyList<MatchSample> Samples => samples;
        public int Kills => spawner.KilledCount;
        public int RaidsRepelled { get; private set; }
        public int NestsDestroyed => nests.TotalCount - nests.Nests.Count;
        public int NestsTotal => nests.TotalCount;
        public int Deaths => life.Deaths;

        /// <summary>그 기록까지의 분당 획득량. 지난 RateSeconds 안의 기록과 견준다. 첫 기록은 0.</summary>
        public float GetGainRate(int index, ResourceDefinition resource)
        {
            if (index <= 0 || index >= samples.Count) return 0f;

            int from = index - 1;
            while (from > 0 && samples[index].Time - samples[from - 1].Time <= RateSeconds + 0.5f) from--;
            float span = samples[index].Time - samples[from].Time;
            if (span <= 0f) return 0f;

            return (samples[index].GetGained(resource) - samples[from].GetGained(resource)) * 60f / span;
        }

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

        private void OnGained(ResourceDefinition resource, int amount)
        {
            gained.TryGetValue(resource, out int total);
            gained[resource] = total + amount;
        }

        private void OnRaidCleared(int raid)
        {
            RaidsRepelled++;
        }

        private void OnEnded(MatchResult result)
        {
            // 바로 앞의 기록과 너무 가까우면 그것을 마지막 상태로 바꾼다
            if (samples.Count > 1 && spawner.Elapsed - samples[samples.Count - 1].Time < Interval * 0.5f)
            {
                samples.RemoveAt(samples.Count - 1);
            }
            Capture();
        }

        private void Capture()
        {
            var stock = new Dictionary<ResourceDefinition, int>();
            foreach (ResourceDefinition kind in wallet.Kinds) stock[kind] = wallet.GetAmount(kind);

            samples.Add(new MatchSample(spawner.Elapsed, stock, new Dictionary<ResourceDefinition, int>(gained))
            {
                Residents = population.Residents,
                Capacity = population.Capacity,
                PowerDemand = power.Demand,
                PowerSupply = power.Supply
            });
        }
    }
}
