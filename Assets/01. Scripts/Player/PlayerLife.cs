using System;
using TowerDefense.Base;
using TowerDefense.Combat;
using TowerDefense.Enemies;
using TowerDefense.Game;
using TowerDefense.Grid;
using TowerDefense.Magic;
using TowerDefense.Saving;
using UnityEngine;

namespace TowerDefense.Player
{
    /// <summary>
    /// 플레이어의 체력, 회복, 사망과 부활. 몸은 배치 모드에서도 그 자리에 남아 적의 공격을 받는다.
    /// 한동안 맞지 않으면 체력이 회복되고, 쓰러지면 잠시 뒤 기지 곁에서 되살아난다. 쓰러진 동안에는 전투 모드로
    /// 바꿀 수 없고, 쓰러질 때마다 기다리는 시간이 늘어난다. 시간은 게임 시간이다.
    /// </summary>
    [RequireComponent(typeof(Health), typeof(CharacterController))]
    public class PlayerLife : MonoBehaviour, IEnemyTarget
    {
        // 바닥에서 이만큼 아래면 떨어진 것으로 본다
        private const float FallDepth = 1f;

        [SerializeField] private GameSetup setup;
        [SerializeField] private GameModeController modeController;
        [SerializeField] private EnemyNavigation navigation;
        [SerializeField] private BaseStarter starter;
        [SerializeField] private PlayerMana mana;
        [Tooltip("쓰러진 동안 감추는 몸의 모형")]
        [SerializeField] private GameObject body;

        private PlayerStatsDefinition Stats => setup.Content.Player;
        private Health health;
        private CharacterController controller;
        private FirstPersonController movement;
        private float sinceHit = float.MaxValue;

        public Health Health => health != null ? health : health = GetComponent<Health>();
        public bool IsDead { get; private set; }
        /// <summary>몸이 안개를 걷는 시야의 반지름(칸).</summary>
        public int SightRadius => Stats.SightRadius;
        /// <summary>쓰러진 횟수.</summary>
        public int Deaths { get; private set; }
        /// <summary>되살아나기까지 남은 시간(초). 살아 있으면 0.</summary>
        public float RespawnRemaining { get; private set; }
        /// <summary>마지막으로 맞은 뒤 지난 게임 시간(초). 맞은 적이 없으면 아주 큰 값.</summary>
        public float TimeSinceHit => sinceHit;

        IDamageable IEnemyTarget.Damageable => Health;
        Vector3 IEnemyTarget.Position => transform.position;
        float IEnemyTarget.Radius => controller != null ? controller.radius : 0.4f;

        /// <summary>맞을 때마다 호출된다.</summary>
        public event Action Damaged;
        public event Action Died;
        public event Action Respawned;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            movement = GetComponent<FirstPersonController>();
            Health.Initialize(Stats.MaxHealth);
        }

        private void OnEnable()
        {
            navigation.PlayerTarget = this;
            Health.Damaged += OnDamaged;
            Health.Died += OnDied;
        }

        private void OnDisable()
        {
            if (ReferenceEquals(navigation.PlayerTarget, this)) navigation.PlayerTarget = null;
            Health.Damaged -= OnDamaged;
            Health.Died -= OnDied;
        }

        private void Update()
        {
            float deltaTime = Time.deltaTime;
            if (deltaTime <= 0f) return;

            if (IsDead)
            {
                RespawnRemaining = Mathf.Max(RespawnRemaining - deltaTime, 0f);
                if (RespawnRemaining <= 0f) Respawn();
                return;
            }

            if (sinceHit < float.MaxValue) sinceHit += deltaTime;
            // 회복이 시작되는 순간까지의 시간은 빼고 회복해, 프레임 속도에 따라 달라지지 않게 한다
            float healing = Mathf.Min(deltaTime, sinceHit - Stats.HealDelay);
            if (healing > 0f) Health.Heal(Stats.HealPerSecond * healing);
        }

        /// <summary>몸의 위치와 체력, 사망의 상태를 적는다.</summary>
        public void Capture(PlayerState state)
        {
            state.position = transform.position;
            state.yaw = transform.eulerAngles.y;
            state.health = Health.Current;
            state.sinceHit = sinceHit;
            state.dead = IsDead;
            state.deaths = Deaths;
            state.respawn = RespawnRemaining;
        }

        public void Restore(PlayerState state)
        {
            // CharacterController가 켜져 있으면 위치를 바로 바꿀 수 없다
            controller.enabled = false;
            transform.SetPositionAndRotation(state.position, Quaternion.Euler(0f, state.yaw, 0f));
            Health.Restore(state.health);
            sinceHit = state.sinceHit;
            IsDead = state.dead;
            Deaths = state.deaths;
            RespawnRemaining = state.respawn;
            modeController.CombatLocked = IsDead;
            // 맵 밖으로 떨어진 채 저장한 판은 기지 곁에서 이어한다
            if (IsLost(state.position)) starter.MovePlayerToBase();
            Show(!IsDead);
        }

        // 맵 밖이거나 바닥 아래인 위치
        private bool IsLost(Vector3 position)
        {
            BuildGrid grid = navigation.Grid;
            return !grid.IsInside(position, 0f) || position.y < grid.transform.position.y - FallDepth;
        }

        private void OnDamaged(Health damaged)
        {
            sinceHit = 0f;
            Damaged?.Invoke();
        }

        private void OnDied(Health dead)
        {
            IsDead = true;
            RespawnRemaining = Mathf.Min(Stats.RespawnSeconds + Stats.RespawnIncrease * Deaths, Stats.MaxRespawnSeconds);
            Deaths++;
            modeController.CombatLocked = true;
            modeController.SetMode(GameMode.Build);
            Show(false);
            Died?.Invoke();
        }

        private void Respawn()
        {
            IsDead = false;
            sinceHit = float.MaxValue;
            Health.Initialize(Stats.MaxHealth);
            mana.Refill();
            starter.MovePlayerToBase();
            Show(true);
            modeController.CombatLocked = false;
            Respawned?.Invoke();
        }

        // 쓰러진 몸은 보이지 않고 다른 것을 막지 않는다
        private void Show(bool visible)
        {
            if (body != null) body.SetActive(visible);
            controller.enabled = visible;
            if (movement != null) movement.enabled = visible;
        }
    }
}
