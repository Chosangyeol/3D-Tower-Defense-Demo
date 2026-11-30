using System;
using System.Collections.Generic;
using TowerDefense.Economy;
using TowerDefense.Enemies;
using TowerDefense.Game;
using TowerDefense.Grid;
using TowerDefense.Saving;
using TowerDefense.Spawning;
using TowerDefense.World;
using UnityEngine;

namespace TowerDefense.Nests
{
    /// <summary>
    /// 둥지를 맵에 놓고 관리한다. 기지를 놓으면 수비병을 세우고, 둥지의 방향에서 상시 습격이 열리면
    /// 정해진 간격으로 기지에 적을 보내며 시간이 지나면 레벨을 올려 수비병을 다시 채운다.
    /// 부서진 둥지는 자원을 주고 칸을 비우며, 살아남은 수비병은 기지로 간다. 시간은 상시 습격의 시간을 따른다.
    /// </summary>
    public class NestSystem : MonoBehaviour
    {
        [SerializeField] private GameSetup setup;
        [SerializeField] private BuildGrid grid;
        [SerializeField] private MapGenerator generator;
        [SerializeField] private EnemyNavigation navigation;
        [SerializeField] private EnemySpawner spawner;
        [SerializeField] private ResourceWallet wallet;
        [Tooltip("만든 둥지를 담을 곳")]
        [SerializeField] private Transform nestRoot;

        private readonly List<Nest> nests = new List<Nest>();
        private bool guardsPlaced;

        /// <summary>남아 있는 둥지.</summary>
        public IReadOnlyList<Nest> Nests => nests;
        /// <summary>판을 시작할 때의 둥지 수.</summary>
        public int TotalCount { get; private set; }

        /// <summary>둥지가 부서졌을 때. (부서진 둥지, 얻은 자원)</summary>
        public event Action<Nest, IReadOnlyList<ResourceAmount>> NestDestroyed;

        /// <summary>그 둥지가 적을 보내기 시작하는 시각. 그 방향의 습격이 열리지 않으면 무한대.</summary>
        public float GetActivationTime(Nest nest)
        {
            foreach (SpawnUnlock unlock in setup.Campaign.Directions)
            {
                if (navigation.Find(unlock.entrance)?.Name == nest.Direction)
                {
                    return Mathf.Max(unlock.time, spawner.SpawnStartTime);
                }
            }
            return float.PositiveInfinity;
        }

        /// <summary>남은 둥지를 적고, 수비병의 상태에 속한 둥지를 적는다.</summary>
        /// <param name="order">enemies와 같은 순서의 적</param>
        public void Capture(CombatState state, IReadOnlyList<Enemy> order)
        {
            foreach (Nest nest in nests)
            {
                state.nests.Add(new NestState
                {
                    cell = nest.Cell,
                    level = nest.Level,
                    health = nest.Health.Current,
                    active = nest.IsActive,
                    nextSend = nest.NextSend,
                    pending = nest.PendingSquad
                });
            }
            for (int i = 0; i < order.Count; i++)
            {
                foreach (Nest nest in nests)
                {
                    foreach (Enemy guard in nest.Guards)
                    {
                        if (guard != order[i]) continue;

                        state.enemies[i].ofNest = true;
                        state.enemies[i].nest = nest.Cell;
                    }
                }
            }
        }

        /// <summary>
        /// 저장에 없는 둥지는 보상 없이 치우고, 남은 둥지의 상태를 맞춘다. 수비병은 RestoreGuards가 넣는다.
        /// </summary>
        public void Restore(CombatState state)
        {
            // 저장한 판은 이미 처음의 수비병을 세운 뒤다
            guardsPlaced = true;
            foreach (Nest nest in new List<Nest>(nests))
            {
                nest.ForgetGuards();
                NestState saved = state.nests.Find(entry => entry.cell == nest.Cell);
                if (saved == null) Remove(nest);
                else nest.Restore(saved.level, saved.health, saved.active, saved.nextSend, saved.pending);
            }
        }

