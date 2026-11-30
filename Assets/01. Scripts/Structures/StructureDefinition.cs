using System.Collections.Generic;
using TowerDefense.Data;
using TowerDefense.Economy;
using TowerDefense.Effects;
using TowerDefense.Grid;
using UnityEngine;

namespace TowerDefense.Structures
{
    /// <summary>
    /// 그리드 칸에 설치하는 것(타워, 건물)의 공통 데이터. 상속하면 하단 설치 목록에 넣어 설치할 수 있다.
    /// </summary>
    public abstract class StructureDefinition : GameData
    {
        [Tooltip("설치 비용")]
        [SerializeField] private ResourceAmount[] cost = new ResourceAmount[0];
        [Tooltip("동시에 설치할 수 있는 수. 0이면 제한 없음")]
        [SerializeField, Min(0)] private int maxCount;
        [Tooltip("적에게 이만큼 피해를 받으면 부서져 사라진다")]
        [SerializeField, Min(1f)] private float maxHealth = 100f;
        [Tooltip("벽·성문처럼 길만 막는 것. 적은 길이 완전히 막혔을 때만 부수고, 마법은 통과한다")]
        [SerializeField] private bool barrier;
        [Tooltip("누른 채 끌어서 여러 칸에 이어 설치한다")]
        [SerializeField] private bool dragPlace;
        [Tooltip("작동하는 데 쓰는 마력. 0이면 마력이 필요 없다")]
        [SerializeField, Min(0)] private int powerUse;
        [Tooltip("최대 속도로 작동하는 데 필요한 주민. 0이면 일손이 필요 없다")]
        [SerializeField, Min(0)] private int workers;
        [Tooltip("전장의 안개를 걷는 시야의 반지름(칸)")]
        [SerializeField, Min(0)] private int sight = 4;
        [Tooltip("마력을 공급하는 것은 마력이 닿는 범위보다 이만큼 더 넓게 본다. 0이면 위의 시야만 쓴다")]
        [SerializeField, Min(0)] private int sightBeyondPower;

        /// <summary>하단 설치 막대에서 속하는 분류.</summary>
        public abstract BuildCategory Category { get; }
        /// <summary>설치하면 만들어지는 프리팹. 설치 전 미리보기에도 쓴다.</summary>
        public abstract Structure Prefab { get; }
        /// <summary>효과를 적용하기 전의 설치 비용.</summary>
        public IReadOnlyList<ResourceAmount> Cost => cost;
        /// <summary>동시에 설치할 수 있는 수. 0이면 제한 없음.</summary>
        public int MaxCount => maxCount;

        public float MaxHealth => maxHealth;
        /// <summary>길만 막는 것인지 여부. 적은 길이 막혔을 때만 부순다.</summary>
        public bool IsBarrier => barrier;
        public bool DragPlace => dragPlace;

        /// <summary>필요한 일손. 0이면 일손이 필요 없다.</summary>
        public int Workers => workers;
        /// <summary>일손을 보내는 순서를 정하는, 만들어 내는 자원. 없으면 null.</summary>
        public virtual ResourceDefinition JobProduct => null;
        /// <summary>늘려 주는 주민의 정원.</summary>
        public virtual int Housing => 0;

        /// <summary>그 레벨에서 쓰는 마력. 0이면 마력이 필요 없다.</summary>
        public virtual int GetPowerUse(int level) => powerUse;
        /// <summary>그 레벨에서 공급하는 마력. 0이면 공급원이 아니다.</summary>
        public virtual int GetPowerSupply(int level) => 0;
        /// <summary>그 레벨에서 마력이 닿는 반지름(칸).</summary>
        public virtual int GetPowerRange(int level) => 0;

        /// <summary>그 레벨의 시야 반지름(칸).</summary>
        public int GetSight(int level)
        {
            int range = GetPowerRange(level);
            return sightBeyondPower > 0 && range > 0 ? Mathf.Max(sight, range + sightBeyondPower) : sight;
        }

        /// <summary>설치할 수 있는 곳이 따로 있으면 안내 문구. 빈 칸이면 어디든 되는 것은 빈 글자.</summary>
        public virtual string PlacementHint => "";

        /// <summary>벽처럼 받쳐 주는 설치물 위에 올려 놓을 수 있는지 여부.</summary>
        public virtual bool Mountable => false;
        /// <summary>위에 다른 설치물을 올릴 때의 높이. 0이면 올릴 수 없다.</summary>
        public virtual float MountHeight => 0f;

        /// <summary>그 칸의 땅에 놓을 수 있는지 확인한다. 기본은 빈 칸.</summary>
        public virtual bool FitsCell(BuildGrid grid, Vector2Int cell)
        {
            return grid.IsFree(cell);
        }

        /// <summary>지금 설치할 때 내야 하는 비용.</summary>
        public virtual List<ResourceAmount> GetCost(RunModifiers modifiers)
        {
            return new List<ResourceAmount>(cost);
        }

        /// <summary>설치 미리보기에 보여줄 범위 반경. 범위가 없으면 0.</summary>
        public virtual float GetRange(RunModifiers modifiers)
        {
            return 0f;
        }
    }
}
