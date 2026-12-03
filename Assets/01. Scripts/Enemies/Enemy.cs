using System;
using System.Collections.Generic;
using TowerDefense.Buildings;
using TowerDefense.Combat;
using TowerDefense.Saving;
using TowerDefense.Structures;
using UnityEngine;

namespace TowerDefense.Enemies
{
    /// <summary>적이 사라진 이유.</summary>
    public enum EnemyOutcome
    {
        Killed, // 처치됨
        Removed // 그 밖의 제거 (씬 종료 등)
    }

    /// <summary>
    /// 기지를 향해 가는 적. 칸에 상관없이 움직이며 지형과 설치물에 막힌다. 기지로 곧장 가면서 지나갈 수 없는 것만
    /// 돌아가고, 앞을 막은 설치물은 부순다. 지나가다 가까운 타워와 건물도 멈춰서 부수며, 벽처럼 길만 막는 것은
    /// 앞을 막았을 때만 부순다.
    /// 지상의 적끼리는 겹치지 않으며, 기지에 닿은 적만 기지를 공격한다.
    /// 플레이어는 따라가지 않지만, 몸에 닿으면 닿아 있는 동안 멈춰서 공격한다.
    /// 지키는 적(둥지의 수비병, 떠도는 정예)은 기지로 가지 않고 정해진 자리에 서서, 플레이어가 가까이 오거나
    /// 플레이어에게 공격받으면 쫓아온다. 전진 명령을 받으면 다른 적처럼 기지로 간다.
    /// 비행하는 적은 지형과 설치물에 상관없이 기지로 곧장 날아가고, 지형의 감속과 부착물이 통하지 않는다.
    /// 체력은 같은 오브젝트의 Health가 관리하고, 0이 되면 사라진다. 능력은 적 데이터를, 수치는 출발할 때 받은 값을 따른다.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class Enemy : MonoBehaviour
    {
        // 감속이 아무리 강해도 완전히 멈추지는 않는다
        private const float MaxSlowRatio = 0.9f;
        // 부착물의 감속은 벗어나면 곧 풀린다
        private const float AttachmentSlowSeconds = 0.2f;
        // 이만큼 가까우면 닿은 것이고, 공격하던 대상은 이만큼 벌어질 때까지 놓지 않는다 (뒤의 적에게 밀릴 수 있다)
        private const float Reach = 0.1f;
        private const float LeaveReach = 0.4f;
        // 큰 적도 한 칸 너비의 길은 지나갈 수 있게, 부딪히는 반지름은 이 값을 넘지 않는다
        private const float MaxCollisionRadius = 0.8f;
        // 플레이어는 이만큼 가까우면 닿은 것이고, 위아래로는 이만큼까지 닿는다
        private const float PlayerReach = 0.25f;
        private const float PlayerHeight = 2f;
        // 도는 빠르기 (초당 각도)
        private const float TurnSpeed = 540f;
        // 지키는 자리에 이만큼 가까우면 더 움직이지 않는다
        private const float PostReach = 0.3f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly Color SlowedColor = new Color(0.55f, 0.85f, 1f);
        private static readonly Color FrozenColor = new Color(0.9f, 0.97f, 1f);
        // 질감이 있는 모형은 색을 곱해도 잘 안 보여 빛을 더한다. 발광이 꺼진 머티리얼(도형)에는 영향이 없다
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly Color SlowedGlow = new Color(0f, 0.06f, 0.22f);
        private static readonly Color FrozenGlow = new Color(0.28f, 0.4f, 0.52f);
        private static readonly List<Enemy> active = new List<Enemy>();

        [SerializeField] private Transform aimPoint;
        [Tooltip("몸의 반지름. 공격 대상 앞에서 멈추는 위치와 다른 것에 부딪히는 크기를 정한다")]
        [SerializeField, Min(0f)] private float bodyRadius = 0.45f;

        private readonly List<EnemyAbilityRuntime> abilities = new List<EnemyAbilityRuntime>();

        private EnemyNavigation navigation;
        private IDamageable goal;
        // 기지까지 남은 거리. 움직일 때마다 한 번만 계산한다
        private float remainingDistance = float.MaxValue;
        // 공격하는 설치물과 그 칸. 기지를 공격할 때는 target만 정해진다
        private Structure targetStructure;
        private Vector2Int targetCell;
        private IDamageable target;
        // 기지로 가면서 지금 향하는 위치
        private Vector3 marchPoint;
        private float attackCooldown;
        private float speedBonus;
        private float slowRatio;
        private float slowRemaining;
        private float vulnerableRemaining;
        private float frozenRemaining;
        // 공격하는 플레이어. 플레이어를 노리지 않으면 null
        private IEnemyTarget playerTarget;
        private bool finished;
        // 지키는 적이 돌아갈 때 길이 향하는 칸
        private Vector2Int home;
        // 플레이어에게 공격받아, 거리에 상관없이 쫓는 중
        private bool provoked;
        // 쫓기를 그만두고 자리로 돌아가는 중. 도착하면 체력을 회복한다
        private bool returning;

        /// <summary>씬에 있는 적 목록. 타겟을 고를 때 사용한다.</summary>
        public static IReadOnlyList<Enemy> Active => active;

        public EnemyDefinition Definition { get; private set; }
        public EnemyStats Stats { get; private set; }
        public Health Health { get; private set; }
        public bool IsFlying => Definition != null && Definition.Flying;
        /// <summary>지금 있는 칸.</summary>
        public Vector2Int Cell => navigation.Grid.WorldToCell(transform.position);
        /// <summary>기지까지 남은 거리. 작을수록 앞선 적이다.</summary>
        public float RemainingDistance => remainingDistance;
        /// <summary>공격하려는 설치물. 가는 중일 수도 있다. 기지를 노리거나 없으면 null.</summary>
        public Structure TargetStructure => targetStructure;
        /// <summary>대상에 닿아서 공격하는 중인지 여부.</summary>
        public bool IsAttacking { get; private set; }
        /// <summary>기지에 닿아서 공격하는 중인지 여부.</summary>
        public bool IsAttackingBase => IsAttacking && target == goal;
        public bool IsAlive => navigation != null && !finished && Health.IsAlive;
        public bool IsSlowed => slowRemaining > 0f;
        /// <summary>스킬로 멈춘 상태인지 여부. 움직이지도 공격하지도 않고 능력도 쓰지 않는다.</summary>
        public bool IsFrozen => frozenRemaining > 0f;
        /// <summary>안개에 가려지지 않아 보이는지 여부. 타워는 보이는 적만 공격한다.</summary>
        public bool IsRevealed { get; private set; } = true;
        /// <summary>플레이어에게 닿아서 공격하는 중인지 여부.</summary>
        public bool IsAttackingPlayer => IsAttacking && playerTarget != null;
        /// <summary>능력의 속도 변화와 감속을 반영한 이동 속도.</summary>
        public float MoveSpeed =>
            Stats.MoveSpeed * Mathf.Max(1f + speedBonus, 0f) * (IsSlowed ? 1f - slowRatio : 1f);
        /// <summary>기지로 가지 않고 자리를 지키는 적인지 여부.</summary>
        public bool IsGuarding { get; private set; }
        /// <summary>지키는 적이 플레이어를 쫓는 중인지 여부.</summary>
        public bool IsChasing { get; private set; }
        /// <summary>지키는 자리.</summary>
        public Vector3 Post { get; private set; }
        public float BodyRadius => bodyRadius;
        /// <summary>지형·설치물·다른 적과 부딪히는 반지름.</summary>
        public float CollisionRadius => Mathf.Min(bodyRadius, MaxCollisionRadius);
        /// <summary>투사체가 향하는 위치.</summary>
        public Vector3 AimPosition => aimPoint != null ? aimPoint.position : transform.position;

        /// <summary>적이 사라질 때 한 번 호출된다.</summary>
        public event Action<Enemy, EnemyOutcome> Finished;
        /// <summary>능력이 부하를 부를 때 호출된다. (부른 적, 부하의 데이터, 수)</summary>
        public event Action<Enemy, EnemyDefinition, int> SummonRequested;

        /// <param name="stats">나온 시점의 배율과 효과를 적용한 수치</param>
        /// <param name="goalTarget">도착해서 공격할 대상 (기지)</param>
        /// <param name="position">출발하는 위치. 몸이 걸리지 않는 곳이어야 한다</param>
        public void Initialize(EnemyDefinition definition, EnemyStats stats, EnemyNavigation enemyNavigation,
            IDamageable goalTarget, Vector3 position)
        {
            Definition = definition;
            Stats = stats;
            Health.Initialize(stats.MaxHealth);
            navigation = enemyNavigation;
            goal = goalTarget;
            float height = definition.Flying ? definition.FlightHeight : 0f;
            transform.position = new Vector3(position.x, navigation.Grid.transform.position.y + height, position.z);
            Stop();
            if (definition.Flying) Aim(goal, null, navigation.BaseCell);
            Face(navigation.Goal);
            UpdateRemainingDistance();

            abilities.Clear();
            foreach (EnemyAbility ability in definition.Abilities)
            {
                if (ability != null) abilities.Add(ability.CreateRuntime(this));
            }
        }

        /// <summary>그 자리를 지키게 한다.</summary>
        /// <param name="post">서 있을 곳. 몸이 걸리지 않는 곳이어야 한다</param>
        /// <param name="homeCell">멀리서 돌아올 때 길이 향하는 칸</param>
        public void Guard(Vector3 post, Vector2Int homeCell)
        {
            if (!IsAlive) return;

            Post = new Vector3(post.x, transform.position.y, post.z);
            home = homeCell;
            IsGuarding = true;
            IsChasing = provoked = returning = false;
            Stop();
        }

        /// <summary>지키기를 그만두고 기지로 간다.</summary>
        public void March()
        {
            if (!IsGuarding) return;

            IsGuarding = IsChasing = provoked = returning = false;
            Stop();
        }

        /// <summary>
        /// 플레이어의 마법이나 스킬에 맞았을 때 알린다. 지키는 적은 거리에 상관없이 플레이어가 쓰러질 때까지 쫓는다.
        /// </summary>
        public void Provoke()
        {
            if (!IsAlive || !IsGuarding) return;

            provoked = IsChasing = true;
            returning = false;
        }

        /// <summary>속도 비율을 더한다. 0.3은 +30%.</summary>
        public void AddSpeedBonus(float percent)
        {
            speedBonus += percent;
        }

        /// <summary>
        /// 정해진 시간 동안 이동 속도를 줄인다. 감속은 겹쳐 쌓이지 않고 가장 강한 것을 따르며,
        /// 같은 세기면 남은 시간을 늘린다. 공격 속도에는 영향이 없다.
        /// </summary>
        /// <param name="damageTaken">이 감속이 이어지는 동안 받는 피해가 늘어나는 비율. 감속과 따로 겨룬다</param>
        public void ApplySlow(float ratio, float seconds, float damageTaken = 0f)
        {
            if (!IsAlive || ratio <= 0f || seconds <= 0f) return;

            ApplyVulnerability(damageTaken, seconds);
            ratio = Mathf.Min(ratio, MaxSlowRatio);
            if (!IsSlowed || ratio > slowRatio)
            {
                slowRatio = ratio;
                slowRemaining = seconds;
                Tint();
            }
            else if (Mathf.Approximately(ratio, slowRatio))
            {
                slowRemaining = Mathf.Max(slowRemaining, seconds);
            }
        }

        /// <summary>정해진 시간 동안 완전히 멈춘다. 이미 멈춰 있으면 더 긴 쪽을 따른다.</summary>
        public void Freeze(float seconds)
        {
            if (!IsAlive || seconds <= 0f) return;

            frozenRemaining = Mathf.Max(frozenRemaining, seconds);
            Tint();
        }

        // 감속과 마찬가지로 겹쳐 쌓이지 않고 가장 강한 것을 따른다
        private void ApplyVulnerability(float bonus, float seconds)
        {
            if (bonus <= 0f) return;

            if (vulnerableRemaining <= 0f || bonus > Health.DamageBonus)
            {
                Health.SetDamageBonus(bonus);
                vulnerableRemaining = seconds;
            }
            else if (Mathf.Approximately(bonus, Health.DamageBonus))
            {
                vulnerableRemaining = Mathf.Max(vulnerableRemaining, seconds);
            }
        }

        /// <summary>다른 적에게 밀려난다. 지형과 설치물 속으로는 밀리지 않는다.</summary>
        public void Shift(Vector2 offset)
        {
            if (!IsAlive || IsFlying) return;

            // 많은 적에게 한꺼번에 밀려도 멀리 튀지 않게 한다
            offset = Vector2.ClampMagnitude(offset, CollisionRadius);
            Vector3 position = transform.position + new Vector3(offset.x, 0f, offset.y);
            transform.position = navigation.Resolve(position, CollisionRadius);
        }

        /// <summary>보이는지를 바꾸고 모형을 보이거나 감춘다. 전장의 안개(FogOfWar)가 정한다.</summary>
        public void SetRevealed(bool revealed)
        {
            if (IsRevealed == revealed) return;

            IsRevealed = revealed;
            foreach (Renderer part in GetComponentsInChildren<Renderer>(true))
            {
                part.enabled = revealed;
            }
        }

        public void RequestSummon(EnemyDefinition summoned, int count)
        {
            if (IsAlive && summoned != null && count > 0) SummonRequested?.Invoke(this, summoned, count);
        }

        /// <summary>저장할 상태를 적는다. 속한 대습격과 둥지는 부르는 쪽이 적는다.</summary>
        public void Capture(EnemyState state)
        {
            state.definition = Definition.name;
            state.maxHealth = Stats.MaxHealth;
            state.moveSpeed = Stats.MoveSpeed;
            state.attackDamage = Stats.AttackDamage;
            state.rewardScale = Stats.RewardScale;
            state.position = transform.position;
            state.yaw = transform.eulerAngles.y;
            state.health = Health.Current;
            state.damageBonus = Health.DamageBonus;
            state.speedBonus = speedBonus;
            state.slowRatio = slowRatio;
            state.slow = slowRemaining;
            state.vulnerable = vulnerableRemaining;
            state.frozen = frozenRemaining;
            state.attackCooldown = attackCooldown;
            state.aim = target == null || IsTargetGone ? EnemyAim.None
                : playerTarget != null ? EnemyAim.Player
                : HasStructureTarget ? EnemyAim.Structure
                : EnemyAim.Base;
            state.targetCell = targetCell;
            state.attacking = IsAttacking;
            state.march = marchPoint;
            state.guarding = IsGuarding;
            state.chasing = IsChasing;
            state.provoked = provoked;
            state.returning = returning;
            state.post = Post;
            state.home = home;
            foreach (EnemyAbilityRuntime ability in abilities)
            {
                var saved = new AbilityState();
                ability.Capture(saved);
                state.abilities.Add(saved);
            }
        }

        /// <summary>새로 내보낸 뒤 저장한 상태로 맞춘다. 노리던 설치물을 되살린 뒤에 부른다.</summary>
        public void Restore(EnemyState state)
        {
            transform.SetPositionAndRotation(state.position, Quaternion.Euler(0f, state.yaw, 0f));
            Health.Restore(state.health);
            Health.SetDamageBonus(state.damageBonus);
            speedBonus = state.speedBonus;
            slowRatio = state.slowRatio;
            slowRemaining = state.slow;
            vulnerableRemaining = state.vulnerable;
            frozenRemaining = state.frozen;
            marchPoint = state.march;
            IsGuarding = state.guarding;
            IsChasing = state.chasing;
            provoked = state.provoked;
            returning = state.returning;
            Post = state.post;
            home = state.home;
            foreach (EnemyAbilityRuntime ability in abilities)
            {
                AbilityState saved = state.abilities.Find(entry => entry.ability == ability.Name);
                if (saved != null) ability.Restore(saved);
            }
            RestoreAim(state);
            // 공격 간격은 노릴 것을 정한 뒤에 맞춘다
            attackCooldown = state.attackCooldown;
            UpdateRemainingDistance();
            Tint();
        }

        private void RestoreAim(EnemyState state)
        {
            Stop();
            targetCell = state.targetCell;
            switch (state.aim)
            {
                case EnemyAim.Base:
                    target = goal;
                    break;
                case EnemyAim.Structure:
                    targetStructure = navigation.GetStructure(state.targetCell);
                    if (targetStructure == null) targetStructure = null;
                    else target = targetStructure.Health;
                    break;
                case EnemyAim.Player:
                    playerTarget = navigation.PlayerTarget;
                    target = playerTarget?.Damageable;
                    break;
            }
            IsAttacking = state.attacking && target != null;
        }

        private void Awake()
        {
            Health = GetComponent<Health>();
            Health.Died += OnDied;
        }

        private void OnEnable()
        {
            active.Add(this);
        }

        private void OnDisable()
        {
            active.Remove(this);
        }

        private void Update()
        {
            if (!IsAlive) return;

            UpdateSlow(Time.deltaTime);
            UpdateVulnerability(Time.deltaTime);
            if (IsFrozen)
            {
                // 멈춘 동안에도 부착물은 작용한다
                UpdateFreeze(Time.deltaTime);
                if (!IsFlying) UpdateAttachments(Time.deltaTime);
                return;
            }
            UpdateAbilities(Time.deltaTime);
            if (IsFlying)
            {
                if (IsAttacking) Attack(Time.deltaTime);
                else Fly(MoveSpeed * Time.deltaTime);
                UpdateRemainingDistance();
                return;
            }
            UpdateAttachments(Time.deltaTime);
            if (!IsAlive || Time.deltaTime <= 0f) return;

            if (IsGuarding)
            {
                UpdateGuard(Time.deltaTime);
            }
            else
            {
                ChooseTarget();
                UpdateAttacking();
                if (IsAttacking) Attack(Time.deltaTime);
                else Walk(MoveSpeed * navigation.Terrain.GetSpeed(Cell) * Time.deltaTime);
            }
            UpdateRemainingDistance();
        }

        // 플레이어는 닿아 있을 때만 노린다
        private void UpdateAttacking()
        {
            IsAttacking = target != null
                          && (playerTarget != null || GetGap(targetCell) <= (IsAttacking ? LeaveReach : Reach));
        }

        private void UpdateGuard(float deltaTime)
        {
            IEnemyTarget player = navigation.PlayerTarget;
            UpdateAlert(player);
            bool moving = ChooseGuardTarget(player, out Vector3 destination);
            UpdateAttacking();
            if (IsAttacking) Attack(deltaTime);
            else if (moving) Step(destination, MoveSpeed * navigation.Terrain.GetSpeed(Cell) * deltaTime);
        }

        // 쫓을지 돌아갈지 정한다. 거리는 플레이어와 지키는 자리 사이를 잰다
        private void UpdateAlert(IEnemyTarget player)
        {
            if (player == null || !player.Damageable.IsAlive)
            {
                provoked = false;
                if (IsChasing) EndChase();
            }
            else
            {
                Vector3 offset = player.Position - Post;
                offset.y = 0f;
                float cells = offset.magnitude / navigation.Grid.CellSize;
                if (!IsChasing && cells <= Definition.AggroDistance)
                {
                    IsChasing = true;
                    returning = false;
                }
                else if (IsChasing && !provoked && cells > Definition.LeashDistance)
                {
                    EndChase();
                }
            }
            if (returning && GroundDistance(Post) <= navigation.Grid.CellSize)
            {
                returning = false;
                Health.Heal(Health.Max);
            }
        }

        private void EndChase()
        {
            IsChasing = false;
            returning = true;
            Stop();
        }

        // 지키는 적이 노릴 것과 갈 곳을 정한다. 붙어 있는 설치물, 닿은 플레이어, 가까운 타워와 건물, 길을 막은 것의
        // 순서다. 움직일 곳이 없으면 false
        private bool ChooseGuardTarget(IEnemyTarget player, out Vector3 destination)
        {
            destination = transform.position;
            if (IsTargetGone) Stop();
            if (HasStructureTarget && IsAttacking && GetGap(targetCell) <= LeaveReach) return false;
            if (TryAimPlayer()) return false;

            if (navigation.TryFindNearby(transform.position, CollisionRadius, navigation.NearAttackRange,
                    out Structure near, out Vector2Int nearCell))
            {
                Aim(near.Health, near, nearCell);
                destination = Level(navigation.Grid.CellToWorld(nearCell));
                return true;
            }
            if (!IsChasing && GroundDistance(Post) <= PostReach)
            {
                Stop();
                return false;
            }

            destination = navigation.GetTrailWaypoint(Definition, transform.position, CollisionRadius,
                IsChasing ? player.Position : Post, home, IsChasing, out Structure blocking,
                out Vector2Int blockingCell);
            if (blocking != null) Aim(blocking.Health, blocking, blockingCell);
            else Stop();
            return true;
        }

        // 지금 높이의 같은 곳
        private Vector3 Level(Vector3 position)
        {
            position.y = transform.position.y;
            return position;
        }

        private void OnDestroy()
        {
            Health.Died -= OnDied;
            Finish(EnemyOutcome.Removed);
        }

        private void UpdateAbilities(float deltaTime)
        {
            float healthRatio = Health.Current / Health.Max;
            foreach (EnemyAbilityRuntime ability in abilities)
            {
                ability.Update(healthRatio, deltaTime);
            }
        }

        private void UpdateSlow(float deltaTime)
        {
            if (!IsSlowed) return;

            slowRemaining -= deltaTime;
            if (!IsSlowed) Tint();
        }

        private void UpdateFreeze(float deltaTime)
        {
            frozenRemaining -= deltaTime;
            if (!IsFrozen) Tint();
        }

        private void UpdateVulnerability(float deltaTime)
        {
            if (vulnerableRemaining <= 0f) return;

            vulnerableRemaining -= deltaTime;
            if (vulnerableRemaining <= 0f) Health.SetDamageBonus(0f);
        }

        // 가까운 건물에 붙은 부착물이 작용한다. 여럿이면 피해와 감속 각각 가장 강한 것을 따른다
        private void UpdateAttachments(float deltaTime)
        {
            if (deltaTime <= 0f) return;

            float damage = 0f;
            float slow = 0f;
            Vector2Int cell = Cell;
            for (int y = cell.y - 1; y <= cell.y + 1; y++)
            {
                for (int x = cell.x - 1; x <= cell.x + 1; x++)
                {
                    var near = new Vector2Int(x, y);
                    if (!(navigation.GetStructure(near) is Building building) || building.Attachment == null
                        || GetGap(near) > building.Attachment.Range) continue;

                    damage = Mathf.Max(damage, building.Attachment.DamagePerSecond);
                    slow = Mathf.Max(slow, building.Attachment.SlowRatio);
                }
            }
            if (slow > 0f) ApplySlow(slow, AttachmentSlowSeconds);
            if (damage > 0f) Health.TakeDamage(damage * deltaTime);
        }

        // 멈춘 적은 하얗게, 감속된 적은 파랗게 보여준다. 머티리얼 에셋은 바꾸지 않는다
        private void Tint()
        {
            MaterialPropertyBlock block = null;
            if (IsFrozen || IsSlowed)
            {
                block = new MaterialPropertyBlock();
                block.SetColor(BaseColorId, IsFrozen ? FrozenColor : SlowedColor);
                block.SetColor(EmissionColorId, IsFrozen ? FrozenGlow : SlowedGlow);
            }
            foreach (Renderer part in GetComponentsInChildren<Renderer>())
            {
                part.SetPropertyBlock(block);
            }
        }

        // 팔리거나 부서진 설치물은 Unity에서 null과 같아지므로, 참조가 남아 있는지로 공격하던 것을 구분한다
        private bool HasStructureTarget => !ReferenceEquals(targetStructure, null);
        private bool IsTargetGone =>
            HasStructureTarget && (targetStructure == null || navigation.GetStructure(targetCell) != targetStructure);

        // 몸의 가장자리에서 그 칸의 네모까지의 거리
        private float GetGap(Vector2Int cell)
        {
            return navigation.Grid.DistanceToCell(cell, transform.position) - CollisionRadius;
        }

        // 지금 노릴 것을 정한다. 기지, 붙어 있는 설치물, 닿은 플레이어, 가까운 타워와 건물, 길을 막은 것의 순서다
        private void ChooseTarget()
        {
            if (IsTargetGone) Stop();

            if (GetGap(navigation.BaseCell) <= (target == goal && IsAttacking ? LeaveReach : Reach))
            {
                Aim(goal, null, navigation.BaseCell);
                return;
            }
            if (target == goal) Stop();
            if (HasStructureTarget && IsAttacking && GetGap(targetCell) <= LeaveReach) return;
            if (TryAimPlayer()) return;

            if (navigation.TryFindNearby(transform.position, CollisionRadius, navigation.NearAttackRange,
                    out Structure near, out Vector2Int nearCell))
            {
                Aim(near.Health, near, nearCell);
                return;
            }

            marchPoint = navigation.GetMarchWaypoint(transform.position, CollisionRadius, out Structure blocking,
                out Vector2Int blockingCell);
            if (blocking != null) Aim(blocking.Health, blocking, blockingCell);
            else Stop();
        }

        // 몸이 플레이어에게 닿았으면 플레이어를 노린다. 벗어났거나 쓰러졌으면 놓는다
        private bool TryAimPlayer()
        {
            IEnemyTarget player = navigation.PlayerTarget;
            bool attacking = playerTarget != null && ReferenceEquals(playerTarget, player) && IsAttacking;
            if (player != null && player.Damageable.IsAlive && IsTouching(player, attacking ? LeaveReach : PlayerReach))
            {
                Aim(player.Damageable, null, Cell);
                playerTarget = player;
                return true;
            }
            if (playerTarget != null) Stop();
            return false;
        }

        private bool IsTouching(IEnemyTarget player, float reach)
        {
            if (Mathf.Abs(player.Position.y - transform.position.y) > PlayerHeight) return false;

            // 큰 적은 부딪히는 반지름보다 몸이 커서, 몸의 크기로 잰다
            return GroundDistance(player.Position) - bodyRadius - player.Radius <= reach;
        }

        private void Aim(IDamageable damageable, Structure structure, Vector2Int cell)
        {
            // 새 대상은 닿고 한 번의 공격 간격이 지난 뒤에 처음 공격한다
            if (!ReferenceEquals(target, damageable))
            {
                attackCooldown = Definition.AttackInterval;
                IsAttacking = false;
            }
            target = damageable;
            playerTarget = null;
            targetStructure = structure;
            targetCell = cell;
        }

        private void Stop()
        {
            target = null;
            playerTarget = null;
            targetStructure = null;
            IsAttacking = false;
        }

        // 노리는 설치물이 있으면 그쪽으로, 아니면 기지로 가는 길을 따라 움직인다
        private void Walk(float amount)
        {
            Step(HasStructureTarget ? Level(navigation.Grid.CellToWorld(targetCell)) : marchPoint, amount);
        }

        private void Step(Vector3 destination, float amount)
        {
            Vector3 position = transform.position;
            Vector3 offset = destination - position;
            offset.y = 0f;
            if (offset.sqrMagnitude < 0.0001f) return;

            Vector3 step = Vector3.ClampMagnitude(offset, amount);
            transform.position = navigation.Resolve(position + step, CollisionRadius);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(offset),
                TurnSpeed * Time.deltaTime);
        }

