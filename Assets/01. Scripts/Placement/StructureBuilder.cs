using System;
using System.Collections.Generic;
using TowerDefense.Buildings;
using TowerDefense.Economy;
using TowerDefense.Effects;
using TowerDefense.Enemies;
using TowerDefense.Game;
using TowerDefense.Grid;
using TowerDefense.Player;
using TowerDefense.Saving;
using TowerDefense.Structures;
using TowerDefense.Upgrades;
using TowerDefense.Vision;
using UnityEngine;

namespace TowerDefense.Placement
{
    /// <summary>
    /// 설치물(타워, 건물)의 설치·제거·수리 규칙. 입력이나 화면 표시는 다루지 않는다.
    /// 설치할 때 비용을 내고, 제거하면 설치한 직후에는 전액, 그 뒤에는 일부를 돌려받으며 잃은 체력만큼 줄어든다.
    /// 부서진 설치물은 돌려받는 것 없이 사라진다.
    /// 타워는 벽 위에도 올린다. 적은 벽만 공격하고, 벽을 팔거나 벽이 부서지면 위의 타워도 함께 사라진다.
    /// </summary>
    public class StructureBuilder : MonoBehaviour
    {
        [SerializeField] private BuildGrid grid;
        [SerializeField] private Transform player;
        [SerializeField] private ResourceWallet wallet;
        [SerializeField] private GameSetup setup;
        [SerializeField] private RunModifiers modifiers;
        [SerializeField] private ResearchState research;
        [SerializeField] private StructureRegistry registry;
        [Tooltip("지금 시야 안에만 설치할 수 있다")]
        [SerializeField] private FogOfWar fog;

        /// <summary>설치물이 부서져 사라질 때 호출된다.</summary>
        public event Action<Structure> Destroyed;

        /// <summary>지금 설치하면 적용될 범위 반경. 범위가 없으면 0.</summary>
        public float GetRange(StructureDefinition definition)
        {
            return definition.GetRange(modifiers);
        }

        /// <summary>지금 설치할 때 내야 하는 비용.</summary>
        public List<ResourceAmount> GetCost(StructureDefinition definition)
        {
            return definition.GetCost(modifiers);
        }

        /// <summary>연구로 해금해야 하는데 아직 하지 않았으면 false.</summary>
        public bool IsUnlocked(StructureDefinition definition)
        {
            return research.IsUnlocked(definition);
        }

        /// <summary>동시에 설치할 수 있는 수를 모두 설치했는지 여부.</summary>
        public bool IsAtLimit(StructureDefinition definition)
        {
            return definition.MaxCount > 0 && registry.Count(definition) >= definition.MaxCount;
        }

        /// <summary>다음 레벨이 있고 연구로 해금했는지 확인한다. 비용은 따로 확인한다.</summary>
        public bool CanRaiseLevel(Building building)
        {
            return building != null && !building.IsMaxLevel
                   && research.IsLevelUnlocked(building.Definition, building.Level + 1);
        }

        public bool CanAffordLevelUp(Building building)
        {
            return building != null && !building.IsMaxLevel
                   && wallet.CanAfford(building.Definition.GetLevelUpCost(building.Level + 1));
        }

        /// <summary>비용을 내고 건물을 다음 레벨로 올린다.</summary>
        public bool TryLevelUp(Building building)
        {
            if (!CanRaiseLevel(building)) return false;

            IReadOnlyList<ResourceAmount> cost = building.Definition.GetLevelUpCost(building.Level + 1);
            if (!wallet.TrySpend(cost)) return false;

            building.AddPaidCost(cost);
            building.RaiseLevel();
            // 체력이 달라지면 막힌 길에서 부수는 곳이 바뀔 수 있다
            grid.MarkChanged();
            return true;
        }

        /// <summary>그 건물에 붙일 수 있는 부착물이고, 연구로 해금했으며, 아직 아무것도 붙이지 않았는지 확인한다.</summary>
        public bool CanAttach(Building building, AttachmentDefinition attachment)
        {
            if (building == null || attachment == null || building.Attachment != null) return false;

            foreach (AttachmentDefinition allowed in building.Definition.Attachments)
            {
                if (allowed == attachment) return research.IsUnlocked(attachment);
            }
            return false;
        }

