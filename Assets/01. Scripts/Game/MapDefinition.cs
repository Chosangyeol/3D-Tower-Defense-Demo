using System;
using System.Collections.Generic;
using TowerDefense.Buildings;
using TowerDefense.Data;
using TowerDefense.Economy;
using TowerDefense.Upgrades;
using UnityEngine;

namespace TowerDefense.Game
{
    /// <summary>적이 나오는 곳 하나.</summary>
    [Serializable]
    public class SpawnData
    {
        [Tooltip("이름. 웨이브의 적 묶음이 이 이름으로 나오는 곳을 고른다")]
        public string name = "북";
        [Tooltip("그리드 칸 좌표")]
        public Vector2Int cell;
    }

    /// <summary>
    /// 맵 하나의 구성: 기지, 시작 자원, 연구, 적이 나오는 곳.
    /// </summary>
    [GameDataCategory("맵", "Maps", 50)]
    [CreateAssetMenu(menuName = "Tower Defense/Map Definition", fileName = "Map")]
    public class MapDefinition : GameData
    {
        [Header("기지")]
        [SerializeField, Min(1)] private int baseHealth = 100;
        [Tooltip("기지가 놓이는 그리드 칸")]
        [SerializeField] private Vector2Int baseCell = new Vector2Int(20, 20);

        [Header("자원")]
        [Tooltip("시작할 때 지급. 여기 적은 순서대로 화면에 표시한다 (0개도 표시)")]
        [SerializeField] private ResourceAmount[] startResources = new ResourceAmount[0];
        [Tooltip("웨이브 진행 중에 타워를 제거하면 돌려받는 비율. 준비 시간에는 전액")]
        [SerializeField, Range(0f, 1f)] private float combatRefundRate = 0.5f;
        [Tooltip("설치물을 끝까지 수리할 때 드는 비율. 잃은 체력만큼, 지금까지 낸 비용에 곱한다")]
        [SerializeField, Range(0f, 1f)] private float repairCostRate = 0.5f;

        [Header("연구 (연구 화면에 보이는 순서)")]
        [SerializeField] private UpgradeDefinition[] upgrades = new UpgradeDefinition[0];
        [Tooltip("지어야 연구할 수 있는 건물. 비우면 건물 없이 연구한다")]
        [SerializeField] private BuildingDefinition researchBuilding;

        [Header("적이 나오는 곳")]
        [Tooltip("첫 번째가 기본. 그 칸에는 지을 수 없다")]
        [SerializeField] private SpawnData[] spawns = new SpawnData[0];

        public int BaseHealth => baseHealth;
        public IReadOnlyList<ResourceAmount> StartResources => startResources;
        public float CombatRefundRate => combatRefundRate;
        public IReadOnlyList<UpgradeDefinition> Upgrades => upgrades;
        public BuildingDefinition ResearchBuilding => researchBuilding;
        public Vector2Int BaseCell => baseCell;
        public float RepairCostRate => repairCostRate;
        public IReadOnlyList<SpawnData> Spawns => spawns;

        /// <summary>그 이름의 나오는 곳 번호. 이름을 비우면 첫 번째, 없는 이름이면 -1.</summary>
        public int FindSpawn(string spawnName)
        {
            if (string.IsNullOrWhiteSpace(spawnName)) return spawns.Length > 0 ? 0 : -1;

            return Array.FindIndex(spawns, spawn => spawn.name == spawnName.Trim());
        }
    }
}
