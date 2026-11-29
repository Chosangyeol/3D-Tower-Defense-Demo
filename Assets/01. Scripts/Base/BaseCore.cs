using TowerDefense.Combat;
using TowerDefense.Effects;
using TowerDefense.Enemies;
using TowerDefense.Game;
using TowerDefense.Spawning;
using UnityEngine;
using UnityEngine.Serialization;

namespace TowerDefense.Base
{
    /// <summary>
    /// 지켜야 할 기지. 도착한 적들이 같은 오브젝트의 Health를 직접 공격한다.
    /// 최대 체력은 맵 데이터를 따르고, 위치는 판을 시작할 때 고른 칸이다. 놓기 전에는 보이지 않는다.
    /// 회복 효과가 있으면 대습격을 막을 때마다 체력을 되찾는다.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class BaseCore : MonoBehaviour
    {
        [SerializeField] private GameSetup setup;
        [SerializeField] private RunModifiers modifiers;
        [FormerlySerializedAs("paths")]
        [SerializeField] private EnemyNavigation navigation;
        [FormerlySerializedAs("waveSpawner")]
        [SerializeField] private EnemySpawner spawner;

        private Health health;

        private void Awake()
        {
            health = GetComponent<Health>();
            health.Initialize(modifiers.GetInt(Stat.BaseHealth, setup.Map.BaseHealth));
        }

        private void OnEnable()
        {
            spawner.RaidCleared += OnRaidCleared;
            navigation.BasePlaced += OnPlaced;
        }

        private void OnDisable()
        {
            spawner.RaidCleared -= OnRaidCleared;
            navigation.BasePlaced -= OnPlaced;
        }

        private void OnRaidCleared(int raid)
        {
            health.Heal(modifiers.GetInt(Stat.BaseHealPerRaid, 0f));
        }

        private void Start()
        {
            if (navigation.HasBase) OnPlaced();
            else Show(false);
        }

        private void OnPlaced()
        {
            // 높이는 씬에 놓은 그대로 둔다
            Vector3 position = navigation.Goal;
            transform.position = new Vector3(position.x, transform.position.y, position.z);
            Show(true);
        }

        private void Show(bool visible)
        {
            foreach (Renderer part in GetComponentsInChildren<Renderer>()) part.enabled = visible;
            foreach (Collider part in GetComponentsInChildren<Collider>()) part.enabled = visible;
        }
    }
}