        /// <param name="enemies">states와 같은 순서의 되살린 적</param>
        public void RestoreGuards(IReadOnlyList<EnemyState> states, IReadOnlyList<Enemy> enemies)
        {
            for (int i = 0; i < states.Count && i < enemies.Count; i++)
            {
                if (!states[i].ofNest || enemies[i] == null) continue;

                Nest nest = nests.Find(entry => entry.Cell == states[i].nest);
                if (nest != null) nest.AddGuard(enemies[i]);
            }
        }

        // 지형과 노드가 만들어진 뒤에 놓는다
        private void Start()
        {
            NestDefinition definition = setup.Map.Nest;
            if (definition == null) return;

            if (definition.Prefab == null || definition.MaxLevel == 0)
            {
                Debug.LogError($"둥지의 모형이나 레벨이 없습니다: {definition.name}", definition);
                return;
            }
            foreach (MapLayout.NestSite site in generator.Layout.Nests)
            {
                Place(definition, site);
            }
            TotalCount = nests.Count;
        }

        private void Place(NestDefinition definition, MapLayout.NestSite site)
        {
            for (int y = -Nest.HalfSize; y <= Nest.HalfSize; y++)
            {
                for (int x = -Nest.HalfSize; x <= Nest.HalfSize; x++)
                {
                    Vector2Int cell = site.Cell + new Vector2Int(x, y);
                    if (!grid.Block(cell)) Debug.LogError($"둥지를 놓을 수 없는 칸입니다: {cell}", this);
                }
            }
            Nest nest = Instantiate(definition.Prefab, grid.CellToWorld(site.Cell), Quaternion.identity, nestRoot);
            nest.name = $"{definition.name} {site.Cell}";
            nest.Initialize(definition, site.Cell, setup.Map.Spawns[site.Spawn].name);
            nest.Destroyed += OnNestDestroyed;
            nests.Add(nest);
        }

        private void Update()
        {
            if (!navigation.HasBase || Time.deltaTime <= 0f) return;

            if (!guardsPlaced)
            {
                guardsPlaced = true;
                foreach (Nest nest in nests) FillGuards(nest);
            }
            float time = spawner.Elapsed;
            foreach (Nest nest in nests)
            {
                float start = GetActivationTime(nest);
                if (time < start) continue;

                if (!nest.IsActive)
                {
                    nest.IsActive = true;
                    nest.NextSend = start + nest.Definition.SendInterval;
                }
                int level = 1 + Mathf.FloorToInt((time - start) / nest.Definition.LevelSeconds);
                level = Mathf.Min(level, nest.Definition.MaxLevel);
                if (nest.Level < level)
                {
                    while (nest.Level < level) nest.LevelUp();
                    FillGuards(nest);
                }
                while (time >= nest.NextSend)
                {
                    nest.NextSend += nest.Definition.SendInterval;
                    Send(nest);
                }
            }
        }

        // 지금의 레벨에 모자란 만큼 수비병과 정예를 세운다
        private void FillGuards(Nest nest)
        {
            NestDefinition definition = nest.Definition;
            int guards = 0;
            int elites = 0;
            foreach (Enemy enemy in nest.Guards)
            {
                if (enemy.Definition == definition.Elite) elites++;
                else guards++;
            }
            int missingGuards = definition.Guard != null ? Mathf.Max(nest.Data.guards - guards, 0) : 0;
            int missingElites = definition.Elite != null ? Mathf.Max(nest.Data.elites - elites, 0) : 0;
            int total = nest.Data.guards + nest.Data.elites;
            for (int i = 0; i < missingGuards + missingElites; i++)
            {
                EnemyDefinition kind = i < missingElites ? definition.Elite : definition.Guard;
                AddGuard(nest, kind, FindPost(nest, total));
            }
        }

