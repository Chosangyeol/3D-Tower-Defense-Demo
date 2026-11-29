using System;
using System.Collections.Generic;
using TowerDefense.Buildings;
using TowerDefense.Data;
using TowerDefense.Economy;
using TowerDefense.Effects;
using TowerDefense.Magic;
using TowerDefense.Structures;
using TowerDefense.Towers;
using UnityEngine;
using UnityEngine.Serialization;

namespace TowerDefense.Upgrades
{
    /// <summary>연구로 해금하는 건물 레벨.</summary>
    [Serializable]
    public struct BuildingLevelUnlock
    {
        public BuildingDefinition building;
        [Min(2)] public int level;
    }

    /// <summary>
    /// 연구 트리의 항목 하나. 자원을 써서 완료하면 효과가 적용되고, 이 항목을 선행으로 둔 연구가 열린다.
    /// 갈래에 타워가 있으면 타워 효과는 그 타워에만, 없으면 모든 타워에 적용된다.
    /// 맵 데이터의 연구 목록에 넣어야 연구 화면에 나온다.
    /// </summary>
    [GameDataCategory("연구", "Upgrades", 60)]
    [CreateAssetMenu(menuName = "Tower Defense/Upgrade Definition", fileName = "Upgrade")]
    public class UpgradeDefinition : GameData
    {
        [Tooltip("비우면 효과와 해금 내용으로 자동으로 만든다")]
        [SerializeField, TextArea] private string description;
        [Tooltip("연구 화면에서 놓일 갈래")]
        [SerializeField] private ResearchBranchDefinition branch;
        [SerializeField] private ResourceAmount[] cost = new ResourceAmount[0];
        [Tooltip("먼저 완료해야 하는 연구 (모두 필요)")]
        [SerializeField] private UpgradeDefinition[] prerequisites = new UpgradeDefinition[0];
        [Tooltip("같은 갈래에서 이 이름이 같은 연구는 하나만 완료할 수 있다 (택 1). 비우면 일반 연구")]
        [SerializeField] private string choiceGroup;
        [SerializeField] private GameEffect[] effects = new GameEffect[0];
        [Tooltip("완료하면 설치할 수 있게 되는 타워·건물. 타워는 전용 연구도 열린다. 어느 연구든 여기에 적힌 것은 처음에 잠겨 있다")]
        [FormerlySerializedAs("unlockTowers")]
        [SerializeField] private StructureDefinition[] unlockStructures = new StructureDefinition[0];
        [Tooltip("완료하면 레벨업할 수 있게 되는 건물 레벨. 어느 연구든 여기에 적힌 레벨은 처음에 잠겨 있다")]
        [SerializeField] private BuildingLevelUnlock[] unlockLevels = new BuildingLevelUnlock[0];
        [Tooltip("완료하면 건물에 붙일 수 있게 되는 부착물. 어느 연구든 여기에 적힌 부착물은 처음에 잠겨 있다")]
        [SerializeField] private AttachmentDefinition[] unlockAttachments = new AttachmentDefinition[0];
        [Tooltip("완료하면 쓸 수 있게 되는 플레이어 스킬. 어느 연구든 여기에 적힌 스킬은 처음에 잠겨 있다")]
        [SerializeField] private SkillDefinition[] unlockSkills = new SkillDefinition[0];
        [Tooltip("이 연구를 하는 데 필요한 연구소 레벨")]
        [SerializeField, Min(1)] private int labLevel = 1;

        public string Description => string.IsNullOrWhiteSpace(description) ? DescribeContents() : description;
        public ResearchBranchDefinition Branch => branch;
        /// <summary>효과가 적용될 타워. 모든 타워이거나 타워 연구가 아니면 null.</summary>
        public TowerDefinition Target => branch != null ? branch.Tower : null;
        public IReadOnlyList<ResourceAmount> Cost => cost;
        public IReadOnlyList<UpgradeDefinition> Prerequisites => prerequisites;
        public string ChoiceGroup => choiceGroup;
        public IReadOnlyList<GameEffect> Effects => effects;
        public IReadOnlyList<StructureDefinition> UnlockStructures => unlockStructures;
        public IReadOnlyList<BuildingLevelUnlock> UnlockLevels => unlockLevels;
        public int LabLevel => labLevel;

        public bool Unlocks(SkillDefinition skill)
        {
            foreach (SkillDefinition unlocked in unlockSkills)
            {
                if (unlocked != null && unlocked == skill) return true;
            }
            return false;
        }

        public bool Unlocks(AttachmentDefinition attachment)
        {
            foreach (AttachmentDefinition unlocked in unlockAttachments)
            {
                if (unlocked != null && unlocked == attachment) return true;
            }
            return false;
        }

        public bool UnlocksLevel(BuildingDefinition building, int level)
        {
            foreach (BuildingLevelUnlock unlocked in unlockLevels)
            {
                if (unlocked.building != null && unlocked.building == building && unlocked.level == level) return true;
            }
            return false;
        }

        public bool Unlocks(StructureDefinition structure)
        {
            foreach (StructureDefinition unlocked in unlockStructures)
            {
                if (unlocked != null && unlocked == structure) return true;
            }
            return false;
        }

        /// <summary>둘 중 하나만 완료할 수 있는 사이인지 확인한다.</summary>
        public bool ConflictsWith(UpgradeDefinition other)
        {
            return other != null && other != this && !string.IsNullOrWhiteSpace(choiceGroup)
                   && other.branch == branch && other.choiceGroup == choiceGroup;
        }

        // 수치를 고치면 설명도 따라 바뀌도록 효과에서 만든다
        private string DescribeContents()
        {
            var parts = new List<string>();
            foreach (StructureDefinition unlocked in unlockStructures)
            {
                if (unlocked == null) continue;

                string what = unlocked is TowerDefinition ? "설치·연구" : "설치";
                parts.Add($"{unlocked.DisplayName} {what} 해금");
            }
            foreach (BuildingLevelUnlock unlocked in unlockLevels)
            {
                if (unlocked.building != null) parts.Add($"{unlocked.building.DisplayName} {unlocked.level}레벨 해금");
            }
            foreach (AttachmentDefinition unlocked in unlockAttachments)
            {
                if (unlocked != null) parts.Add($"{unlocked.DisplayName} 부착 해금: {unlocked.DescribeEffect()}");
            }
            foreach (SkillDefinition unlocked in unlockSkills)
            {
                if (unlocked != null) parts.Add(unlocked.Description);
            }
            foreach (GameEffect effect in effects)
            {
                if (effect == null) continue;

                string text = effect.Describe();
                if (!string.IsNullOrEmpty(text)) parts.Add(text);
            }
            return string.Join(", ", parts);
        }
    }
}
