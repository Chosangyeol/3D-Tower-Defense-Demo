using TowerDefense.Combat;
using UnityEngine;

namespace TowerDefense.Enemies
{
    /// <summary>기지와 설치물 밖에서, 지상의 적이 몸에 닿으면 멈춰서 공격하는 대상. 플레이어가 해당한다.</summary>
    public interface IEnemyTarget
    {
        /// <summary>살아 있지 않으면 적이 노리지 않는다.</summary>
        IDamageable Damageable { get; }
        /// <summary>발이 닿는 위치.</summary>
        Vector3 Position { get; }
        float Radius { get; }
    }
}