        // 둘레의 자리 중에서 다른 수비병의 자리와 가장 먼 곳
        private Vector3 FindPost(Nest nest, int total)
        {
            Vector3 center = grid.CellToWorld(nest.Cell);
            float distance = nest.Definition.GuardDistance * grid.CellSize;
            // 첫 자리는 기지 쪽이다
            Vector3 toBase = navigation.Goal - center;
            float first = Mathf.Atan2(toBase.z, toBase.x);
            Vector3 best = center;
            float bestRoom = -1f;
            int slots = Mathf.Max(total, 1);
            for (int i = 0; i < slots; i++)
            {
                float angle = first + i * Mathf.PI * 2f / slots;
                Vector3 post = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
                float room = float.MaxValue;
                foreach (Enemy guard in nest.Guards)
                {
                    room = Mathf.Min(room, (guard.Post - post).sqrMagnitude);
                }
                // 처음 세울 때처럼 차이가 없으면 앞의 자리를 쓴다
                if (room <= bestRoom + 0.01f) continue;

                bestRoom = room;
                best = post;
            }
            return best;
        }

        private void AddGuard(Nest nest, EnemyDefinition definition, Vector3 post)
        {
            float radius = definition.Prefab.CollisionRadius;
            post = navigation.Resolve(post, radius);
            Enemy enemy = spawner.SpawnOutside(definition, post);
            if (enemy == null) return;

            enemy.Guard(post, GetGate(nest));
            nest.AddGuard(enemy);
        }

        // 수비병이 돌아올 때 향하는 칸. 둥지의 기지 쪽 바로 바깥이다
        private Vector2Int GetGate(Nest nest)
        {
            Vector2Int toBase = navigation.BaseCell - nest.Cell;
            Vector2Int step = Mathf.Abs(toBase.x) > Mathf.Abs(toBase.y)
                ? new Vector2Int(Math.Sign(toBase.x), 0)
                : new Vector2Int(0, Math.Sign(toBase.y));
            return nest.Cell + step * (Nest.HalfSize + 1);
        }

        // 그 시각의 상시 습격에 나오는 적을 둥지의 기지 쪽에서 내보낸다
        private void Send(Nest nest)
        {
            Vector3 center = grid.CellToWorld(nest.Cell);
            Vector3 toBase = (navigation.Goal - center).normalized;
            var side = new Vector3(-toBase.z, 0f, toBase.x);
            Vector3 front = center + toBase * (grid.CellSize * (Nest.HalfSize + 1.5f));
            int squad = nest.Data.squad;
            for (int i = 0; i < squad; i++)
            {
                if (!spawner.TryPickAmbientEnemy(out EnemyDefinition enemy, out float countScale)) return;

                // 적의 수를 바꾸는 효과를 상시 습격과 같은 비율로 적용한다
                nest.PendingSquad += countScale;
                while (nest.PendingSquad >= 0.999f)
                {
                    nest.PendingSquad -= 1f;
                    float offset = (i - (squad - 1) * 0.5f) * grid.CellSize * 0.5f;
                    spawner.SpawnOutside(enemy, navigation.Resolve(front + side * offset, enemy.Prefab.CollisionRadius));
                }
            }
        }

        private void OnNestDestroyed(Nest nest)
        {
            ResourceAmount[] reward = nest.Data.reward;
            wallet.Add(reward);
            nest.ReleaseGuards();
            NestDestroyed?.Invoke(nest, reward);
            Remove(nest);
        }

        // 둥지를 맵에서 치우고 칸을 비운다
        private void Remove(Nest nest)
        {
            nest.Destroyed -= OnNestDestroyed;
            nests.Remove(nest);
            for (int y = -Nest.HalfSize; y <= Nest.HalfSize; y++)
            {
                for (int x = -Nest.HalfSize; x <= Nest.HalfSize; x++)
                {
                    grid.Unblock(nest.Cell + new Vector2Int(x, y));
                }
            }
            // 부서진 모형이 마법을 한 번 더 막지 않게 바로 끈다
            nest.gameObject.SetActive(false);
            Destroy(nest.gameObject);
        }
    }
}
