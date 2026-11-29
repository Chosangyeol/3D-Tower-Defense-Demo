using System;
using System.Collections;
using System.Collections.Generic;
using TowerDefense.Combat;
using TowerDefense.Controls;
using TowerDefense.Effects;
using TowerDefense.Enemies;
using TowerDefense.Game;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

namespace TowerDefense.Waves
{
    /// <summary>
    /// 진행 데이터의 웨이브를 하나씩 내보낸다. 모두 내보냈고 부하를 포함한 적을 모두 처치하면 웨이브가 끝난다.
    /// 준비 시간이 지나면 다음 웨이브가 자동으로 시작되고, 단축키로 바로 시작할 수도 있다.
    /// 적 묶음마다 입구가 정해져 있고, 함께 출발하도록 정한 묶음은 동시에 내보낸다.
    /// </summary>
    public class WaveSpawner : MonoBehaviour
    {
        // 동시에 내보내는 묶음 하나의 진행 상태
        private class Lane
        {
            public SpawnGroup Group;
            public int Remaining;
            // 다음 적까지 남은 시간
            public float Delay;
        }

        [SerializeField] private GameInput input;
        [SerializeField] private GameSetup setup;
        [SerializeField] private RunModifiers modifiers;
        [FormerlySerializedAs("path")]
        [SerializeField] private EnemyPathNetwork paths;
        [Tooltip("적이 도착해서 공격할 기지")]
        [SerializeField] private Health goal;

        private bool spawning;
        private WaveScale scale;
        private readonly HashSet<EnemyPath> usedPaths = new HashSet<EnemyPath>();

        private CampaignDefinition Campaign => setup.Campaign;

        public int WaveCount => Campaign.Waves.Count;
        /// <summary>지금까지 시작한 웨이브 수.</summary>
        public int StartedWaves { get; private set; }
        public int AliveCount { get; private set; }
        /// <summary>처치한 적 수.</summary>
        public int KilledCount { get; private set; }
        public bool IsWaveRunning { get; private set; }
        public bool IsAllCleared => StartedWaves >= WaveCount && !IsWaveRunning;
        /// <summary>다음 웨이브를 기다리는 준비 시간인지 여부.</summary>
        public bool IsPreparing => !IsWaveRunning && StartedWaves < WaveCount;
        /// <summary>다음 웨이브가 자동으로 시작되기까지 남은 시간(초). 준비 시간이 아니면 0.</summary>
        public float TimeUntilNextWave { get; private set; }

        public event Action<int> WaveStarted;
        public event Action<int> WaveCleared;
        public event Action<Enemy> EnemyKilled;

        /// <summary>시작한 웨이브에서 그 입구로 적이 나온 적이 있는지 여부.</summary>
        public bool IsPathUsed(EnemyPath path)
        {
            return usedPaths.Contains(path);
        }

        /// <summary>
        /// 다음 웨이브에서 적이 나올 입구와 수. 배율과 효과를 적용한 수이고 소환되는 부하는 포함하지 않는다.
        /// 입구의 순서는 맵 데이터를 따른다. 남은 웨이브가 없으면 비어 있다.
        /// </summary>
        public List<PathForecast> GetNextWaveForecast()
        {
            var result = new List<PathForecast>();
            if (StartedWaves >= WaveCount) return result;

            WaveDefinition wave = Campaign.Waves[StartedWaves];
            if (wave == null) return result;

            WaveScale nextScale = Campaign.GetScale(StartedWaves + 1);
            foreach (EnemyPath path in paths.Paths)
            {
                var forecast = new PathForecast(path);
                foreach (SpawnGroup group in wave.Groups)
                {
                    if (group.enemy != null && paths.Find(group.entrance) == path)
                    {
                        forecast.Add(group.enemy, GetCount(group, nextScale));
                    }
                }
                if (forecast.Entries.Count > 0) result.Add(forecast);
            }
            return result;
        }

        private void Awake()
        {
            TimeUntilNextWave = modifiers.Get(Stat.PrepSeconds, Campaign.FirstWaveDelay);
        }

        // 데이터를 고치다 생긴 문제는 판을 시작할 때 알려준다
        private void Start()
        {
            foreach (WaveDefinition wave in Campaign.Waves)
            {
                if (wave == null) continue;

                foreach (SpawnGroup group in wave.Groups)
                {
                    if (setup.Map.FindPath(group.entrance) >= 0) continue;

                    Debug.LogWarning($"[웨이브 데이터] {wave.name}: 맵에 없는 입구 '{group.entrance}'라서 "
                                     + "첫 번째 입구를 씁니다", wave);
                }
            }
        }

        private void Update()
        {
            if (!IsPreparing) return;

            TimeUntilNextWave = Mathf.Max(TimeUntilNextWave - Time.deltaTime, 0f);
            if (TimeUntilNextWave <= 0f) StartNextWave();
        }

        private void OnEnable()
        {
            input.StartWave.performed += OnStart;
        }

        private void OnDisable()
        {
            input.StartWave.performed -= OnStart;
        }

