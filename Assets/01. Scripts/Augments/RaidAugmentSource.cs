using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace TowerDefense.Augments
{
    /// <summary>정해진 번호의 대습격을 막으면 증강을 고른다. 마지막 대습격은 보스를 처치하는 순간 클리어라 나오지 않는다.</summary>
    [CreateAssetMenu(menuName = "Tower Defense/Augment Source/Raid", fileName = "RaidAugmentSource")]
    public class RaidAugmentSource : AugmentSource
    {
        [Tooltip("이 번호의 대습격을 막으면 증강이 나온다 (1부터)")]
        [FormerlySerializedAs("waves")]
        [SerializeField] private int[] raids = new int[0];

        public IReadOnlyList<int> Raids => raids;

        public override AugmentSourceRuntime CreateRuntime(AugmentSystem system)
        {
            return new Runtime(this, system);
        }

        private sealed class Runtime : AugmentSourceRuntime
        {
            private readonly RaidAugmentSource data;

            public Runtime(RaidAugmentSource data, AugmentSystem system) : base(system)
            {
                this.data = data;
            }

            public override void OnRaidCleared(int raid)
            {
                if (Array.IndexOf(data.raids, raid) >= 0) System.RequestOffer(data.TierChances);
            }
        }
    }
}