        public bool CanAffordAttachment(AttachmentDefinition attachment)
        {
            return attachment != null && wallet.CanAfford(attachment.Cost);
        }

        /// <summary>비용을 내고 부착물을 붙인다.</summary>
        public bool TryAttach(Building building, AttachmentDefinition attachment)
        {
            if (!CanAttach(building, attachment) || !wallet.TrySpend(attachment.Cost)) return false;

            building.AddPaidCost(attachment.Cost);
            building.Attach(attachment);
            return true;
        }

        public bool CanAfford(StructureDefinition definition)
        {
            return definition != null && wallet.CanAfford(GetCost(definition));
        }

        /// <summary>지금 제거하면 돌려받는 자원. 위에 올린 것이 있으면 함께 제거하므로 합친다.</summary>
        public List<ResourceAmount> GetRefund(Structure structure)
        {
            // 부서지기 직전에 팔아 전부 돌려받지 못하게 남은 체력만큼만 준다
            float own = GetRefundRate(structure) * GetHealthRatio(structure);
            var refund = new List<ResourceAmount>();
            // 올라간 것은 받치는 것이 부서지면 함께 사라지므로, 받치는 것의 체력도 곱한다
            AddRefund(refund, structure, structure.Support != null ? own * GetHealthRatio(structure.Support) : own);
            if (structure.Rider != null)
            {
                AddRefund(refund, structure.Rider,
                    GetRefundRate(structure.Rider) * GetHealthRatio(structure.Rider) * GetHealthRatio(structure));
            }
            return refund;
        }

        // 설치한 직후에는 잘못 놓은 것을 고칠 수 있게 전부 돌려준다. 일시정지한 동안은 시간이 흐르지 않는다
        private float GetRefundRate(Structure structure)
        {
            return Time.time - structure.PlacedTime <= setup.Map.FullRefundSeconds ? 1f : setup.Map.RefundRate;
        }

        private static float GetHealthRatio(Structure structure)
        {
            return structure.Health != null ? structure.Health.Current / structure.Health.Max : 1f;
        }

        private static void AddRefund(List<ResourceAmount> total, Structure structure, float rate)
        {
            foreach (ResourceAmount item in structure.PaidCost)
            {
                // 소수점은 버린다. 0.0001은 실수 계산 오차로 1이 깎이는 것을 막는다
                int amount = Mathf.FloorToInt(item.amount * rate + 0.0001f);
                int index = total.FindIndex(entry => entry.resource == item.resource);
                if (index < 0) total.Add(new ResourceAmount(item.resource, amount));
                else total[index] = new ResourceAmount(item.resource, total[index].amount + amount);
            }
        }

        /// <summary>끝까지 수리하는 비용. 온전하면 비어 있다.</summary>
        public List<ResourceAmount> GetRepairCost(Structure structure)
        {
            var cost = new List<ResourceAmount>();
            if (structure == null || !structure.IsDamaged) return cost;

            float lost = 1f - structure.Health.Current / structure.Health.Max;
            foreach (ResourceAmount item in structure.PaidCost)
            {
                // 조금만 다쳐도 공짜가 되지 않게 올린다
                int amount = Mathf.CeilToInt(item.amount * lost * setup.Map.RepairCostRate - 0.0001f);
                if (amount > 0) cost.Add(new ResourceAmount(item.resource, amount));
            }
            return cost;
        }

        public bool CanAffordRepair(Structure structure)
        {
            return wallet.CanAfford(GetRepairCost(structure));
        }

        /// <summary>비용을 내고 체력을 가득 채운다.</summary>
        public bool TryRepair(Structure structure)
        {
            if (structure == null || !structure.IsDamaged || !structure.Health.IsAlive
                || !wallet.TrySpend(GetRepairCost(structure))) return false;

            structure.Health.Heal(structure.Health.Max);
            grid.MarkChanged();
            return true;
        }

