using System;
using System.Collections.Generic;
using TowerDefense.Combat;
using TowerDefense.Enemies;
using TowerDefense.Grid;
using UnityEngine;

namespace TowerDefense.Nests
{
    /// <summary>
    /// 맵에 놓인 둥지 하나. 3×3칸을 막으며, 체력은 같은 오브젝트의 Health가 관리한다.
    /// 적을 보내고 레벨을 올리고 수비병을 세우는 일은 NestSystem이 맡고, 여기에는 이번 판의 상태만 둔다.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class Nest : MonoBehaviour
    {
        /// <summary>가운데 칸에서 이 칸 수까지가 둥지의 자리다.</summary>
        public const int HalfSize = 1;

        [Tooltip("레벨이 오를 때마다 키우는 모형")]
        [SerializeField] private Transform visual;
        [Tooltip("레벨마다 모형의 높이를 늘리는 비율")]
        [SerializeField, Min(0f)] private float heightPerLevel = 0.35f;

        private readonly List<Enemy> guards = new List<Enemy>();

        public NestDefinition Definition { get; private set; }
        public Health Health { get; private set; }
        /// <summary>가운데 칸.</summary>
        public Vector2Int Cell { get; private set; }
        /// <summary>둥지가 속한 방향의 이름. 맵 데이터의 나오는 곳 이름과 같다.</summary>
        public string Direction { get; private set; }
        public int Level { get; private set; }
        public NestLevel Data => Definition.GetLevel(Level);
        /// <summary>적을 보내기 시작했는지 여부.</summary>
        public bool IsActive { get; internal set; }
        public bool IsAlive => Health.IsAlive;
        /// <summary>살아서 둥지를 지키는 수비병과 정예.</summary>
        public IReadOnlyList<Enemy> Guards => guards;
        /// <summary>다음에 적을 보내는 시각.</summary>
        public float NextSend { get; internal set; }
        // 적의 수를 바꾸는 효과 때문에 아직 다 차지 않아 보내지 못한 양
        internal float PendingSquad { get; set; }

        /// <summary>부서지는 순간 한 번 호출된다.</summary>
        public event Action<Nest> Destroyed;

        public void Initialize(NestDefinition definition, Vector2Int cell, string direction)
        {
            Definition = definition;
            Cell = cell;
            Direction = direction;
            Level = 1;
            Health.Initialize(Data.health);
            ShowLevel();
        }

        /// <summary>그 위치에서 둥지가 차지하는 자리까지의 수평 거리. 자리 안이면 0.</summary>
        public float DistanceTo(BuildGrid grid, Vector3 position)
        {
            Vector3 offset = position - grid.CellToWorld(Cell);
            float half = grid.CellSize * (HalfSize + 0.5f);
            float x = Mathf.Max(Mathf.Abs(offset.x) - half, 0f);
            float z = Mathf.Max(Mathf.Abs(offset.z) - half, 0f);
            return Mathf.Sqrt(x * x + z * z);
        }

        // 남은 체력의 비율은 그대로 두고 최대 체력을 늘린다
        internal void LevelUp()
        {
            if (Level >= Definition.MaxLevel) return;

            Level++;
            Health.Resize(Data.health);
            ShowLevel();
        }

        internal void AddGuard(Enemy guard)
        {
            guards.Add(guard);
            guard.Finished += OnGuardFinished;
        }

        /// <summary>저장한 레벨과 상태로 맞춘다.</summary>
        internal void Restore(int level, float health, bool active, float nextSend, float pendingSquad)
        {
            while (Level < level && Level < Definition.MaxLevel) LevelUp();
            Health.Restore(health);
            IsActive = active;
            NextSend = nextSend;
            PendingSquad = pendingSquad;
        }

        // 수비병을 내보내지 않은 상태로 만든다. 저장한 수비병을 넣기 전에 쓴다
        internal void ForgetGuards()
        {
            foreach (Enemy guard in guards) guard.Finished -= OnGuardFinished;
            guards.Clear();
        }

        // 둥지가 부서지면 살아남은 수비병은 기지로 간다
        internal void ReleaseGuards()
        {
            foreach (Enemy guard in guards)
            {
                guard.Finished -= OnGuardFinished;
                guard.March();
            }
            guards.Clear();
        }

        private void OnGuardFinished(Enemy guard, EnemyOutcome outcome)
        {
            guard.Finished -= OnGuardFinished;
            guards.Remove(guard);
        }

        private void ShowLevel()
        {
            if (visual != null) visual.localScale = new Vector3(1f, 1f + heightPerLevel * (Level - 1), 1f);
        }

        private void Awake()
        {
            Health = GetComponent<Health>();
            Health.Died += OnDied;
        }

        private void OnDestroy()
        {
            Health.Died -= OnDied;
        }

        private void OnDied(Health health)
        {
            Destroyed?.Invoke(this);
        }
    }
}
