using System.Collections.Generic;
using TowerDefense.Data;
using TowerDefense.Economy;
using TowerDefense.Effects;
using TowerDefense.Structures;
using UnityEngine;

namespace TowerDefense.Towers
{
    /// <summary>
    /// 타워 종류별 데이터. 수치는 플레이 테스트 후 조정한다.
    /// </summary>
    [GameDataCategory("타워", "Towers", 0)]
    [CreateAssetMenu(menuName = "Tower Defense/Tower Definition", fileName = "Tower")]
    public class TowerDefinition : StructureDefinition
    {
        [SerializeField] private Tower prefab;
        [SerializeField, Min(0f)] private float range = 6f;

        [Header("공격")]
        [SerializeField] private TowerAttack attack;
        [SerializeField, Min(0f)] private float damage = 10f;
        [SerializeField, Min(0.05f)] private float fireInterval = 0.5f;
        [Tooltip("탄이 날아가는 속도")]
        [SerializeField, Min(1f)] private float projectileSpeed = 25f;

        [Header("대상")]
        [SerializeField] private bool targetsGround = true;
        [SerializeField] private bool targetsAir;
        [Tooltip("효과 없이도 한 번에 함께 공격하는 추가 대상 수")]
        [SerializeField, Min(0)] private int extraTargets;

        [Tooltip("벽처럼 받쳐 주는 설치물 위에 올릴 수 있는지 여부")]
        [SerializeField] private bool mountable = true;

        [Header("특수 (쓰지 않으면 0)")]
        [Tooltip("착탄한 곳에서 피해가 닿는 반경")]
        [SerializeField, Min(0f)] private float splashRadius;
        [Tooltip("맞은 적의 이동 속도를 줄이는 비율. 0.5는 절반")]
        [SerializeField, Range(0f, 0.9f)] private float slowRatio;
        [Tooltip("감속이 이어지는 시간(초)")]
        [SerializeField, Min(0f)] private float slowSeconds;
        [Tooltip("연쇄 공격이 맞은 적에서 다음 적으로 튀는 횟수")]
        [SerializeField, Min(0)] private int chainJumps;
        [Tooltip("튈 때 다음 적을 찾는 거리")]
        [SerializeField, Min(0f)] private float chainRange;
        [Tooltip("튈 때마다 피해가 줄어드는 비율. 0.15는 15%")]
        [SerializeField, Range(0f, 1f)] private float chainFalloff;

        public override BuildCategory Category => BuildCategory.Tower;
        public override Structure Prefab => prefab;
        public override bool Mountable => mountable;
        public override string PlacementHint => mountable ? "벽 위에도 설치" : "";
        public int ChainJumps => chainJumps;
        public float ChainRange => chainRange;
        public float ChainFalloff => chainFalloff;
        public float Range => range;
        public TowerAttack Attack => attack;
        public float Damage => damage;
        public float FireInterval => fireInterval;
        public float ProjectileSpeed => projectileSpeed;
        public bool TargetsGround => targetsGround;
        public bool TargetsAir => targetsAir;
        public int ExtraTargets => extraTargets;
        public float SplashRadius => splashRadius;
        public float SlowRatio => slowRatio;
        public float SlowSeconds => slowSeconds;

        public override List<ResourceAmount> GetCost(RunModifiers modifiers)
        {
            return modifiers.Scale(Cost, Stat.TowerCost, 1f, this);
        }

        public override float GetRange(RunModifiers modifiers)
        {
            return modifiers.Get(Stat.TowerRange, range, this);
        }
    }
}
