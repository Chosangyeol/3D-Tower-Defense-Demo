using System;
using System.Collections.Generic;
using TowerDefense.Buildings;
using TowerDefense.Data;
using TowerDefense.Economy;
using TowerDefense.Nests;
using TowerDefense.Upgrades;
using TowerDefense.World;
using UnityEngine;
using UnityEngine.Serialization;

namespace TowerDefense.Game
{
    /// <summary>맵의 가장자리. 북쪽은 그리드의 y가 큰 쪽, 동쪽은 x가 큰 쪽이다.</summary>
    public enum MapSide
    {
        North = 0,
        East = 1,
        South = 2,
        West = 3
    }

    /// <summary>적이 나오는 곳 하나.</summary>
    [Serializable]
    public class SpawnData
    {
        [Tooltip("이름. 시간표와 대습격이 이 이름으로 나오는 곳을 고른다")]
        public string name = "북";
        [Tooltip("이 가장자리의 어느 칸에서나 나온다")]
        public MapSide side;
    }

    /// <summary>무작위 맵에 놓을 지형 하나.</summary>
    [Serializable]
    public class TerrainPlacement
    {
        public TerrainDefinition terrain;
        [Tooltip("맵 전체에서 차지하는 비율")]
        [Range(0f, 0.5f)] public float coverage = 0.05f;
        [Tooltip("한 덩어리의 칸 수")]
        [Min(1)] public int minSize = 3;
        [Min(1)] public int maxSize = 10;
    }

    /// <summary>무작위 맵에 놓을 자원 노드 하나.</summary>
    [Serializable]
    public class NodePlacement
    {
        public ResourceNodeDefinition node;
        [Min(0)] public int count = 4;
        [Tooltip("그중 기지 가까이에 놓는 수. 방향을 나눠 놓는다. 나머지는 먼 곳에 놓는다")]
        [Min(0)] public int nearCount = 2;
        [Tooltip("뭉쳐 놓는 한 덩어리의 칸 수")]
        [Min(1)] public int clusterMin = 1;
        [Min(1)] public int clusterMax = 1;
        [Tooltip("가까운 것을 놓는, 기지에서의 거리(칸)")]
        [Min(0)] public int nearFrom = 8;
        [Min(0)] public int nearTo = 16;
        [Tooltip("나머지를 놓는, 기지에서의 가장 가까운 거리(칸)")]
        [Min(0)] public int farFrom = 20;
        [Tooltip("다른 덩어리와의 사이에 비우는 칸 수")]
        [Min(0)] public int spacing = 1;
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
        [Tooltip("맵 가운데의 기지 둘레에서 지형이 덜 생기는 정사각형의 한 변(칸)")]
        [SerializeField, Min(1)] private int baseAreaSize = 16;
        [Tooltip("기지에서 이 거리(칸) 안에는 지형과 자원 노드를 놓지 않는다")]
        [SerializeField, Min(0)] private int baseClearRadius = 6;

        [Tooltip("기지가 공급하는 마력")]
        [SerializeField, Min(0)] private int basePowerSupply = 20;
        [Tooltip("기지의 마력이 닿는 반지름(칸)")]
        [SerializeField, Min(0)] private int basePowerRange = 7;
        [Tooltip("기지의 시야 반지름(칸)")]
        [SerializeField, Min(0)] private int baseSight = 14;

        [Header("주민과 식량")]
        [SerializeField] private ResourceDefinition food;
        [Tooltip("주민을 먼저 보내는 자원의 순서. 판 중에 바꿀 수 있다")]
        [SerializeField] private ResourceDefinition[] jobOrder = new ResourceDefinition[0];
        [Tooltip("기지에 살 수 있는 주민")]
        [SerializeField, Min(0)] private int baseHousing = 6;
        [Tooltip("기지를 놓을 때의 주민")]
        [SerializeField, Min(0)] private int startResidents = 6;
        [Tooltip("빈자리와 식량이 있을 때 주민 하나가 늘어나는 시간(초)")]
        [SerializeField, Min(0.1f)] private float residentSeconds = 10f;
        [Tooltip("이 시간(초)마다 주민 하나가 먹는 식량이 아래의 양이다")]
        [SerializeField, Min(0.1f)] private float foodSeconds = 10f;
        [SerializeField, Min(0f)] private float foodPerResident = 1f;
        [Tooltip("식량이 이만큼 쌓여 있어야 주민이 늘고, 부족 상태가 풀린다")]
        [SerializeField, Min(1)] private int foodToRecover = 10;
        [Tooltip("부족 상태에서 식량을 만들지 않는 시설의 속도")]
        [SerializeField, Range(0f, 1f)] private float hungrySpeed = 0.5f;

        [Header("가공")]
        [Tooltip("가공 시설이 쓰지 않고 창고에 남기는 양의 처음 값. 여기 적은 자원만 일자리 창에서 바꿀 수 있다")]
        [SerializeField] private ResourceAmount[] processingReserves = new ResourceAmount[0];
        [Tooltip("일자리 창에서 남길 양을 한 번에 바꾸는 크기")]
        [SerializeField, Min(1)] private int reserveStep = 50;

