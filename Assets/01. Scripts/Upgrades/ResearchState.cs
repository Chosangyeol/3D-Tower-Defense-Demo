using System;
using System.Collections.Generic;
using TowerDefense.Buildings;
using TowerDefense.Economy;
using TowerDefense.Effects;
using TowerDefense.Magic;
using TowerDefense.Game;
using TowerDefense.Structures;
using UnityEngine;

namespace TowerDefense.Upgrades
{
    /// <summary>연구 하나를 지금 진행할 수 있는지, 없다면 이유. 비용은 따로 확인한다.</summary>
    public enum ResearchStatus
    {
        Available,
        Completed,
        TowerLocked,        // 갈래의 타워가 아직 해금되지 않음
        OtherChosen,        // 택 1에서 다른 항목을 골랐음
        LabRequired,        // 연구소가 없거나 레벨이 모자람
        MissingPrerequisite
    }

    /// <summary>
    /// 이번 판에서 완료한 연구와 그에 따라 해금된 설치물. 완료하면 효과를 RunModifiers에 더해
    /// 설치된 타워와 새 타워에 함께 적용한다.
    /// 맵에 연구소가 정해져 있으면 연구소를 지어야 연구할 수 있고, 항목마다 필요한 연구소 레벨이 있다.
    /// </summary>
    public class ResearchState : MonoBehaviour
    {
        [SerializeField] private GameSetup setup;
        [SerializeField] private ResourceWallet wallet;
        [SerializeField] private RunModifiers modifiers;
        [SerializeField] private StructureRegistry registry;

        private readonly List<UpgradeDefinition> completed = new List<UpgradeDefinition>();

        /// <summary>연구를 완료할 때 호출된다.</summary>
        public event Action<UpgradeDefinition> Completed;

        /// <summary>완료한 연구. 완료한 순서다.</summary>
        public IReadOnlyList<UpgradeDefinition> Done => completed;

        /// <summary>이번 맵의 연구 목록.</summary>
        public IReadOnlyList<UpgradeDefinition> All => setup.Map.Upgrades;

        /// <summary>연구를 할 수 있게 해 주는 건물. 없으면 건물 없이 연구한다.</summary>
        public BuildingDefinition Lab => setup.Map.ResearchBuilding;
        /// <summary>지은 연구소의 레벨. 연구소가 없으면 0.</summary>
        public int LabLevel => Lab != null ? registry.GetLevel(Lab) : int.MaxValue;
        /// <summary>연구 화면을 열고 연구할 수 있는지 여부.</summary>
        public bool HasLab => LabLevel > 0;

        /// <summary>건물을 그 레벨로 올릴 수 있는지 여부. 해금 연구가 없는 레벨은 처음부터 열려 있다.</summary>
        public bool IsLevelUnlocked(BuildingDefinition building, int level)
        {
            foreach (UpgradeDefinition upgrade in completed)
            {
                if (upgrade.UnlocksLevel(building, level)) return true;
            }
            foreach (UpgradeDefinition upgrade in All)
            {
                if (upgrade != null && upgrade.UnlocksLevel(building, level)) return false;
            }
            return true;
        }

        /// <summary>건물에 붙일 수 있는지 여부. 해금 연구가 없는 부착물은 처음부터 열려 있다.</summary>
        public bool IsUnlocked(AttachmentDefinition attachment)
        {
            if (attachment == null) return false;

            foreach (UpgradeDefinition upgrade in completed)
            {
                if (upgrade.Unlocks(attachment)) return true;
            }
            foreach (UpgradeDefinition upgrade in All)
            {
                if (upgrade != null && upgrade.Unlocks(attachment)) return false;
            }
            return true;
        }

        /// <summary>플레이어 스킬을 쓸 수 있는지 여부. 해금 연구가 없는 스킬은 처음부터 열려 있다.</summary>
        public bool IsUnlocked(SkillDefinition skill)
        {
            if (skill == null) return false;

            foreach (UpgradeDefinition upgrade in completed)
            {
                if (upgrade.Unlocks(skill)) return true;
            }
            foreach (UpgradeDefinition upgrade in All)
            {
                if (upgrade != null && upgrade.Unlocks(skill)) return false;
            }
            return true;
        }

        public bool IsCompleted(UpgradeDefinition upgrade)
        {
            return completed.Contains(upgrade);
        }

        /// <summary>설치할 수 있는지 여부. 해금 연구가 없는 설치물은 처음부터 열려 있다.</summary>
        public bool IsUnlocked(StructureDefinition structure)
        {
            if (structure == null) return false;

            foreach (UpgradeDefinition upgrade in completed)
            {
                if (upgrade.Unlocks(structure)) return true;
            }
            foreach (UpgradeDefinition upgrade in All)
            {
                if (upgrade != null && upgrade.Unlocks(structure)) return false;
            }
            return true;
        }

        /// <summary>지금 이 연구를 할 수 있는지, 없다면 이유.</summary>
        public ResearchStatus GetStatus(UpgradeDefinition upgrade)
        {
            return GetStatus(upgrade, true);
        }

        private ResearchStatus GetStatus(UpgradeDefinition upgrade, bool needsLab)
        {
            if (IsCompleted(upgrade)) return ResearchStatus.Completed;
            if (upgrade.Target != null && !IsUnlocked(upgrade.Target)) return ResearchStatus.TowerLocked;

            foreach (UpgradeDefinition done in completed)
            {
                if (upgrade.ConflictsWith(done)) return ResearchStatus.OtherChosen;
            }
            if (needsLab && LabLevel < upgrade.LabLevel) return ResearchStatus.LabRequired;
            foreach (UpgradeDefinition required in upgrade.Prerequisites)
            {
                if (required != null && !IsCompleted(required)) return ResearchStatus.MissingPrerequisite;
            }
            return ResearchStatus.Available;
        }

        /// <summary>연구소와 관계없이 완료 처리할 수 있는지 확인한다.</summary>
        public bool CanComplete(UpgradeDefinition upgrade)
        {
            return upgrade != null && GetStatus(upgrade, false) == ResearchStatus.Available;
        }

        /// <summary>비용을 내고 연구한다.</summary>
        public bool TryResearch(UpgradeDefinition upgrade)
        {
            if (upgrade == null || GetStatus(upgrade) != ResearchStatus.Available || !wallet.TrySpend(upgrade.Cost))
            {
                return false;
            }

            return TryComplete(upgrade);
        }

        /// <summary>비용과 연구소 없이 완료 처리한다. 보상으로 주는 연구 등에 사용한다.</summary>
        public bool TryComplete(UpgradeDefinition upgrade)
        {
            if (!CanComplete(upgrade)) return false;

            completed.Add(upgrade);
            modifiers.Apply(upgrade.Effects, upgrade.Target);
            Completed?.Invoke(upgrade);
            return true;
        }

        /// <summary>저장한 연구를 완료한 순서대로 다시 적용한다. 비용과 선행은 확인하지 않는다.</summary>
        public void Restore(IEnumerable<UpgradeDefinition> upgrades)
        {
            foreach (UpgradeDefinition upgrade in upgrades)
            {
                if (upgrade == null || completed.Contains(upgrade)) continue;

                completed.Add(upgrade);
                modifiers.Apply(upgrade.Effects, upgrade.Target);
            }
        }

        // 데이터를 고치다 생긴 문제는 판을 시작할 때 알려준다
        private void Awake()
        {
            foreach (string problem in ResearchProblems.Find(All, Lab))
            {
                Debug.LogWarning($"[연구 데이터] {problem}", setup.Map);
            }
        }
    }
}
