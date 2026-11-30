using System;
using System.Collections.Generic;
using TowerDefense.Game;
using UnityEngine;

namespace TowerDefense.Saving
{
    /// <summary>전투의 상태: 살아 있는 적, 진행 중인 대습격, 남은 둥지, 예고했거나 나타난 정예.</summary>
    [Serializable]
    public class CombatState
    {
        /// <summary>나온 순서. 둥지와 정예는 여기의 순서로 적을 가리킨다.</summary>
        public List<EnemyState> enemies = new List<EnemyState>();
        public List<RaidState> raids = new List<RaidState>();
        public List<SegmentState> segments = new List<SegmentState>();
        /// <summary>부서지지 않은 둥지.</summary>
        public List<NestState> nests = new List<NestState>();
        public List<EliteState> elites = new List<EliteState>();
        /// <summary>진행 데이터의 정예 시각 중 다음에 예고할 것의 순서.</summary>
        public int nextElite;
    }

    /// <summary>적이 노리는 것.</summary>
    public enum EnemyAim
    {
        None = 0,
        Base = 1,
        Structure = 2,
        Player = 3
    }

    [Serializable]
    public class EnemyState
    {
        public string definition;
        // 나온 시점에 정해진 수치
        public float maxHealth;
        public float moveSpeed;
        public int attackDamage;
        public float rewardScale;

        public Vector3 position;
        public float yaw;
        public float health;
        public float damageBonus;
        public float speedBonus;
        public float slowRatio;
        public float slow;
        public float vulnerable;
        public float frozen;
        public float attackCooldown;
        public EnemyAim aim;
        public Vector2Int targetCell;
        public bool attacking;
        public Vector3 march;
        // 지키는 적
        public bool guarding;
        public bool chasing;
        public bool provoked;
        public bool returning;
        public Vector3 post;
        public Vector2Int home;
        /// <summary>속한 대습격의 번호. 상시 습격과 시간표 밖의 적은 0.</summary>
        public int raid;
        /// <summary>둥지의 수비병이면 그 둥지의 칸.</summary>
        public bool ofNest;
        public Vector2Int nest;
        public List<AbilityState> abilities = new List<AbilityState>();
    }

    [Serializable]
    public class AbilityState
    {
        public string ability;
        public bool activated;
        public float timer;
        /// <summary>지금 효과가 걸려 있는지 여부.</summary>
        public bool active;
    }

    [Serializable]
    public class RaidState
    {
        [Serializable]
        public class Lane
        {
            /// <summary>대습격 데이터의 묶음 순서.</summary>
            public int group;
            public int remaining;
            public float delay;
        }

        [Serializable]
        public class Batch
        {
            public List<Lane> lanes = new List<Lane>();
        }

        public int number;
        /// <summary>마지막 대습격에서 아직 처치하지 않은 보스.</summary>
        public int bosses;
        /// <summary>적이 아직 나오는 중인지 여부.</summary>
        public bool spawning;
        public Batch current = new Batch();
        public List<Batch> waiting = new List<Batch>();
    }

    /// <summary>대습격 하나가 한 가장자리에서 몰려나오는 구간.</summary>
    [Serializable]
    public class SegmentState
    {
        public int raid;
        public string side;
        public MapSide edge;
        public Vector2Int center;
        public Vector3 position;
        public List<Vector2Int> cells = new List<Vector2Int>();
    }

    [Serializable]
    public class NestState
    {
        public Vector2Int cell;
        public int level;
        public float health;
        public bool active;
        public float nextSend;
        public float pending;
    }

    [Serializable]
    public class EliteState
    {
        public float time;
        public Vector2Int cell;
        /// <summary>나타난 정예의 순서. 아직 나타나지 않았으면 -1.</summary>
        public int enemy = -1;
    }
}
