using System;
using System.Collections.Generic;
using TowerDefense.Combat;
using TowerDefense.Effects;
using TowerDefense.Enemies;
using TowerDefense.Game;
using TowerDefense.Saving;
using UnityEngine;
using UnityEngine.Serialization;
using Random = UnityEngine.Random;

namespace TowerDefense.Spawning
{
    /// <summary>
    /// 진행 데이터의 시간표에 따라 적을 내보낸다. 기지를 놓으면 시간이 흐르기 시작하고, 처음의 평화 시간이 지나면
    /// 상시 습격이 점점 잦아지며 정해진 시각마다 대습격이 온다. 적은 시간이 지날수록 강해진다.
    /// 마지막 대습격의 보스를 처치하면 이긴다.
    /// 시간은 게임 시간이라 일시정지하면 멈추고 배속을 따른다.
    /// </summary>
    public class EnemySpawner : MonoBehaviour
    {
        // 동시에 내보내는 묶음 하나의 진행 상태
        private class Lane
        {
            public SpawnGroup Group;
            public int Remaining;
            // 다음 적까지 남은 시간
            public float Delay;
            // 대습격 데이터의 묶음 순서
            public int Index;
        }

        // 시작한 대습격 하나의 진행 상태
        private class Raid
        {
            public int Number;
            public bool IsFinal;
            public readonly Queue<List<Lane>> Waiting = new Queue<List<Lane>>();
            public List<Lane> Batch;
            public int Alive;
            // 마지막 대습격에서 아직 처치하지 않은 보스
            public int Bosses;
            public bool IsSpawning => Batch != null;
        }

        [SerializeField] private GameSetup setup;
        [SerializeField] private RunModifiers modifiers;
        [FormerlySerializedAs("paths")]
        [SerializeField] private EnemyNavigation navigation;
        [Tooltip("적이 도착해서 공격할 기지")]
        [SerializeField] private Health goal;

        private readonly List<Raid> raids = new List<Raid>();
        // 나온 적이 속한 대습격. 상시 습격의 적은 없다
        private readonly Dictionary<Enemy, Raid> members = new Dictionary<Enemy, Raid>();
        // 대습격(번호)과 가장자리마다 정한, 적이 몰려나오는 구간. 처음 물어볼 때 정해 판 동안 유지한다
        private readonly Dictionary<(int raid, SpawnPoint side), SpawnPoint> segments
            = new Dictionary<(int, SpawnPoint), SpawnPoint>();
        // 상시 습격에서 다음 적까지 쌓인 양
        private float ambient;
        private readonly List<(EnemyDefinition enemy, float weight)> ambientChoices
            = new List<(EnemyDefinition, float)>();
        private bool won;

        private CampaignDefinition Campaign => setup.Campaign;

        /// <summary>기지를 놓은 뒤 흐른 게임 시간(초).</summary>
        public float Elapsed { get; private set; }
        public int RaidCount => Campaign.Raids.Count;
        /// <summary>지금까지 시작한 대습격 수.</summary>
        public int StartedRaids { get; private set; }
        public int AliveCount { get; private set; }
        /// <summary>처치한 적 수.</summary>
        public int KilledCount { get; private set; }
        /// <summary>적이 나오기 시작하는 시각. 효과를 적용한 평화 시간이다.</summary>
        public float SpawnStartTime => modifiers.Get(Stat.PrepSeconds, Campaign.GraceSeconds);
        /// <summary>대습격을 이만큼 전에 알린다.</summary>
        public float WarningSeconds => modifiers.Get(Stat.PrepSeconds, Campaign.WarningSeconds);
        /// <summary>다음 대습격. 남은 것이 없으면 null.</summary>
        public RaidDefinition NextRaid => StartedRaids < RaidCount ? Campaign.Raids[StartedRaids] : null;
        /// <summary>다음 대습격까지 남은 시간(초). 남은 것이 없으면 0.</summary>
        public float TimeUntilNextRaid => NextRaid != null ? Mathf.Max(NextRaid.Time - Elapsed, 0f) : 0f;

