using System;
using System.Collections.Generic;
using TowerDefense.Buildings;
using TowerDefense.Data;
using TowerDefense.Economy;
using TowerDefense.Upgrades;
using UnityEngine;

namespace TowerDefense.Game
{
    /// <summary>입구 하나에서 기지까지의 적 경로.</summary>
    [Serializable]
    public class PathData
    {
        [Tooltip("입구 이름. 웨이브의 적 묶음이 이 이름으로 입구를 고른다")]
        public string name = "A";
        [Tooltip("꺾이는 지점의 그리드 칸 좌표. 가로·세로 직선만 가능하고, 마지막 칸은 기지의 칸")]
        public Vector2Int[] waypoints = new Vector2Int[0];
    }

    /// <summary>
    /// 맵 하나의 구성: 기지, 시작 자원, 연구, 적 경로.
    /// </summary>
    [GameDataCategory("맵", "Maps", 50)]
    [CreateAssetMenu(menuName = "Tower Defense/Map Definition", fileName = "Map")]
    public class MapDefinition : GameData
    {
        [Header("기지")]
        [SerializeField, Min(1)] private int baseHealth = 100;

        [Header("자원")]
        [Tooltip("시작할 때 지급. 여기 적은 순서대로 화면에 표시한다 (0개도 표시)")]
        [SerializeField] private ResourceAmount[] startResources = new ResourceAmount[0];
        [Tooltip("웨이브 진행 중에 타워를 제거하면 돌려받는 비율. 준비 시간에는 전액")]
        [SerializeField, Range(0f, 1f)] private float combatRefundRate = 0.5f;

        [Header("연구 (연구 화면에 보이는 순서)")]
        [SerializeField] private UpgradeDefinition[] upgrades = new UpgradeDefinition[0];
        [Tooltip("지어야 연구할 수 있는 건물. 비우면 건물 없이 연구한다")]
        [SerializeField] private BuildingDefinition researchBuilding;

        [Header("적 경로")]
        [Tooltip("첫 번째가 기본 입구. 모든 경로는 같은 칸(기지)에서 끝나야 하며, 중간에 합쳐져도 된다")]
        [SerializeField] private PathData[] paths = new PathData[0];

        public int BaseHealth => baseHealth;
        public IReadOnlyList<ResourceAmount> StartResources => startResources;
        public float CombatRefundRate => combatRefundRate;
        public IReadOnlyList<UpgradeDefinition> Upgrades => upgrades;
        public BuildingDefinition ResearchBuilding => researchBuilding;
        public IReadOnlyList<PathData> Paths => paths;

        /// <summary>그 이름의 경로 번호. 이름을 비우면 첫 번째, 없는 이름이면 -1.</summary>
        public int FindPath(string pathName)
        {
            if (string.IsNullOrWhiteSpace(pathName)) return paths.Length > 0 ? 0 : -1;

            return Array.FindIndex(paths, path => path.name == pathName.Trim());
        }
    }
}
