using System;
using System.Collections.Generic;
using TowerDefense.Buildings;
using TowerDefense.Economy;
using TowerDefense.Effects;
using TowerDefense.Enemies;
using TowerDefense.Game;
using TowerDefense.Grid;
using TowerDefense.Structures;
using TowerDefense.Upgrades;
using TowerDefense.Waves;
using UnityEngine;

namespace TowerDefense.Placement
{
    /// <summary>
    /// 설치물(타워, 건물)의 설치·제거·수리 규칙. 입력이나 화면 표시는 다루지 않는다.
    /// 설치할 때 비용을 내고, 제거하면 준비 시간에는 전액, 웨이브 진행 중에는 일부를 돌려받으며 잃은 체력만큼 줄어든다.
    /// 부서진 설치물은 돌려받는 것 없이 사라진다.
    /// </summary>
    public class StructureBuilder : MonoBehaviour
    {
        [SerializeField] private BuildGrid grid;
        [SerializeField] private Transform player;
        [SerializeField] private ResourceWallet wallet;
        [SerializeField] private WaveSpawner waveSpawner;
        [SerializeField] private GameSetup setup;
        [SerializeField] private RunModifiers modifiers;
        [SerializeField] private ResearchState research;
        [SerializeField] private StructureRegistry registry;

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

        /// <summary>지금 제거하면 돌려받는 자원.</summary>
        public List<ResourceAmount> GetRefund(Structure structure)
        {
            float rate = waveSpawner.IsWaveRunning ? setup.Map.CombatRefundRate : 1f;
            // 부서지기 직전에 팔아 전부 돌려받지 못하게 남은 체력만큼만 준다
            if (structure.Health != null) rate *= structure.Health.Current / structure.Health.Max;
            var refund = new List<ResourceAmount>();
            foreach (ResourceAmount item in structure.PaidCost)
            {
                // 소수점은 버린다. 0.0001은 실수 계산 오차로 1이 깎이는 것을 막는다
                refund.Add(new ResourceAmount(item.resource, Mathf.FloorToInt(item.amount * rate + 0.0001f)));
            }
            return refund;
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

        /// <summary>그것을 설치할 수 있는 칸인지 확인한다. 비용은 따로 확인한다.</summary>
        public bool CanPlace(StructureDefinition definition, Vector2Int cell)
        {
            if (definition == null || !definition.FitsCell(grid, cell)) return false;

            // 적이나 플레이어가 서 있는 칸에는 설치할 수 없다
            foreach (Enemy enemy in Enemy.Active)
            {
                if (enemy.IsAlive && !enemy.IsFlying && grid.WorldToCell(enemy.transform.position) == cell) return false;
            }
            return player == null || grid.WorldToCell(player.position) != cell;
        }

        public bool TryPlace(StructureDefinition definition, Vector2Int cell)
        {
            if (definition == null || definition.Prefab == null || !IsUnlocked(definition) || IsAtLimit(definition)
                || !CanPlace(definition, cell)) return false;
            List<ResourceAmount> cost = GetCost(definition);
            if (!wallet.TrySpend(cost)) return false;

            Structure structure = Instantiate(definition.Prefab, grid.CellToWorld(cell), Quaternion.identity, transform);
            structure.name = $"{definition.name} {cell}";
            structure.Initialize(definition, cell, modifiers, wallet, cost);
            grid.TryOccupy(cell, structure.gameObject);
            registry.Add(structure);
            structure.Health.Died += _ => Demolish(structure);
            return true;
        }

        public bool TryRemove(Vector2Int cell)
        {
            if (!TryGetStructure(cell, out Structure structure)) return false;

            if (structure.Definition != null) wallet.Add(GetRefund(structure));
            Clear(structure);
            return true;
        }

        private void Demolish(Structure structure)
        {
            // 이미 팔았거나 치운 것은 다시 처리하지 않는다
            if (structure == null || !TryGetStructure(structure.Cell, out Structure placed) || placed != structure) return;

            Clear(structure);
            Destroyed?.Invoke(structure);
        }

        private void Clear(Structure structure)
        {
            grid.Release(structure.Cell);
            registry.Remove(structure);
            // 같은 프레임의 다른 처리에서 쓰이지 않게 먼저 끈다
            structure.gameObject.SetActive(false);
            Destroy(structure.gameObject);
        }

        /// <summary>칸에 설치된 것을 찾는다.</summary>
        public bool TryGetStructure(Vector2Int cell, out Structure structure)
        {
            structure = null;
            return grid.TryGetOccupant(cell, out GameObject occupant) && occupant.TryGetComponent(out structure);
        }
    }
}