        /// <summary>대습격이 오기 시작할 때. 번호는 1부터.</summary>
        public event Action<int> RaidStarted;
        /// <summary>대습격의 적을 모두 처치했을 때. 번호는 1부터.</summary>
        public event Action<int> RaidCleared;
        public event Action<Enemy> EnemyKilled;
        /// <summary>마지막 대습격의 보스를 모두 처치했을 때 한 번. 보스가 없으면 마지막 대습격을 모두 처치했을 때.</summary>
        public event Action Won;

        /// <summary>
        /// 알려야 하는 대습격: 예고 시간 안에 든 다음 대습격이거나, 지금 나오고 있는 대습격.
        /// </summary>
        /// <param name="number">1부터 센 번호</param>
        /// <param name="secondsLeft">오기까지 남은 시간. 나오는 중이면 0</param>
        public bool TryGetAlert(out int number, out RaidDefinition raid, out float secondsLeft)
        {
            raid = won ? null : NextRaid;
            if (raid != null && navigation.HasBase && TimeUntilNextRaid <= WarningSeconds)
            {
                number = StartedRaids + 1;
                secondsLeft = TimeUntilNextRaid;
                return true;
            }

            secondsLeft = 0f;
            // 이긴 뒤에는 알릴 것이 없다
            for (int i = raids.Count - 1; i >= 0 && !won; i--)
            {
                if (!raids[i].IsSpawning) continue;

                number = raids[i].Number;
                raid = Campaign.Raids[number - 1];
                return true;
            }
            number = 0;
            raid = null;
            return false;
        }

        /// <summary>
        /// 그 대습격에서 적이 나올 구간과 수. 효과를 적용한 수이고 소환되는 부하는 포함하지 않는다.
        /// 순서는 맵 데이터를 따른다.
        /// </summary>
        /// <param name="number">1부터 센 번호. 없는 번호면 빈 목록</param>
        public List<SpawnForecast> GetForecast(int number)
        {
            var result = new List<SpawnForecast>();
            RaidDefinition raid = number >= 1 && number <= RaidCount ? Campaign.Raids[number - 1] : null;
            if (raid == null) return result;

            foreach (SpawnPoint spawn in navigation.Spawns)
            {
                SpawnForecast forecast = null;
                foreach (SpawnGroup group in raid.Groups)
                {
                    if (group.enemy == null || navigation.Find(group.entrance) != spawn) continue;

                    // 적이 나오지 않는 가장자리에는 구간을 정하지 않는다
                    forecast ??= new SpawnForecast(GetRaidSpawn(number, spawn));
                    forecast.Add(group.enemy, GetCount(group));
                }
                if (forecast != null) result.Add(forecast);
            }
            return result;
        }

        /// <summary>그 대습격의 적이 나오는 가장자리 전체. 구간을 숨기고 방향만 알릴 때 쓴다.</summary>
        public List<SpawnPoint> GetRaidSides(int number)
        {
            var result = new List<SpawnPoint>();
            foreach (SpawnForecast entrance in GetForecast(number))
            {
                result.Add(navigation.Find(entrance.Spawn.Name));
            }
            return result;
        }

        /// <summary>그 대습격의 적이 그 가장자리에서 몰려나오는 구간.</summary>
        public SpawnPoint GetRaidSpawn(int number, SpawnPoint side)
        {
            if (segments.TryGetValue((number, side), out SpawnPoint segment)) return segment;

            segment = navigation.CreateSegment(side, setup.Map.RaidSpawnWidth);
            segments.Add((number, side), segment);
            return segment;
        }

        /// <summary>그 시각의 상시 습격에서 적이 나오는 곳.</summary>
        public List<SpawnPoint> GetAmbientSpawns(float time)
        {
            var result = new List<SpawnPoint>();
            foreach (SpawnUnlock unlock in Campaign.Directions)
            {
                if (unlock.time > time) continue;

                SpawnPoint spawn = navigation.Find(unlock.entrance);
                if (spawn != null && !result.Contains(spawn)) result.Add(spawn);
            }
            return result;
        }

        /// <summary>
        /// 지금의 상시 습격에 나오는 적 중 하나를 비중에 따라 고른다. 나오는 적이 없으면 false.
        /// </summary>
        /// <param name="countScale">적의 수를 바꾸는 효과를 반영해, 하나마다 실제로 내보낼 수</param>
        public bool TryPickAmbientEnemy(out EnemyDefinition enemy, out float countScale)
        {
            CollectAmbient(out float total, out float adjusted);
            if (ambientChoices.Count == 0 || adjusted <= 0f)
            {
                enemy = null;
                countScale = 0f;
                return false;
            }
            enemy = PickChoice(adjusted);
            countScale = adjusted / total;
            return true;
        }