        /// <summary>
        /// 그 칸에 놓으면 이미 있는 설치물(벽) 위에 올라가는지 확인하고, 받쳐 줄 설치물을 찾는다.
        /// 올릴 수 있는 것이어야 하고 위가 비어 있어야 한다.
        /// </summary>
        public bool TryGetSupport(StructureDefinition definition, Vector2Int cell, out Structure support)
        {
            support = null;
            if (definition == null || !definition.Mountable || !TryGetStructure(cell, out Structure ground)
                || ground.Definition.MountHeight <= 0f || ground.Rider != null) return false;

            support = ground;
            return true;
        }

        /// <summary>그 칸에 놓을 때의 위치. 벽 위에 올라가면 그 높이만큼 위다.</summary>
        public Vector3 GetPlacePosition(StructureDefinition definition, Vector2Int cell)
        {
            Vector3 position = grid.CellToWorld(cell);
            if (TryGetSupport(definition, cell, out Structure support))
            {
                position += Vector3.up * support.Definition.MountHeight;
            }
            return position;
        }

        /// <summary>그것을 설치할 수 있는 칸인지 확인한다. 지금 시야 안이어야 한다. 비용은 따로 확인한다.</summary>
        public bool CanPlace(StructureDefinition definition, Vector2Int cell)
        {
            if (definition == null || !fog.IsVisible(cell)
                || (!TryGetSupport(definition, cell, out _) && !definition.FitsCell(grid, cell))) return false;

            // 지상의 적의 몸이 걸치거나 플레이어가 서 있는 칸에는 설치할 수 없다. 쓰러진 몸은 막지 않는다
            foreach (Enemy enemy in Enemy.Active)
            {
                // 칸에 맞닿아 서 있는 것은 걸친 것으로 보지 않는다
                if (enemy.IsAlive && !enemy.IsFlying
                    && grid.DistanceToCell(cell, enemy.transform.position) < enemy.CollisionRadius - 0.05f) return false;
            }
            if (player == null || grid.WorldToCell(player.position) != cell) return true;

            return player.TryGetComponent(out PlayerLife life) && life.IsDead;
        }

        public bool TryPlace(StructureDefinition definition, Vector2Int cell)
        {
            if (definition == null || definition.Prefab == null || !IsUnlocked(definition) || IsAtLimit(definition)
                || !CanPlace(definition, cell)) return false;
            List<ResourceAmount> cost = GetCost(definition);
            if (!wallet.TrySpend(cost)) return false;

            Build(definition, cell, cost);
            return true;
        }

        /// <summary>설치한 것을 놓은 순서대로 적는다. 순서는 일손과 노드를 나누는 데 쓰인다.</summary>
        public void Capture(List<StructureState> states)
        {
            foreach (Structure structure in registry.Placed)
            {
                var state = new StructureState();
                structure.Capture(state);
                states.Add(state);
            }
        }

        /// <summary>
        /// 저장한 설치물을 그 순서대로 다시 놓는다. 비용, 해금, 시야, 적과의 겹침은 확인하지 않는다.
        /// </summary>
        public void Restore(IReadOnlyList<StructureState> states, DataCatalog catalog)
        {
            foreach (StructureState state in states)
            {
                StructureDefinition definition = catalog.Find<StructureDefinition>(state.definition);
                if (definition == null || definition.Prefab == null
                    || (!TryGetSupport(definition, state.cell, out _) && !definition.FitsCell(grid, state.cell)))
                {
                    Debug.LogError($"저장한 설치물을 놓을 수 없습니다: {state.definition} {state.cell}", this);
                    continue;
                }
                Build(definition, state.cell, catalog.ToAmounts(state.paid)).Restore(state, catalog);
            }
            // 레벨에 따라 달라지는 마력과 범위를 다시 계산하게 한다
            grid.MarkChanged();
        }

