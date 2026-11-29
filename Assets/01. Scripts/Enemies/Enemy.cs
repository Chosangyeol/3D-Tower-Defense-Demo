using System;
using System.Collections.Generic;
using TowerDefense.Buildings;
using TowerDefense.Combat;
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
    /// 기지를 향해 가는 적. 설치물을 돌아서 가고, 바로 옆의 타워와 건물은 멈춰서 부순다.
    /// 벽처럼 길만 막는 것은 길이 완전히 막혔을 때만 부순다. 기지에 닿으면 무너질 때까지 공격한다.
    /// 비행하는 적은 지형과 설치물에 상관없이 기지로 곧장 날아가고, 지형의 감속과 부착물이 통하지 않는다.
    /// 체력은 같은 오브젝트의 Health가 관리하고, 0이 되면 사라진다. 능력은 적 데이터를, 수치는 출발할 때 받은 값을 따른다.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class Enemy : MonoBehaviour
    {
        // 감속이 아무리 강해도 완전히 멈추지는 않는다
        private const float MaxSlowRatio = 0.9f;
        // 부착물의 감속은 옆을 벗어나면 곧 풀린다
        private const float AttachmentSlowSeconds = 0.2f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly Color SlowedColor = new Color(0.55f, 0.85f, 1f);
        private static readonly List<Enemy> active = new List<Enemy>();
        private static readonly Vector2Int[] Neighbours =
            { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

        [SerializeField] private Transform aimPoint;
        [Tooltip("몸의 반지름. 공격 대상과 겹치지 않고 멈추는 위치를 정한다")]
        [SerializeField, Min(0f)] private float bodyRadius = 0.45f;

        private readonly List<EnemyAbilityRuntime> abilities = new List<EnemyAbilityRuntime>();

        private EnemyNavigation navigation;
        private IDamageable goal;
        // 지금 향하는 칸. 칸의 가운데에 닿을 때마다 다음에 할 일을 정한다
        private Vector2Int moveCell;
        private bool moving;
        // 공격하는 설치물과 그 칸. 기지를 공격할 때는 target만 정해진다
        private Structure targetStructure;
        private Vector2Int targetCell;
        private IDamageable target;
        private int gridVersion;
        private float attackCooldown;
        private float speedBonus;
        private float slowRatio;
        private float slowRemaining;
        private float vulnerableRemaining;
        private bool finished;

        /// <summary>씬에 있는 적 목록. 타겟을 고를 때 사용한다.</summary>
        public static IReadOnlyList<Enemy> Active => active;

        public EnemyDefinition Definition { get; private set; }
        public EnemyStats Stats { get; private set; }
        public Health Health { get; private set; }
        public bool IsFlying => Definition != null && Definition.Flying;
        /// <summary>지금 있는 칸.</summary>
        public Vector2Int Cell => navigation.Grid.WorldToCell(transform.position);
        /// <summary>기지까지 남은 거리. 작을수록 앞선 적이다.</summary>
        public float RemainingDistance
        {
            get
            {
                if (navigation == null) return float.MaxValue;
                if (IsFlying) return GroundDistance(navigation.Goal);

                Vector2Int cell = moving ? moveCell : Cell;
                float distance = navigation.Field.GetDistance(cell);
                if (distance < 0f) return float.MaxValue;

                Vector3 offset = navigation.Grid.CellToWorld(cell) - transform.position;
                offset.y = 0f;
                return distance * navigation.Grid.CellSize + offset.magnitude;
            }
        }
        /// <summary>공격 중인 설치물. 기지를 공격하거나 이동 중이면 null.</summary>
        public Structure TargetStructure => targetStructure;
        /// <summary>대상에 닿아서 공격하는 중인지 여부.</summary>
        public bool IsAttacking { get; private set; }
        /// <summary>기지에 닿아서 공격하는 중인지 여부.</summary>
        public bool IsAttackingBase => IsAttacking && target == goal;
        public bool IsAlive => navigation != null && !finished && Health.IsAlive;
        public bool IsSlowed => slowRemaining > 0f;
        /// <summary>능력의 속도 변화와 감속을 반영한 이동 속도.</summary>
        public float MoveSpeed =>
            Stats.MoveSpeed * Mathf.Max(1f + speedBonus, 0f) * (IsSlowed ? 1f - slowRatio : 1f);
        public float BodyRadius => bodyRadius;
        /// <summary>투사체가 향하는 위치.</summary>
        public Vector3 AimPosition => aimPoint != null ? aimPoint.position : transform.position;

        /// <summary>적이 사라질 때 한 번 호출된다.</summary>
        public event Action<Enemy, EnemyOutcome> Finished;
        /// <summary>능력이 부하를 부를 때 호출된다. (부른 적, 부하의 데이터, 수)</summary>
        public event Action<Enemy, EnemyDefinition, int> SummonRequested;

        /// <param name="stats">웨이브 배율과 효과를 적용한 수치</param>
        /// <param name="goalTarget">도착해서 공격할 대상 (기지)</param>
        /// <param name="position">출발하는 위치. 빈 칸이어야 한다</param>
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
            moving = false;
            Stop();
            gridVersion = navigation.Grid.Version;
            if (definition.Flying) Aim(goal, null, navigation.BaseCell);
            else Decide();

            abilities.Clear();
            foreach (EnemyAbility ability in definition.Abilities)
            {
                if (ability != null) abilities.Add(ability.CreateRuntime(this));
            }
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
                if (!IsSlowed) Tint(true);
                slowRatio = ratio;
                slowRemaining = seconds;
            }
            else if (Mathf.Approximately(ratio, slowRatio))
            {
                slowRemaining = Mathf.Max(slowRemaining, seconds);
            }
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

        public void RequestSummon(EnemyDefinition summoned, int count)
        {
            if (IsAlive && summoned != null && count > 0) SummonRequested?.Invoke(this, summoned, count);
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

            UpdateAbilities(Time.deltaTime);
            UpdateSlow(Time.deltaTime);
            UpdateVulnerability(Time.deltaTime);
            if (IsFlying)
            {
                if (IsAttacking) Attack(Time.deltaTime);
                else Fly(MoveSpeed * Time.deltaTime);
                return;
            }
            UpdateAttachments(Time.deltaTime);
            if (!IsAlive) return;

            if (gridVersion != navigation.Grid.Version) Reconsider();
            if (IsAttacking) Attack(Time.deltaTime);
            else Advance(MoveSpeed * navigation.Terrain.GetSpeed(Cell) * Time.deltaTime);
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
            if (!IsSlowed) Tint(false);
        }

        private void UpdateVulnerability(float deltaTime)
        {
            if (vulnerableRemaining <= 0f) return;

            vulnerableRemaining -= deltaTime;
            if (vulnerableRemaining <= 0f) Health.SetDamageBonus(0f);
        }

        // 상하좌우 옆의 건물에 붙은 부착물이 작용한다. 여럿이면 피해와 감속 각각 가장 강한 것을 따른다
        private void UpdateAttachments(float deltaTime)
        {
            if (deltaTime <= 0f) return;

            float damage = 0f;
            float slow = 0f;
            Vector2Int cell = Cell;
            foreach (Vector2Int direction in Neighbours)
            {
                if (!(navigation.GetStructure(cell + direction) is Building building)
                    || building.Attachment == null) continue;

                damage = Mathf.Max(damage, building.Attachment.DamagePerSecond);
                slow = Mathf.Max(slow, building.Attachment.SlowRatio);
            }
            if (slow > 0f) ApplySlow(slow, AttachmentSlowSeconds);
            if (damage > 0f) Health.TakeDamage(damage * deltaTime);
        }

        // 감속된 적은 파랗게 보여준다. 머티리얼 에셋은 바꾸지 않는다
        private void Tint(bool slowed)
        {
            MaterialPropertyBlock block = null;
            if (slowed)
            {
                block = new MaterialPropertyBlock();
                block.SetColor(BaseColorId, SlowedColor);
            }
            foreach (Renderer part in GetComponentsInChildren<Renderer>())
            {
                part.SetPropertyBlock(block);
            }
        }

        // 설치물이 바뀌었을 때, 하던 일을 계속할 수 있는지 확인한다
        private void Reconsider()
        {
            gridVersion = navigation.Grid.Version;
            if (HasStructureTarget)
            {
                // 대상이 사라졌거나, 길을 막던 것을 돌아갈 수 있게 되면 다시 정한다
                bool detour = !IsTargetGone && targetStructure.Definition.IsBarrier && !IsOnTheWay(targetCell);
                if (!IsTargetGone && !detour) return;

                Stop();
                Decide();
            }
            else if (moving)
            {
                // 가려던 칸에 설치되면 지금 칸으로 돌아가서 다시 정한다
                if (navigation.GetStructure(moveCell) != null || navigation.Grid.IsImpassable(moveCell))
                {
                    moveCell = Cell;
                }
            }
            else if (target == null)
            {
                Decide();
            }
        }

        // 팔리거나 부서진 설치물은 Unity에서 null과 같아지므로, 참조가 남아 있는지로 공격하던 것을 구분한다
        private bool HasStructureTarget => !ReferenceEquals(targetStructure, null);
        private bool IsTargetGone =>
            HasStructureTarget && (targetStructure == null || navigation.GetStructure(targetCell) != targetStructure);

        private bool IsOnTheWay(Vector2Int cell)
        {
            return navigation.Field.TryGetNext(Cell, out Vector2Int next) && next == cell;
        }

        // 지금 칸에서 할 일을 정한다
        private void Decide()
        {
            Vector2Int cell = Cell;
            if (IsNeighbour(cell, navigation.BaseCell))
            {
                Aim(goal, null, navigation.BaseCell);
                return;
            }

            if (TryFindTarget(cell, out Structure found, out Vector2Int foundCell))
            {
                Aim(found.Health, found, foundCell);
                return;
            }

            if (!navigation.Field.TryGetNext(cell, out Vector2Int next))
            {
                moving = false;
                return;
            }

            // 칸의 가운데에서 벗어나 있으면, 모서리를 파고들지 않게 가운데로 돌아간 뒤에 움직인다
            if (!IsStraight(cell, next))
            {
                MoveTo(cell);
                return;
            }

            Structure blocking = navigation.GetStructure(next);
            if (blocking != null) Aim(blocking.Health, blocking, next);
            else MoveTo(next);
        }

        // 바로 옆(상하좌우)에 있는, 보이면 부수는 설치물. 가는 방향의 것을 먼저 고른다
        private bool TryFindTarget(Vector2Int cell, out Structure result, out Vector2Int resultCell)
        {
            if (navigation.Field.TryGetNext(cell, out Vector2Int next) && IsSight(next, out result))
            {
                resultCell = next;
                return true;
            }

            foreach (Vector2Int direction in Neighbours)
            {
                resultCell = cell + direction;
                if (IsSight(resultCell, out result)) return true;
            }
            result = null;
            resultCell = default;
            return false;
        }

        private bool IsSight(Vector2Int cell, out Structure structure)
        {
            structure = navigation.GetStructure(cell);
            return structure != null && !structure.Definition.IsBarrier;
        }

        private static bool IsNeighbour(Vector2Int a, Vector2Int b)
        {
            return Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y) == 1;
        }

        private bool IsStraight(Vector2Int cell, Vector2Int next)
        {
            Vector3 offset = transform.position - navigation.Grid.CellToWorld(cell);
            float side = cell.x == next.x ? offset.x : offset.z;
            return Mathf.Abs(side) < 0.01f;
        }

        private void MoveTo(Vector2Int cell)
        {
            moveCell = cell;
            moving = true;
            Face(navigation.Grid.CellToWorld(cell));
        }

        private void Aim(IDamageable damageable, Structure structure, Vector2Int cell)
        {
            target = damageable;
            targetStructure = structure;
            targetCell = cell;
            moving = false;
            Face(navigation.Grid.CellToWorld(cell));
        }

        private void Stop()
        {
            target = null;
            targetStructure = null;
            IsAttacking = false;
        }

        // 공격 대상 앞까지, 또는 다음 칸으로 움직인다. 남은 이동량은 이어서 쓴다
        private void Advance(float amount)
        {
            // 한 프레임에 지나는 칸이 많아도 끝나도록 횟수를 정한다
            for (int i = 0; i < 16 && amount > 0f && !IsAttacking; i++)
            {
                if (target != null)
                {
                    amount = Approach(amount);
                    continue;
                }
                if (!moving) return;

                Vector3 destination = navigation.Grid.CellToWorld(moveCell);
                float distance = Vector3.Distance(transform.position, destination);
                if (distance > amount)
                {
                    transform.position = Vector3.MoveTowards(transform.position, destination, amount);
                    return;
                }

                transform.position = destination;
                amount -= distance;
                moving = false;
                Decide();
            }
        }

        private float Approach(float amount)
        {
            Vector3 center = navigation.Grid.CellToWorld(targetCell);
            float radius = targetStructure != null ? navigation.Grid.CellSize * 0.5f : navigation.GoalRadius;
            float distance = Vector3.Distance(transform.position, center);
            float walk = Mathf.Max(distance - radius - bodyRadius, 0f);
            if (walk > amount)
            {
                transform.position = Vector3.MoveTowards(transform.position, center, amount);
                return 0f;
            }

            transform.position = Vector3.MoveTowards(transform.position, center, walk);
            IsAttacking = true;
            // 도착하고 한 번의 공격 간격이 지난 뒤에 첫 공격을 한다
            attackCooldown = Definition.AttackInterval;
            return 0f;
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
            if (IsTargetGone)
            {
                Stop();
                Decide();
                return;
            }
            if (target == null || !target.IsAlive) return;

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