        /// <summary>
        /// 시간표 밖의 적(둥지의 적, 정예)을 그 위치에 내보낸다. 지금의 강도를 적용하며 대습격에는 속하지 않는다.
        /// </summary>
        public Enemy SpawnOutside(EnemyDefinition definition, Vector3 position)
        {
            if (definition == null || definition.Prefab == null)
            {
                Debug.LogError("내보낼 적 데이터가 비어 있습니다.", this);
                return null;
            }
            return Spawn(definition, position, null);
        }

        // 데이터를 고치다 생긴 문제는 판을 시작할 때 알려준다
        private void Start()
        {
            float previous = 0f;
            foreach (RaidDefinition raid in Campaign.Raids)
            {
                if (raid == null)
                {
                    Debug.LogError("[진행 데이터] 비어 있는 대습격이 있습니다.", Campaign);
                    continue;
                }
                if (raid.Time < previous)
                {
                    Debug.LogError($"[진행 데이터] 대습격은 시간 순서로 넣어야 합니다: {raid.name}", raid);
                }
                previous = raid.Time;
                foreach (SpawnGroup group in raid.Groups)
                {
                    CheckEntrance(group.entrance, raid);
                }
            }
            foreach (SpawnUnlock unlock in Campaign.Directions)
            {
                CheckEntrance(unlock.entrance, Campaign);
            }
        }

        private void CheckEntrance(string entrance, UnityEngine.Object source)
        {
            if (setup.Map.FindSpawn(entrance) >= 0) return;

            Debug.LogWarning($"[진행 데이터] {source.name}: 맵에 없는 나오는 곳 '{entrance}'라서 첫 번째를 씁니다", source);
        }

        /// <summary>판의 시간과 지금까지의 수를 적는다.</summary>
        public void Capture(ClockState state)
        {
            state.elapsed = Elapsed;
            state.startedRaids = StartedRaids;
            state.killed = KilledCount;
            state.ambient = ambient;
        }

        public void Restore(ClockState state)
        {
            Elapsed = state.elapsed;
            StartedRaids = Mathf.Clamp(state.startedRaids, 0, RaidCount);
            KilledCount = state.killed;
            ambient = state.ambient;
        }

        /// <summary>살아 있는 적과 속한 대습격을 적는다.</summary>
        /// <param name="order">적은 순서의 적. 둥지와 정예가 자기 적을 찾는 데 쓴다</param>
        public void CaptureEnemies(List<EnemyState> states, List<Enemy> order)
        {
            foreach (Enemy enemy in Enemy.Active)
            {
                if (!enemy.IsAlive) continue;

                var state = new EnemyState();
                enemy.Capture(state);
                state.raid = members.TryGetValue(enemy, out Raid raid) ? raid.Number : 0;
                states.Add(state);
                order.Add(enemy);
            }
        }

        /// <summary>진행 중인 대습격과 정해 둔 구간을 적는다.</summary>
        public void CaptureRaids(CombatState state)
        {
            foreach (Raid raid in raids)
            {
                var saved = new RaidState { number = raid.Number, bosses = raid.Bosses, spawning = raid.IsSpawning };
                if (raid.IsSpawning) saved.current = CaptureBatch(raid.Batch);
                foreach (List<Lane> batch in raid.Waiting) saved.waiting.Add(CaptureBatch(batch));
                state.raids.Add(saved);
            }
            foreach (KeyValuePair<(int raid, SpawnPoint side), SpawnPoint> entry in segments)
            {
                state.segments.Add(new SegmentState
                {
                    raid = entry.Key.raid,
                    side = entry.Key.side.Name,
                    edge = entry.Value.Side,
                    center = entry.Value.Cell,
                    position = entry.Value.Position,
                    cells = new List<Vector2Int>(entry.Value.Cells)
                });
            }
        }

