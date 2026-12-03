using System.Collections.Generic;
using TowerDefense.Data;
using TowerDefense.Magic;
using UnityEngine;

namespace TowerDefense.Player
{
    /// <summary>
    /// 플레이어의 기본 능력치. 시점 감도 같은 개인 설정은 넣지 않는다.
    /// 실행 중에 값을 바꾸지 않는다. (강화는 별도의 계산 결과로 다룬다)
    /// </summary>
    [GameDataCategory("플레이어 능력치", "Players", 30)]
    [CreateAssetMenu(menuName = "Tower Defense/Player Stats", fileName = "PlayerStats")]
    public class PlayerStatsDefinition : GameData
    {
        [Header("이동")]
        [SerializeField, Min(0f)] private float walkSpeed = 5f;
        [SerializeField, Min(0f)] private float sprintSpeed = 8f;
        [SerializeField, Min(0f)] private float jumpHeight = 1.2f;
        [SerializeField] private float gravity = -20f;

        [Tooltip("전장의 안개를 걷는 시야의 반지름(칸)")]
        [SerializeField, Min(0)] private int sightRadius = 12;

        [Header("공격")]
        [Tooltip("마법을 쏘거나 겨누는 스킬을 쓴 뒤 이동과 점프가 멈추는 시간(초)")]
        [SerializeField, Min(0f)] private float castStandSeconds = 0.5f;

        [Header("마나")]
        [SerializeField, Min(1f)] private float maxMana = 100f;
        [SerializeField, Min(0f)] private float manaRegenPerSecond = 12f;

        [Header("체력")]
        [SerializeField, Min(1f)] private float maxHealth = 100f;
        [Tooltip("이 시간(초) 동안 맞지 않으면 회복한다")]
        [SerializeField, Min(0f)] private float healDelay = 5f;
        [SerializeField, Min(0f)] private float healPerSecond = 4f;

        [Header("부활")]
        [Tooltip("처음 쓰러졌을 때 기지에서 되살아나기까지의 시간(초)")]
        [SerializeField, Min(0.1f)] private float respawnSeconds = 10f;
        [Tooltip("쓰러질 때마다 늘어나는 시간(초)")]
        [SerializeField, Min(0f)] private float respawnIncrease = 5f;
        [SerializeField, Min(0.1f)] private float maxRespawnSeconds = 30f;

        [Header("스킬 (화면에 보이는 순서)")]
        [SerializeField] private SkillDefinition[] skills = new SkillDefinition[0];

        public int SightRadius => sightRadius;
        public float MaxHealth => maxHealth;
        public float HealDelay => healDelay;
        public float HealPerSecond => healPerSecond;
        public float RespawnSeconds => respawnSeconds;
        public float RespawnIncrease => respawnIncrease;
        public float MaxRespawnSeconds => maxRespawnSeconds;
        public IReadOnlyList<SkillDefinition> Skills => skills;
        public float WalkSpeed => walkSpeed;
        public float SprintSpeed => sprintSpeed;
        public float JumpHeight => jumpHeight;
        public float Gravity => gravity;
        public float CastStandSeconds => castStandSeconds;
        public float MaxMana => maxMana;
        public float ManaRegenPerSecond => manaRegenPerSecond;
    }
}
