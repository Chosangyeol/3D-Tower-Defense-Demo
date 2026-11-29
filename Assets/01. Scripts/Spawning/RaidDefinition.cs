using System;
using System.Collections.Generic;
using TowerDefense.Data;
using TowerDefense.Economy;
using TowerDefense.Enemies;
using UnityEngine;

namespace TowerDefense.Spawning
{
    /// <summary>같은 곳에서 일정한 간격으로 나오는 적 한 묶음.</summary>
    [Serializable]
    public class SpawnGroup
    {
        public EnemyDefinition enemy;
        [Min(1)] public int count = 5;
        [Tooltip("적 사이의 간격(초)")]
        [Min(0.05f)] public float interval = 1f;
        [Tooltip("나오는 곳 이름. 비우면 맵의 첫 번째")]
        public string entrance = "";
        [Tooltip("켜면 앞 묶음과 함께 출발한다")]
        public bool withPrevious;
    }

    /// <summary>
    /// 대습격 하나: 오는 시각, 적 구성, 모두 처치했을 때의 보상. 묶음은 순서대로 나오며, 함께 출발하도록 정한
    /// 묶음끼리는 동시에 나온다. 다음 묶음은 앞의 것이 모두 나온 뒤에 출발한다.
    /// </summary>
    [GameDataCategory("대습격", "Raids", 40)]
    [CreateAssetMenu(menuName = "Tower Defense/Raid Definition", fileName = "Raid")]
    public class RaidDefinition : GameData
    {
        [Tooltip("기지를 놓은 뒤 이 시간(초)에 나오기 시작한다. 일시정지한 시간은 빼고 센다")]
        [SerializeField, Min(0f)] private float time = 450f;
        [SerializeField] private SpawnGroup[] groups = new SpawnGroup[0];
        [Tooltip("이 대습격의 적을 모두 처치했을 때 얻는 자원")]
        [SerializeField] private ResourceAmount[] clearReward = new ResourceAmount[0];

        public float Time => time;
        public IReadOnlyList<SpawnGroup> Groups => groups;
        public IReadOnlyList<ResourceAmount> ClearReward => clearReward;
    }
}