        /// <summary>나와 있는 적을 처치로 세지 않고 모두 치운다.</summary>
        public void Clear()
        {
            foreach (Enemy enemy in new List<Enemy>(Enemy.Active))
            {
                enemy.Finished -= OnEnemyFinished;
                enemy.SummonRequested -= OnSummonRequested;
                // 같은 프레임의 다른 처리에서 쓰이지 않게 먼저 끈다
                enemy.gameObject.SetActive(false);
                Destroy(enemy.gameObject);
            }
            members.Clear();
            raids.Clear();
            segments.Clear();
            AliveCount = 0;
        }

        /// <summary>저장한 대습격의 진행을 되살린다. 적은 RestoreEnemies가 넣는다.</summary>
        public void RestoreRaids(CombatState state)
        {
            foreach (RaidState saved in state.raids)
            {
                if (saved.number < 1 || saved.number > RaidCount) continue;

                RaidDefinition data = Campaign.Raids[saved.number - 1];
                var raid = new Raid
                {
                    Number = saved.number, IsFinal = saved.number == RaidCount, Bosses = saved.bosses
                };
                if (saved.spawning) raid.Batch = RestoreBatch(data, saved.current);
                foreach (RaidState.Batch batch in saved.waiting) raid.Waiting.Enqueue(RestoreBatch(data, batch));
                raids.Add(raid);
            }
            foreach (SegmentState saved in state.segments)
            {
                SpawnPoint side = navigation.Find(saved.side);
                if (side == null) continue;

                segments[(saved.raid, side)] = new SpawnPoint(saved.side, saved.edge,
                    new List<Vector2Int>(saved.cells), saved.center, saved.position);
            }
        }

        /// <summary>저장한 적을 그 순서대로 다시 내보낸다.</summary>
        /// <returns>저장한 순서의 적. 내보내지 못한 자리는 null</returns>
        public List<Enemy> RestoreEnemies(IEnumerable<EnemyState> states, DataCatalog catalog)
        {
            var result = new List<Enemy>();
            foreach (EnemyState saved in states)
            {
                EnemyDefinition definition = catalog.Find<EnemyDefinition>(saved.definition);
                if (definition == null || definition.Prefab == null)
                {
                    Debug.LogError($"저장한 적을 내보낼 수 없습니다: {saved.definition}", this);
                    result.Add(null);
                    continue;
                }
                var stats = new EnemyStats(saved.maxHealth, saved.moveSpeed, saved.attackDamage, saved.rewardScale);
                Raid raid = raids.Find(entry => entry.Number == saved.raid);
                Enemy enemy = Spawn(definition, stats, saved.position, raid);
                enemy.Restore(saved);
                result.Add(enemy);
            }
            return result;
        }

        private static RaidState.Batch CaptureBatch(List<Lane> batch)
        {
            var saved = new RaidState.Batch();
            foreach (Lane lane in batch)
            {
                saved.lanes.Add(new RaidState.Lane
                {
                    group = lane.Index, remaining = lane.Remaining, delay = lane.Delay
                });
            }
            return saved;
        }

        private static List<Lane> RestoreBatch(RaidDefinition data, RaidState.Batch saved)
        {
            var batch = new List<Lane>();
            foreach (RaidState.Lane lane in saved.lanes)
            {
                if (lane.group < 0 || lane.group >= data.Groups.Count) continue;

                batch.Add(new Lane
                {
                    Group = data.Groups[lane.group], Index = lane.group, Remaining = lane.remaining, Delay = lane.delay
                });
            }
            return batch;
        }

        private void Update()
        {
            float deltaTime = Time.deltaTime;
            // 기지를 놓기 전과 시간이 멈춘 동안에는 흐르지 않는다. 시간을 멈춘 프레임에는 지난 시간이 남아 있다
            if (!navigation.HasBase || deltaTime <= 0f || Time.timeScale <= 0f) return;

            Elapsed += deltaTime;
            UpdateAmbient(deltaTime);
            foreach (Raid raid in raids.ToArray())
            {
                Advance(raid, deltaTime);
            }
            while (StartedRaids < RaidCount && NextRaid != null && Elapsed >= NextRaid.Time)
            {
                StartRaid(NextRaid);
            }
        }

