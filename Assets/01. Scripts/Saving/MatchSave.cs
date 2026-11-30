using System;
using System.Collections.Generic;
using TowerDefense.Augments;
using TowerDefense.Records;
using UnityEngine;

namespace TowerDefense.Saving
{
    /// <summary>
    /// 진행 중인 판 하나를 저장한 내용. 데이터 에셋은 에셋 이름으로 적는다. 길찾기, 마력, 일손, 채집 배분, 효과로
    /// 바뀐 수치처럼 다시 계산할 수 있는 것은 적지 않는다.
    /// 필드의 이름이나 뜻을 바꾸면 CurrentFormat을 올린다. 번호가 다른 저장은 읽지 않는다.
    /// </summary>
    [Serializable]
    public class MatchSave
    {
        public const int CurrentFormat = 2;

        public int format = CurrentFormat;
        public string campaign;
        public string map;
        /// <summary>저장한 날짜와 시각.</summary>
        public string savedAt;
        /// <summary>제약의 난이도 점수.</summary>
        public int score;
        public int seed;
        public List<string> constraints = new List<string>();
        public ClockState clock = new ClockState();
        public List<string> research = new List<string>();
        public AugmentState augments = new AugmentState();
        public List<StructureState> structures = new List<StructureState>();
        public WalletState wallet = new WalletState();
        public PopulationState population = new PopulationState();
        public float baseHealth;
        public PlayerState player = new PlayerState();
        /// <summary>본 적이 있는 칸. 칸마다 한 비트를 Base64로 적는다.</summary>
        public string explored;
        public RecordState record = new RecordState();
        public CameraState camera = new CameraState();
        public CombatState combat = new CombatState();
    }

    /// <summary>자원 하나의 수량.</summary>
    [Serializable]
    public class Amount
    {
        public string resource;
        public int amount;
    }

    /// <summary>이름이 있는 소수 값 하나.</summary>
    [Serializable]
    public class NamedValue
    {
        public string name;
        public float value;
    }

    [Serializable]
    public class ClockState
    {
        public float elapsed;
        public int startedRaids;
        public int killed;
        /// <summary>상시 습격에서 다음 적까지 쌓인 양.</summary>
        public float ambient;
        /// <summary>탑뷰에서 2배속을 골랐는지 여부.</summary>
        public bool fast;
    }

    [Serializable]
    public class AugmentState
    {
        [Serializable]
        public class Stack
        {
            public string augment;
            public int count;
        }

        /// <summary>기다리는 선택 하나의 등급 확률.</summary>
        [Serializable]
        public class Offer
        {
            public List<AugmentTierWeight> chances = new List<AugmentTierWeight>();
        }

        /// <summary>처음 고른 순서.</summary>
        public List<Stack> acquired = new List<Stack>();
        public int rerolls;
        /// <summary>지금 고르는 중인 후보. 고르는 중이 아니면 비어 있다.</summary>
        public List<string> choices = new List<string>();
        public AugmentTier tier;
        public List<Offer> pending = new List<Offer>();
        public int altarPurchases;
    }

    [Serializable]
    public class StructureState
    {
        public string definition;
        public Vector2Int cell;
        public int level = 1;
        public float health;
        public List<Amount> paid = new List<Amount>();
        public bool switchedOff;
        /// <summary>설치한 뒤 지난 게임 시간. 전액 환급의 시간에 쓴다.</summary>
        public float age;
        public string attachment;
        // 생산 시설
        public float elapsed;
        public float remainder;
        // 타워
        public float cooldown;
        public float disabled;
        public float overcharge;
        public float overchargeBonus;
    }

    [Serializable]
    public class WalletState
    {
        /// <summary>화면에 보여주는 순서.</summary>
        public List<Amount> stock = new List<Amount>();
        public List<Amount> reserves = new List<Amount>();
        /// <summary>처치 보상에서 아직 주지 못한 소수점 아래의 양.</summary>
        public List<NamedValue> remainders = new List<NamedValue>();
    }

    [Serializable]
    public class PopulationState
    {
        public int residents;
        public float growth;
        public float appetite;
        public bool hungry;
        public List<string> jobOrder = new List<string>();
    }

    [Serializable]
    public class PlayerState
    {
        public Vector3 position;
        public float yaw;
        public float pitch;
        public float health;
        public float sinceHit;
        public bool dead;
        public int deaths;
        public float respawn;
        public float mana;
        /// <summary>남은 재사용 시간. 이름은 스킬의 에셋 이름이다.</summary>
        public List<NamedValue> cooldowns = new List<NamedValue>();
    }

    [Serializable]
    public class RecordState
    {
        public List<MatchSample> samples = new List<MatchSample>();
        public List<Amount> gained = new List<Amount>();
        public float next;
        public int raidsRepelled;
    }

    [Serializable]
    public class CameraState
    {
        public Vector3 focus;
        public float yaw;
        public float distance;
    }
}
