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
    /// 적 묶음마다 나오는 곳이 정해져 있고, 함께 출발하도록 정한 묶음은 동시에 내보낸다.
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
        [FormerlySerializedAs("paths")]
        [SerializeField] private EnemyNavigation navigation;
        [Tooltip("적이 도착해서 공격할 기지")]
        [SerializeField] private Health goal;

        private bool spawning;
        private WaveScale scale;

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

        /// <summary>
        /// 다음 웨이브에서 적이 나올 곳과 수. 배율과 효과를 적용한 수이고 소환되는 부하는 포함하지 않는다.
        /// 순서는 맵 데이터를 따른다. 남은 웨이브가 없으면 비어 있다.
        /// </summary>
        public List<SpawnForecast> GetNextWaveForecast()
        {
            var result = new List<SpawnForecast>();
            if (StartedWaves >= WaveCount) return result;

            WaveDefinition wave = Campaign.Waves[StartedWaves];
            if (wave == null) return result;

            WaveScale nextScale = Campaign.GetScale(StartedWaves + 1);
            foreach (SpawnPoint spawn in navigation.Spawns)
            {
                var forecast = new SpawnForecast(spawn);
                foreach (SpawnGroup group in wave.Groups)
                {
                    if (group.enemy != null && navigation.Find(group.entrance) == spawn)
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
                    if (setup.Map.FindSpawn(group.entrance) >= 0) continue;

                    Debug.LogWarning($"[웨이브 데이터] {wave.name}: 맵에 없는 나오는 곳 '{group.entrance}'라서 "
                                     + "첫 번째를 씁니다", wave);
                }
            }
        }

        private void Update()
        {
            // 기지를 놓기 전에는 준비 시간이 흐르지 않는다
            if (!IsPreparing || !navigation.HasBase) return;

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
            if (!navigation.HasBase || IsWaveRunning || StartedWaves >= WaveCount) return false;

            WaveDefinition wave = Campaign.Waves[StartedWaves];
            StartedWaves++;
            scale = Campaign.GetScale(StartedWaves);
            IsWaveRunning = true;
            spawning = true;
            TimeUntilNextWave = 0f;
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

                        SpawnPoint entrance = navigation.Find(lane.Group.entrance);
                        float radius = lane.Group.enemy.Prefab.CollisionRadius;
                        SpawnEnemy(lane.Group.enemy, navigation.GetSpawnPosition(entrance, radius));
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

        private void SpawnEnemy(EnemyDefinition definition, Vector3 position)
        {
            Enemy enemy = Instantiate(definition.Prefab, transform);
            enemy.name = definition.name;
            enemy.Initialize(definition, CreateStats(definition), navigation, goal, position);
            enemy.Finished += OnEnemyFinished;
            enemy.SummonRequested += OnSummonRequested;
            AliveCount++;
        }

        // 부하는 부른 적의 둘레에 나타난다
        private void OnSummonRequested(Enemy summoner, EnemyDefinition definition, int count)
        {
            if (definition.Prefab == null) return;

            float radius = definition.Prefab.CollisionRadius;
            for (int i = 0; i < count; i++)
            {
                float angle = i * Mathf.PI * 2f / count;
                Vector3 position = summoner.transform.position
                                   + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * summoner.CollisionRadius;
                // 설치물 속에 나타날 자리면, 부른 적의 위치에서 시작해 서로 벌어지게 한다
                if (navigation.IsSolid(navigation.Grid.WorldToCell(position))) position = summoner.transform.position;
                SpawnEnemy(definition, navigation.Resolve(position, radius));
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
