using System;
using System.Collections.Generic;
using TowerDefense.Data;
using TowerDefense.Economy;
using TowerDefense.Enemies;
using UnityEngine;

namespace TowerDefense.Nests
{
    /// <summary>둥지의 레벨 하나.</summary>
    [Serializable]
    public class NestLevel
    {
        [Min(1f)] public float health = 800f;
        [Tooltip("둥지를 지키는 수비병 수")]
        [Min(0)] public int guards = 4;
        [Tooltip("수비병과 함께 지키는 정예 수")]
        [Min(0)] public int elites;
        [Tooltip("한 번에 기지로 보내는 적의 수")]
        [Min(0)] public int squad = 3;
        [Tooltip("이 레벨의 둥지를 부수면 얻는 자원")]
        public ResourceAmount[] reward = new ResourceAmount[0];
    }

    /// <summary>
    /// 둥지 데이터. 둥지는 그 방향의 습격이 열리면 정해진 간격으로 기지에 적을 보내고, 시간이 지나면 레벨이 올라
    /// 보내는 적과 수비병이 늘어난다. 마법과 스킬로만 부술 수 있다.
    /// </summary>
    [GameDataCategory("둥지", "Nests", 15)]
    [CreateAssetMenu(menuName = "Tower Defense/Nest Definition", fileName = "Nest")]
    public class NestDefinition : GameData
    {
        [SerializeField] private Nest prefab;
        [Tooltip("1레벨부터 순서대로")]
        [SerializeField] private NestLevel[] levels = new NestLevel[0];
        [Tooltip("적을 보내기 시작한 뒤 이 시간(초)마다 레벨이 오른다")]
        [SerializeField, Min(1f)] private float levelSeconds = 720f;
        [Tooltip("적을 보내는 간격(초). 보내는 적의 종류는 그때의 상시 습격을 따른다")]
        [SerializeField, Min(1f)] private float sendInterval = 40f;
        [SerializeField] private EnemyDefinition guard;
        [SerializeField] private EnemyDefinition elite;
        [Tooltip("수비병이 서는 곳의, 둥지 가운데에서의 거리(칸)")]
        [SerializeField, Min(1.5f)] private float guardDistance = 2.75f;

        public Nest Prefab => prefab;
        public IReadOnlyList<NestLevel> Levels => levels;
        public int MaxLevel => levels.Length;
        public float LevelSeconds => levelSeconds;
        public float SendInterval => sendInterval;
        public EnemyDefinition Guard => guard;
        public EnemyDefinition Elite => elite;
        public float GuardDistance => guardDistance;

        /// <param name="level">1부터 센 레벨</param>
        public NestLevel GetLevel(int level)
        {
            return levels[Mathf.Clamp(level, 1, levels.Length) - 1];
        }
    }
}