        public bool StartNextWave()
        {
            if (IsWaveRunning || StartedWaves >= WaveCount) return false;

            WaveDefinition wave = Campaign.Waves[StartedWaves];
            StartedWaves++;
            scale = Campaign.GetScale(StartedWaves);
            IsWaveRunning = true;
            spawning = true;
            TimeUntilNextWave = 0f;
            if (wave != null)
            {
                foreach (SpawnGroup group in wave.Groups) usedPaths.Add(paths.Find(group.entrance));
            }
            WaveStarted?.Invoke(StartedWaves);
            StartCoroutine(Spawn(wave));
            return true;
        }

        private void OnStart(InputAction.CallbackContext context)
        {
            StartNextWave();
        }

        private IEnumerator Spawn(WaveDefinition wave)
        {
            if (wave == null) Debug.LogError($"웨이브 {StartedWaves}의 데이터가 비어 있습니다.", this);

            List<List<Lane>> batches = CreateBatches(wave);
            // 앞에서 늦어진 시간. 프레임 때문에 늦어진 만큼은 다음 간격에서 빼서, 배속에도 간격이 같다
            float carried = 0f;
            foreach (List<Lane> batch in batches)
            {
                foreach (Lane lane in batch) lane.Delay = carried;

                bool running = true;
                while (running)
                {
                    foreach (Lane lane in batch)
                    {
                        if (lane.Remaining <= 0 || lane.Delay > 0f) continue;

                        SpawnEnemy(lane.Group.enemy, paths.Find(lane.Group.entrance));
                        lane.Remaining--;
                        lane.Delay += lane.Group.interval;
                    }

                    yield return null;

                    // 마지막 적의 간격까지 지나야 다음 묶음들이 출발한다
                    running = false;
                    carried = float.MinValue;
                    foreach (Lane lane in batch)
                    {
                        lane.Delay -= Time.deltaTime;
                        running |= lane.Remaining > 0 || lane.Delay > 0f;
                        carried = Mathf.Max(carried, lane.Delay);
                        lane.Delay = Mathf.Max(lane.Delay, -Time.deltaTime);
                    }
                }
                carried = Mathf.Max(carried, -Time.deltaTime);
            }

            // 적이 하나도 없는 웨이브도 시작한 프레임이 지난 뒤에 끝낸다
            if (AliveCount == 0 && batches.Count == 0) yield return null;

            spawning = false;
            CheckCleared();
        }

        // 함께 출발하는 묶음끼리 모은다
        private List<List<Lane>> CreateBatches(WaveDefinition wave)
        {
            var batches = new List<List<Lane>>();
            if (wave == null) return batches;

            foreach (SpawnGroup group in wave.Groups)
            {
                if (group.enemy == null || group.enemy.Prefab == null)
                {
                    Debug.LogError($"웨이브 {StartedWaves}에 적 데이터가 비어 있습니다.", this);
                    continue;
                }

                if (!group.withPrevious || batches.Count == 0) batches.Add(new List<Lane>());
                batches[batches.Count - 1].Add(new Lane { Group = group, Remaining = GetCount(group, scale) });
            }
            return batches;
        }

        // 보스의 수는 배율과 효과로 늘리지 않는다
        private int GetCount(SpawnGroup group, WaveScale waveScale)
        {
            return group.enemy.IsBoss
                ? group.count
                : modifiers.GetInt(Stat.EnemyCount, group.count * waveScale.Count, group.enemy);
        }

        private EnemyStats CreateStats(EnemyDefinition definition)
        {
            return new EnemyStats(
                modifiers.Get(Stat.EnemyHealth, definition.MaxHealth * scale.Health, definition),
                modifiers.Get(Stat.EnemyMoveSpeed, definition.MoveSpeed, definition),
                modifiers.GetInt(Stat.EnemyAttackDamage, definition.AttackDamage * scale.Attack, definition),
                scale.Reward);
        }

        private void SpawnEnemy(EnemyDefinition definition, EnemyPath path, float startDistance = 0f)
        {
            Enemy enemy = Instantiate(definition.Prefab, transform);
            enemy.name = definition.name;
            enemy.Initialize(definition, CreateStats(definition), path, goal, startDistance);
            enemy.Finished += OnEnemyFinished;
            enemy.SummonRequested += OnSummonRequested;
            AliveCount++;
        }

        // 부하는 부른 적의 경로에서, 조금 뒤에 한 마리씩 간격을 두고 나타난다
        private void OnSummonRequested(Enemy summoner, EnemyDefinition definition, int count)
        {
            if (definition.Prefab == null) return;

            for (int i = 0; i < count; i++)
            {
                float distance = Mathf.Max(summoner.DistanceTravelled - 1f - 0.8f * i, 0f);
                SpawnEnemy(definition, summoner.Path, distance);
            }
        }

        private void OnEnemyFinished(Enemy enemy, EnemyOutcome outcome)
        {
            enemy.Finished -= OnEnemyFinished;
            enemy.SummonRequested -= OnSummonRequested;
            AliveCount--;
            if (outcome == EnemyOutcome.Killed)
            {
                KilledCount++;
                EnemyKilled?.Invoke(enemy);
            }
            CheckCleared();
        }

        private void CheckCleared()
        {
            if (!IsWaveRunning || spawning || AliveCount > 0) return;

            IsWaveRunning = false;
            if (IsPreparing) TimeUntilNextWave = modifiers.Get(Stat.PrepSeconds, Campaign.WaveInterval);
            WaveCleared?.Invoke(StartedWaves);
        }
    }
}