        // 프레임이 늦어도 같은 수가 나오도록, 지난 시간만큼 쌓아서 하나가 차면 내보낸다
        private void UpdateAmbient(float deltaTime)
        {
            float active = Mathf.Min(deltaTime, Elapsed - SpawnStartTime);
            if (active <= 0f) return;

            CollectAmbient(out float total, out float adjusted);
            List<SpawnPoint> spawns = GetAmbientSpawns(Elapsed);
            if (ambientChoices.Count == 0 || spawns.Count == 0) return;

            ambient += Campaign.GetSpawnRate(Elapsed, SpawnStartTime) * (adjusted / total) * active;
            while (ambient >= 1f)
            {
                ambient -= 1f;
                SpawnAt(PickChoice(adjusted), spawns[Random.Range(0, spawns.Count)], null);
            }
        }

        // 지금의 상시 습격에 나오는 적과 비중을 ambientChoices에 모은다
        private void CollectAmbient(out float total, out float adjusted)
        {
            ambientChoices.Clear();
            total = 0f;
            adjusted = 0f;
            foreach (AmbientEnemy entry in Campaign.AmbientEnemies)
            {
                if (entry.time > Elapsed || entry.enemy == null || entry.weight <= 0f) continue;

                // 적의 수를 바꾸는 효과는 나오는 빈도와 그 종류의 비중에 함께 적용한다
                float weight = entry.weight * modifiers.Get(Stat.EnemyCount, 100f, entry.enemy) / 100f;
                ambientChoices.Add((entry.enemy, weight));
                total += entry.weight;
                adjusted += weight;
            }
        }

        private EnemyDefinition PickChoice(float adjusted)
        {
            float roll = Random.value * adjusted;
            foreach ((EnemyDefinition enemy, float weight) in ambientChoices)
            {
                roll -= weight;
                if (roll < 0f) return enemy;
            }
            return ambientChoices[ambientChoices.Count - 1].enemy;
        }

        private void StartRaid(RaidDefinition data)
        {
            StartedRaids++;
            var raid = new Raid { Number = StartedRaids, IsFinal = StartedRaids == RaidCount };
            foreach (List<Lane> batch in CreateBatches(data))
            {
                raid.Waiting.Enqueue(batch);
                if (!raid.IsFinal) continue;

                foreach (Lane lane in batch)
                {
                    if (lane.Group.enemy.IsBoss) raid.Bosses += lane.Remaining;
                }
            }
            raids.Add(raid);
            RaidStarted?.Invoke(raid.Number);
            // 늦게 시작한 만큼은 첫 간격에서 뺀다
            NextBatch(raid, data.Time - Elapsed);
            Advance(raid, 0f);
        }

        private void NextBatch(Raid raid, float carried)
        {
            raid.Batch = raid.Waiting.Count > 0 ? raid.Waiting.Dequeue() : null;
            if (raid.Batch == null) return;

            foreach (Lane lane in raid.Batch) lane.Delay = carried;
        }

        private void Advance(Raid raid, float deltaTime)
        {
            if (!raid.IsSpawning) return;

            // 마지막 적의 간격까지 지나야 다음 묶음들이 출발한다
            bool running = false;
            float carried = float.MinValue;
            foreach (Lane lane in raid.Batch)
            {
                lane.Delay -= deltaTime;
                while (lane.Remaining > 0 && lane.Delay <= 0f)
                {
                    lane.Remaining--;
                    lane.Delay += lane.Group.interval;
                    SpawnPoint side = navigation.Find(lane.Group.entrance);
                    SpawnAt(lane.Group.enemy, GetRaidSpawn(raid.Number, side), raid);
                }
                running |= lane.Remaining > 0 || lane.Delay > 0f;
                carried = Mathf.Max(carried, lane.Delay);
            }
            if (running) return;

            NextBatch(raid, Mathf.Max(carried, -deltaTime));
            if (raid.IsSpawning) Advance(raid, 0f);
            else CheckCleared(raid);
        }

        // 함께 출발하는 묶음끼리 모은다
        private List<List<Lane>> CreateBatches(RaidDefinition data)
        {
            var batches = new List<List<Lane>>();
            for (int index = 0; index < data.Groups.Count; index++)
            {
                SpawnGroup group = data.Groups[index];
                if (group.enemy == null || group.enemy.Prefab == null)
                {
                    Debug.LogError($"{data.name}에 적 데이터가 비어 있습니다.", data);
                    continue;
                }

                if (!group.withPrevious || batches.Count == 0) batches.Add(new List<Lane>());
                batches[batches.Count - 1]
                    .Add(new Lane { Group = group, Remaining = GetCount(group), Index = index });
            }
            return batches;
        }