        [Header("자원")]
        [Tooltip("시작할 때 지급. 여기 적은 순서대로 화면에 표시한다 (0개도 표시)")]
        [SerializeField] private ResourceAmount[] startResources = new ResourceAmount[0];
        [Tooltip("설치물을 제거하면 돌려받는 비율. 설치한 직후에는 전액")]
        [FormerlySerializedAs("combatRefundRate")]
        [SerializeField, Range(0f, 1f)] private float refundRate = 0.5f;
        [Tooltip("설치한 뒤 이 시간(게임 시간, 초) 안에 제거하면 전부 돌려받는다")]
        [SerializeField, Min(0f)] private float fullRefundSeconds = 10f;
        [Tooltip("설치물을 끝까지 수리할 때 드는 비율. 잃은 체력만큼, 지금까지 낸 비용에 곱한다")]
        [SerializeField, Range(0f, 1f)] private float repairCostRate = 0.5f;

        [Header("연구 (연구 화면에 보이는 순서)")]
        [SerializeField] private UpgradeDefinition[] upgrades = new UpgradeDefinition[0];
        [Tooltip("지어야 연구할 수 있는 건물. 비우면 건물 없이 연구한다")]
        [SerializeField] private BuildingDefinition researchBuilding;

        [Header("무작위 생성")]
        [Tooltip("맵 번호. 0이면 판마다 무작위, 다른 값이면 항상 같은 배치")]
        [SerializeField] private int seed;
        [SerializeField] private TerrainPlacement[] terrains = new TerrainPlacement[0];
        [SerializeField] private NodePlacement[] nodes = new NodePlacement[0];
        [Header("둥지")]
        [Tooltip("비우면 둥지가 없다")]
        [SerializeField] private NestDefinition nest;
        [Tooltip("나오는 곳의 방향마다 놓는 둥지 수")]
        [SerializeField, Min(0)] private int nestsPerSide = 2;
        [Tooltip("둥지를 놓는, 기지에서의 거리(칸)")]
        [SerializeField, Min(0)] private int nestNearDistance = 30;
        [SerializeField, Min(0)] private int nestFarDistance = 42;
        [Tooltip("둥지끼리의 가장 가까운 거리(칸)")]
        [SerializeField, Min(0)] private int nestSpacing = 14;
        [Tooltip("둥지의 가운데에서 이 칸 수 안에는 지형과 자원 노드를 놓지 않는다")]
        [SerializeField, Min(2)] private int nestClearRadius = 4;

        [Header("적이 나오는 곳")]
        [Tooltip("가장자리에서 이 칸 수만큼의 띠에서 적이 나온다. 그 띠에는 지형과 노드가 없고 지을 수 없다")]
        [SerializeField, Min(1)] private int spawnMargin = 1;
        [Tooltip("대습격의 적은 가장자리에서 이 칸 수만큼의 구간에서 몰려나온다. 구간은 대습격과 가장자리마다 "
                 + "무작위다. 0이면 가장자리 전체")]
        [SerializeField, Min(0)] private int raidSpawnWidth = 20;
        [Tooltip("첫 번째가 기본")]
        [SerializeField] private SpawnData[] spawns = new SpawnData[0];

        [Header("적의 이동")]
        [Tooltip("돌아갈지 부술지 정할 때, 이만큼의 적이 함께 부순다고 본다. 클수록 부수는 길을 잘 고른다")]
        [SerializeField, Min(1)] private int breakAttackers = 3;
        [Tooltip("지나가는 적의 몸에서 이 거리 안의 타워와 건물은 멈춰서 부순다. 벽은 제외")]
        [SerializeField, Min(0.1f)] private float nearAttackRange = 0.7f;

        public int BaseHealth => baseHealth;
        public int BasePowerSupply => basePowerSupply;
        public int BasePowerRange => basePowerRange;
        public int BaseSight => baseSight;
        public ResourceDefinition Food => food;
        public IReadOnlyList<ResourceDefinition> JobOrder => jobOrder;
        public int BaseHousing => baseHousing;
        public int StartResidents => startResidents;
        public float ResidentSeconds => residentSeconds;
        public float FoodSeconds => foodSeconds;
        public float FoodPerResident => foodPerResident;
        public int FoodToRecover => foodToRecover;
        public float HungrySpeed => hungrySpeed;
        public IReadOnlyList<ResourceAmount> StartResources => startResources;
        public IReadOnlyList<ResourceAmount> ProcessingReserves => processingReserves;
        public int ReserveStep => reserveStep;
        public float RefundRate => refundRate;
        public float FullRefundSeconds => fullRefundSeconds;
        public IReadOnlyList<UpgradeDefinition> Upgrades => upgrades;
        public BuildingDefinition ResearchBuilding => researchBuilding;
        public int BaseAreaSize => baseAreaSize;
        public int BaseClearRadius => baseClearRadius;
        public int Seed => seed;
        public NestDefinition Nest => nest;
        public int NestsPerSide => nestsPerSide;
        public int NestNearDistance => nestNearDistance;
        public int NestFarDistance => nestFarDistance;
        public int NestSpacing => nestSpacing;
        public int NestClearRadius => nestClearRadius;
        public IReadOnlyList<TerrainPlacement> Terrains => terrains;
        public IReadOnlyList<NodePlacement> Nodes => nodes;
        public int SpawnMargin => spawnMargin;
        public int RaidSpawnWidth => raidSpawnWidth;
        public float RepairCostRate => repairCostRate;
        public IReadOnlyList<SpawnData> Spawns => spawns;
        public int BreakAttackers => breakAttackers;
        public float NearAttackRange => nearAttackRange;

        /// <summary>그 이름의 나오는 곳 번호. 이름을 비우면 첫 번째, 없는 이름이면 -1.</summary>
        public int FindSpawn(string spawnName)
        {
            if (string.IsNullOrWhiteSpace(spawnName)) return spawns.Length > 0 ? 0 : -1;

            return Array.FindIndex(spawns, spawn => spawn.name == spawnName.Trim());
        }
    }
}
