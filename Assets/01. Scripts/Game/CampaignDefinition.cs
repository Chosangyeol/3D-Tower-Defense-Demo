using System;
using System.Collections.Generic;
using TowerDefense.Augments;
using TowerDefense.Data;
using TowerDefense.Enemies;
using TowerDefense.Spawning;
using UnityEngine;

namespace TowerDefense.Game
{
    /// <summary>어느 시점의 적의 강도 배율. 1이 데이터 그대로다.</summary>
    public readonly struct EnemyScale
    {
        public EnemyScale(float health, float attack, float reward)
        {
            Health = health;
            Attack = attack;
            Reward = reward;
        }

        public float Health { get; }
        public float Attack { get; }
        public float Reward { get; }
    }

    /// <summary>상시 습격에 새로 더해지는 방향.</summary>
    [Serializable]
    public class SpawnUnlock
    {
        [Tooltip("이 시각(초)부터")]
        [Min(0f)] public float time;
        [Tooltip("나오는 곳 이름")]
        public string entrance = "";
    }

    /// <summary>상시 습격에 새로 더해지는 적.</summary>
    [Serializable]
    public class AmbientEnemy
    {
        [Tooltip("이 시각(초)부터")]
        [Min(0f)] public float time;
        public EnemyDefinition enemy;
        [Tooltip("나온 것 중에서 차지하는 비중. 지금 나오는 적끼리 비교한다")]
        [Min(0f)] public float weight = 1f;
    }

    /// <summary>
    /// 한 판의 시간표: 처음의 평화 시간, 점점 잦아지는 상시 습격, 정해진 시각의 대습격, 시간에 따라 강해지는 정도,
    /// 선택할 수 있는 제약, 증강. 마지막 대습격의 보스를 처치하면 클리어다.
    /// 시각은 기지를 놓은 뒤의 게임 시간(초)이다.
    /// </summary>
    [GameDataCategory("진행", "Campaigns", 45)]
    [CreateAssetMenu(menuName = "Tower Defense/Campaign Definition", fileName = "Campaign")]
    public class CampaignDefinition : GameData
    {
        [Header("시간(초)")]
        [Tooltip("기지를 놓고 적이 처음 나올 때까지")]
        [SerializeField, Min(0f)] private float graceSeconds = 180f;
        [Tooltip("대습격을 이만큼 전에 알린다")]
        [SerializeField, Min(1f)] private float warningSeconds = 60f;

        [Header("상시 습격")]
        [Tooltip("처음에 적 하나가 나오는 간격(초)")]
        [SerializeField, Min(0.1f)] private float startInterval = 6f;
        [Tooltip("마지막에 적 하나가 나오는 간격(초)")]
        [SerializeField, Min(0.1f)] private float endInterval = 1f;
        [Tooltip("이 시각에 마지막 간격에 이른다")]
        [SerializeField, Min(1f)] private float rampEndTime = 2700f;
        [SerializeField] private SpawnUnlock[] directions = new SpawnUnlock[0];
        [SerializeField] private AmbientEnemy[] ambientEnemies = new AmbientEnemy[0];

        [Header("분마다 늘어나는 비율 (0.03 = 분당 +3%). 평화 시간이 지난 뒤부터")]
        [SerializeField, Min(0f)] private float healthPerMinute = 0.03f;
        [SerializeField, Min(0f)] private float attackPerMinute = 0.007f;
        [SerializeField, Min(0f)] private float rewardPerMinute = 0.013f;
        [Tooltip("보스를 뺀 적의 처치 보상에 곱하는 값. 소수점 아래는 모아서 준다")]
        [SerializeField, Min(0f)] private float killRewardScale = 0.6f;

        [Header("대습격 (시간 순서). 마지막 것의 보스를 처치하면 클리어")]
        [SerializeField] private RaidDefinition[] raids = new RaidDefinition[0];