        // 보스의 수는 효과로 늘리지 않는다
        private int GetCount(SpawnGroup group)
        {
            return group.enemy.IsBoss
                ? group.count
                : modifiers.GetInt(Stat.EnemyCount, group.count, group.enemy);
        }

        private EnemyStats CreateStats(EnemyDefinition definition)
        {
            EnemyScale scale = Campaign.GetScale(Elapsed);
            // 처치 보상은 줄이되, 보스는 그대로 준다
            float reward = scale.Reward * (definition.IsBoss ? 1f : Campaign.KillRewardScale);
            return new EnemyStats(
                modifiers.Get(Stat.EnemyHealth, definition.MaxHealth * scale.Health, definition),
                modifiers.Get(Stat.EnemyMoveSpeed, definition.MoveSpeed, definition),
                modifiers.GetInt(Stat.EnemyAttackDamage, definition.AttackDamage * scale.Attack, definition),
                reward);
        }

        private void SpawnAt(EnemyDefinition definition, SpawnPoint spawn, Raid raid)
        {
            float radius = definition.Prefab.CollisionRadius;
            Spawn(definition, navigation.GetSpawnPosition(spawn, radius), raid);
        }

        private Enemy Spawn(EnemyDefinition definition, Vector3 position, Raid raid)
        {
            return Spawn(definition, CreateStats(definition), position, raid);
        }

        private Enemy Spawn(EnemyDefinition definition, EnemyStats stats, Vector3 position, Raid raid)
        {
            Enemy enemy = Instantiate(definition.Prefab, transform);
            enemy.name = definition.name;
            enemy.Initialize(definition, stats, navigation, goal, position);
            enemy.Finished += OnEnemyFinished;
            enemy.SummonRequested += OnSummonRequested;
            AliveCount++;
            if (raid != null)
            {
                members.Add(enemy, raid);
                raid.Alive++;
            }
            return enemy;
        }

        // 부하는 부른 적의 둘레에 나타나고, 부른 적의 대습격에 속한다
        private void OnSummonRequested(Enemy summoner, EnemyDefinition definition, int count)
        {
            if (definition.Prefab == null) return;

            members.TryGetValue(summoner, out Raid raid);
            float radius = definition.Prefab.CollisionRadius;
            for (int i = 0; i < count; i++)
            {
                float angle = i * Mathf.PI * 2f / count;
                Vector3 position = summoner.transform.position
                                   + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * summoner.CollisionRadius;
                // 설치물 속에 나타날 자리면, 부른 적의 위치에서 시작해 서로 벌어지게 한다
                if (navigation.IsSolid(navigation.Grid.WorldToCell(position))) position = summoner.transform.position;
                Spawn(definition, navigation.Resolve(position, radius), raid);
            }
        }

        private void OnEnemyFinished(Enemy enemy, EnemyOutcome outcome)
        {
            enemy.Finished -= OnEnemyFinished;
            enemy.SummonRequested -= OnSummonRequested;
            AliveCount--;
            bool inRaid = members.TryGetValue(enemy, out Raid raid);
            if (inRaid)
            {
                members.Remove(enemy);
                raid.Alive--;
            }
            if (outcome != EnemyOutcome.Killed) return;

            KilledCount++;
            EnemyKilled?.Invoke(enemy);
            if (!inRaid) return;

            // 상시 습격에는 보스가 없으므로, 마지막 대습격의 보스만 센다. 부하는 보스로 세지 않는다
            if (raid.IsFinal && enemy.Definition.IsBoss && raid.Bosses > 0 && --raid.Bosses == 0) Win();
            CheckCleared(raid);
        }

        private void CheckCleared(Raid raid)
        {
            if (raid.IsSpawning || raid.Alive > 0 || !raids.Remove(raid)) return;

            RaidCleared?.Invoke(raid.Number);
            if (raid.IsFinal) Win();
        }

        private void Win()
        {
            if (won) return;

            won = true;
            Won?.Invoke();
        }
    }
}
