using System;
using System.Collections.Generic;
using TowerDefense.Data;
using TowerDefense.Economy;
using TowerDefense.Structures;
using UnityEngine;

namespace TowerDefense.Buildings
{
    /// <summary>건물을 다음 레벨로 올리는 데 필요한 것.</summary>
    [Serializable]
    public class BuildingLevelUp
    {
        [Tooltip("이 레벨로 올릴 때 내는 비용")]
        public ResourceAmount[] cost = new ResourceAmount[0];
        [Tooltip("이 레벨이 되면 달라지는 것")]
        [TextArea] public string description;
        [Tooltip("이 레벨의 최대 체력. 0이면 앞 레벨과 같다")]
        [Min(0f)] public float maxHealth;
        [Tooltip("이 레벨에서 쓰는 마력. 0이면 앞 레벨과 같다")]
        [Min(0)] public int powerUse;
        [Tooltip("이 레벨에서 공급하는 마력. 0이면 앞 레벨과 같다")]
        [Min(0)] public int powerSupply;
        [Tooltip("이 레벨에서 마력이 닿는 반지름(칸). 0이면 앞 레벨과 같다")]
        [Min(0)] public int powerRange;
    }

    /// <summary>
    /// 건물 종류별 데이터. 설치 비용은 1레벨의 것이고, 그 위의 레벨은 건물마다 비용을 내고 올린다.
    /// </summary>
    [GameDataCategory("건물", "Buildings", 2)]
    [CreateAssetMenu(menuName = "Tower Defense/Building Definition", fileName = "Building")]
    public class BuildingDefinition : StructureDefinition
    {
        [SerializeField] private Building prefab;
        [Tooltip("연구소처럼 특수 기능이 있으면 켠다. 설치 막대의 특수 분류에 나오고, 끄면 기본 분류")]
        [SerializeField] private bool special;
        [Tooltip("1레벨에서 할 수 있는 것")]
        [SerializeField, TextArea] private string description;
        [Tooltip("2레벨부터 순서대로. 비우면 레벨이 없는 건물")]
        [SerializeField] private BuildingLevelUp[] levelUps = new BuildingLevelUp[0];
        [Tooltip("이 건물에 붙일 수 있는 부착물. 건물마다 하나만 붙인다")]
        [SerializeField] private AttachmentDefinition[] attachments = new AttachmentDefinition[0];
        [Tooltip("위에 타워를 올릴 때의 높이. 0이면 올릴 수 없다")]
        [SerializeField, Min(0f)] private float towerMountHeight;
        [Tooltip("이 건물이 늘려 주는 주민의 정원. 집이 아니면 0")]
        [SerializeField, Min(0)] private int housing;
        [Header("마력 공급원 (아니면 0)")]
        [Tooltip("공급하는 마력. 이미 마력이 닿는 곳에 지어야 연결된다")]
        [SerializeField, Min(0)] private int powerSupply;
        [Tooltip("마력이 닿는 반지름(칸)")]
        [SerializeField, Min(0)] private int powerRange;

        public override BuildCategory Category => special ? BuildCategory.Special : BuildCategory.Basic;
        public override Structure Prefab => prefab;
        public override float MountHeight => towerMountHeight;
        public override int Housing => housing;
        public string Description => description;
        public int MaxLevel => 1 + levelUps.Length;
        public IReadOnlyList<AttachmentDefinition> Attachments => attachments;

        public override int GetPowerUse(int level)
        {
            int value = base.GetPowerUse(level);
            for (int i = 0; i < levelUps.Length && i < level - 1; i++)
            {
                if (levelUps[i].powerUse > 0) value = levelUps[i].powerUse;
            }
            return value;
        }

        public override int GetPowerSupply(int level)
        {
            int value = powerSupply;
            for (int i = 0; i < levelUps.Length && i < level - 1; i++)
            {
                if (levelUps[i].powerSupply > 0) value = levelUps[i].powerSupply;
            }
            return value;
        }

        public override int GetPowerRange(int level)
        {
            int value = powerRange;
            for (int i = 0; i < levelUps.Length && i < level - 1; i++)
            {
                if (levelUps[i].powerRange > 0) value = levelUps[i].powerRange;
            }
            return value;
        }

        /// <summary>그 레벨의 최대 체력.</summary>
        public float GetMaxHealth(int level)
        {
            float health = MaxHealth;
            for (int i = 0; i < levelUps.Length && i < level - 1; i++)
            {
                if (levelUps[i].maxHealth > 0f) health = levelUps[i].maxHealth;
            }
            return health;
        }

        /// <summary>그 레벨의 설명. 1부터 MaxLevel까지.</summary>
        public virtual string GetDescription(int level)
        {
            if (level <= 1) return description;

            return level <= MaxLevel ? levelUps[level - 2].description : "";
        }

        /// <summary>그 레벨로 올리는 비용. 2부터 MaxLevel까지.</summary>
        public IReadOnlyList<ResourceAmount> GetLevelUpCost(int level)
        {
            return level >= 2 && level <= MaxLevel ? levelUps[level - 2].cost : new ResourceAmount[0];
        }
    }
}
