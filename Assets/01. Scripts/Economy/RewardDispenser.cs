using System;
using System.Collections.Generic;
using TowerDefense.Effects;
using TowerDefense.Enemies;
using TowerDefense.Game;
using TowerDefense.Saving;
using TowerDefense.Spawning;
using UnityEngine;
using UnityEngine.Serialization;

namespace TowerDefense.Economy
{
    /// <summary>
    /// 적 처치 보상과 대습격 완료 보상을 창고에 넣는다. 처치 보상은 적이 나온 시점의 배율과 효과를 적용하며,
    /// 소수점 아래는 모아 두었다가 하나가 차면 준다.
    /// </summary>
    public class RewardDispenser : MonoBehaviour
    {
        [SerializeField] private ResourceWallet wallet;
        [FormerlySerializedAs("waveSpawner")]
        [SerializeField] private EnemySpawner spawner;
        [SerializeField] private GameSetup setup;
        [SerializeField] private RunModifiers modifiers;

        // 아직 주지 못한 소수점 아래의 양
        private readonly Dictionary<ResourceDefinition, float> remainders = new Dictionary<ResourceDefinition, float>();

        /// <summary>대습격 완료 보상을 창고에 넣었을 때. (1부터 센 번호, 준 자원)</summary>
        public event Action<int, IReadOnlyList<ResourceAmount>> RaidRewarded;

        private void OnEnable()
        {
            spawner.EnemyKilled += OnEnemyKilled;
            spawner.RaidCleared += OnRaidCleared;
        }

        private void OnDisable()
        {
            spawner.EnemyKilled -= OnEnemyKilled;
            spawner.RaidCleared -= OnRaidCleared;
        }

        public void Capture(List<NamedValue> values)
        {
            foreach (KeyValuePair<ResourceDefinition, float> kept in remainders)
            {
                values.Add(new NamedValue { name = kept.Key.name, value = kept.Value });
            }
        }

        public void Restore(IEnumerable<NamedValue> values, DataCatalog catalog)
        {
            remainders.Clear();
            foreach (NamedValue value in values)
            {
                ResourceDefinition resource = catalog.Find<ResourceDefinition>(value.name);
                if (resource != null) remainders[resource] = value.value;
            }
        }

        private void OnEnemyKilled(Enemy enemy)
        {
            foreach (ResourceAmount item in enemy.Definition.Reward)
            {
                // 0개는 효과를 더해도 생기지 않는다
                if (item.amount <= 0) continue;

                float amount = modifiers.Get(Stat.KillReward, item.amount * enemy.Stats.RewardScale, enemy.Definition);
                remainders.TryGetValue(item.resource, out float kept);
                amount += kept;
                // 0.0001은 실수 계산 오차로 1이 늦게 나오는 것을 막는다
                int whole = Mathf.FloorToInt(amount + 0.0001f);
                remainders[item.resource] = amount - whole;
                if (whole > 0) wallet.Add(item.resource, whole);
            }
        }

        /// <param name="raid">1부터 센 대습격 번호</param>
        private void OnRaidCleared(int raid)
        {
            RaidDefinition definition = setup.Campaign.Raids[raid - 1];
            if (definition == null) return;

            List<ResourceAmount> reward = modifiers.Scale(definition.ClearReward, Stat.RaidReward);
            wallet.Add(reward);
            RaidRewarded?.Invoke(raid, reward);
        }
    }
}