        private Structure Build(StructureDefinition definition, Vector2Int cell, List<ResourceAmount> cost)
        {
            bool mounted = TryGetSupport(definition, cell, out Structure support);
            Structure structure = Instantiate(definition.Prefab, GetPlacePosition(definition, cell),
                Quaternion.identity, transform);
            structure.name = $"{definition.name} {cell}";
            structure.Initialize(definition, cell, modifiers, wallet, cost);
            if (mounted)
            {
                // 칸은 받치는 것이 이미 차지하고 있다. 바닥 표시를 다시 그리도록 알린다
                support.Carry(structure);
                grid.MarkChanged();
            }
            else
            {
                grid.TryOccupy(cell, structure.gameObject);
            }
            registry.Add(structure);
            structure.Health.Died += _ => Demolish(structure);
            return structure;
        }

        /// <summary>제거하고 환급한다. 위에 올린 것이 있으면 함께 제거한다.</summary>
        public bool TryRemove(Structure structure)
        {
            if (!IsPlaced(structure)) return false;

            if (structure.Definition != null) wallet.Refund(GetRefund(structure));
            Clear(structure);
            return true;
        }

        private void Demolish(Structure structure)
        {
            // 이미 팔았거나 치운 것은 다시 처리하지 않는다
            if (!IsPlaced(structure)) return;

            Structure rider = structure.Rider;
            Clear(structure);
            Destroyed?.Invoke(structure);
            if (!ReferenceEquals(rider, null)) Destroyed?.Invoke(rider);
        }

        private bool IsPlaced(Structure structure)
        {
            return structure != null && TryGetStructure(structure.Cell, out Structure ground)
                   && (ground == structure || ground.Rider == structure);
        }

        private void Clear(Structure structure)
        {
            if (structure.Rider != null) Clear(structure.Rider);

            if (structure.Support != null)
            {
                structure.Dismount();
                grid.MarkChanged();
            }
            else
            {
                grid.Release(structure.Cell);
            }
            registry.Remove(structure);
            // 같은 프레임의 다른 처리에서 쓰이지 않게 먼저 끈다
            structure.gameObject.SetActive(false);
            Destroy(structure.gameObject);
        }

        /// <summary>칸을 차지한 설치물을 찾는다. 벽 위에 타워가 있으면 벽이다.</summary>
        public bool TryGetStructure(Vector2Int cell, out Structure structure)
        {
            structure = null;
            return grid.TryGetOccupant(cell, out GameObject occupant) && occupant.TryGetComponent(out structure);
        }

        /// <summary>칸에서 가장 위에 있는 설치물을 찾는다. 벽 위에 타워가 있으면 타워다.</summary>
        public bool TryGetTopStructure(Vector2Int cell, out Structure structure)
        {
            if (!TryGetStructure(cell, out structure)) return false;

            if (structure.Rider != null) structure = structure.Rider;
            return true;
        }

        /// <summary>
        /// 시선이 바닥보다 높은 곳의 설치물을 가리키는지 확인하고 그 칸을 찾는다.
        /// 올라간 타워의 몸이나, 타워를 올릴 수 있는 설치물의 윗면이 해당한다.
        /// </summary>
        public bool TryGetElevatedCell(Ray ray, out Vector2Int cell)
        {
            cell = default;
            float nearest = float.MaxValue;
            foreach (RaycastHit hit in Physics.RaycastAll(ray))
            {
                Structure rider = hit.collider.GetComponentInParent<Structure>();
                if (rider == null || rider.Support == null || hit.distance >= nearest) continue;

                nearest = hit.distance;
                cell = rider.Cell;
            }
            if (nearest < float.MaxValue) return true;

            foreach (Structure structure in registry.Placed)
            {
                float height = structure.Definition.MountHeight;
                if (height <= 0f) continue;

                var top = new Plane(Vector3.up, structure.transform.position + Vector3.up * height);
                if (!top.Raycast(ray, out float distance)
                    || grid.WorldToCell(ray.GetPoint(distance)) != structure.Cell) continue;

                cell = structure.Cell;
                return true;
            }
            return false;
        }
    }
}