        [Header("떠도는 정예")]
        [SerializeField] private EnemyDefinition elite;
        [Tooltip("나타나는 시각(초), 시간 순서")]
        [SerializeField] private float[] eliteTimes = new float[0];
        [Tooltip("나타나기 이만큼 전에 곳과 함께 알린다")]
        [SerializeField, Min(0f)] private float eliteWarningSeconds = 60f;
        [Tooltip("나타난 곳에 머무는 시간. 지나면 기지로 전진하며, 그 전에 처치해야 증강을 얻을 수 있다")]
        [SerializeField, Min(1f)] private float eliteStaySeconds = 90f;
        [Tooltip("나타나는 곳의, 기지에서의 가장 가까운 거리(칸)")]
        [SerializeField, Min(0f)] private float eliteNearDistance = 25f;
        [Tooltip("나타나는 곳의, 기지에서의 가장 먼 거리(칸)")]
        [SerializeField, Min(0f)] private float eliteFarDistance = 40f;

        [Header("결과 화면")]
        [Tooltip("시간대별 그래프의 수치를 이 간격(초)마다 기록한다")]
        [SerializeField, Min(1f)] private float recordSeconds = 10f;
        [Tooltip("시작 화면의 기록에 남기는 지난 판의 수")]
        [SerializeField, Min(1)] private int historyCount = 20;

        [Header("저장")]
        [Tooltip("판의 시간(초)이 이만큼 지날 때마다 이어할 판을 저장한다")]
        [SerializeField, Min(5f)] private float autoSaveSeconds = 120f;

        [Header("클리어한 뒤 선택할 수 있는 제약")]
        [SerializeField] private ConstraintDefinition[] constraints = new ConstraintDefinition[0];

        [Header("증강")]
        [Tooltip("여기에 넣은 획득 방식만 켜진다")]
        [SerializeField] private AugmentSource[] augmentSources = new AugmentSource[0];
        [Tooltip("후보로 나오는 증강")]
        [SerializeField] private AugmentDefinition[] augments = new AugmentDefinition[0];
        [Tooltip("한 번에 보여주는 후보 수")]
        [SerializeField, Min(1)] private int augmentChoices = 3;
        [Tooltip("한 판에서 후보를 다시 뽑을 수 있는 횟수")]
        [SerializeField, Min(0)] private int augmentRerolls = 2;

        public IReadOnlyList<AugmentSource> AugmentSources => augmentSources;
        public IReadOnlyList<AugmentDefinition> Augments => augments;
        public int AugmentChoices => augmentChoices;
        public int AugmentRerolls => augmentRerolls;
        public float GraceSeconds => graceSeconds;
        public float WarningSeconds => warningSeconds;
        public IReadOnlyList<SpawnUnlock> Directions => directions;
        public IReadOnlyList<AmbientEnemy> AmbientEnemies => ambientEnemies;
        public float KillRewardScale => killRewardScale;
        public float RecordSeconds => recordSeconds;
        public int HistoryCount => historyCount;
        public float AutoSaveSeconds => autoSaveSeconds;
        public IReadOnlyList<RaidDefinition> Raids => raids;
        public EnemyDefinition Elite => elite;
        public IReadOnlyList<float> EliteTimes => eliteTimes;
        public float EliteWarningSeconds => eliteWarningSeconds;
        public float EliteStaySeconds => eliteStaySeconds;
        public float EliteNearDistance => eliteNearDistance;
        public float EliteFarDistance => eliteFarDistance;
        public IReadOnlyList<ConstraintDefinition> Constraints => constraints;

        /// <summary>그 시각에 상시 습격에서 초마다 나오는 적의 수. 빈도가 일정하게 늘어난다.</summary>
        /// <param name="start">상시 습격이 시작하는 시각</param>
        public float GetSpawnRate(float time, float start)
        {
            if (time < start) return 0f;

            float progress = Mathf.InverseLerp(start, rampEndTime, time);
            return Mathf.Lerp(1f / startInterval, 1f / endInterval, progress);
        }

        /// <summary>그 시각에 나오는 적의 강도.</summary>
        public EnemyScale GetScale(float time)
        {
            float minutes = Mathf.Max(time - graceSeconds, 0f) / 60f;
            return new EnemyScale(
                1f + healthPerMinute * minutes,
                1f + attackPerMinute * minutes,
                1f + rewardPerMinute * minutes);
        }
    }
}