        private void UpdateRemainingDistance()
        {
            remainingDistance = IsFlying
                ? GroundDistance(navigation.Goal)
                : navigation.GetRemainingDistance(transform.position);
        }

        private float GroundDistance(Vector3 point)
        {
            Vector3 offset = point - transform.position;
            offset.y = 0f;
            return offset.magnitude;
        }

        // 높이를 유지한 채 기지 앞까지 곧장 날아간다
        private void Fly(float amount)
        {
            Vector3 over = new Vector3(navigation.Goal.x, transform.position.y, navigation.Goal.z);
            float walk = Mathf.Max(GroundDistance(over) - navigation.GoalRadius - bodyRadius, 0f);
            if (walk > amount)
            {
                transform.position = Vector3.MoveTowards(transform.position, over, amount);
                return;
            }

            transform.position = Vector3.MoveTowards(transform.position, over, walk);
            IsAttacking = true;
            // 도착하고 한 번의 공격 간격이 지난 뒤에 첫 공격을 한다
            attackCooldown = Definition.AttackInterval;
        }

        private void Attack(float deltaTime)
        {
            if (target == null || !target.IsAlive) return;

            if (!IsFlying)
            {
                Face(playerTarget != null ? playerTarget.Position : navigation.Grid.CellToWorld(targetCell));
            }
            attackCooldown -= deltaTime;
            while (attackCooldown <= 0f && target.IsAlive)
            {
                target.TakeDamage(Stats.AttackDamage);
                attackCooldown += Definition.AttackInterval;
            }
        }

        private void OnDied(Health health)
        {
            Finish(EnemyOutcome.Killed);
            Destroy(gameObject);
        }

        private void Face(Vector3 position)
        {
            Vector3 direction = position - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(direction);
        }

        private void Finish(EnemyOutcome outcome)
        {
            if (finished) return;

            finished = true;
            Finished?.Invoke(this, outcome);
        }
    }
}
