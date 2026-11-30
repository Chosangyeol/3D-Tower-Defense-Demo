using TowerDefense.Enemies;
using UnityEngine;

namespace TowerDefense.Augments
{
    /// <summary>떠도는 정예를 기지로 전진하기 전에 처치하면 증강을 고른다.</summary>
    [CreateAssetMenu(menuName = "Tower Defense/Augment Source/Elite", fileName = "EliteAugmentSource")]
    public class EliteAugmentSource : AugmentSource
    {
        public override AugmentSourceRuntime CreateRuntime(AugmentSystem system)
        {
            return new Runtime(this, system);
        }

        private sealed class Runtime : AugmentSourceRuntime
        {
            private readonly EliteAugmentSource data;

            public Runtime(EliteAugmentSource data, AugmentSystem system) : base(system)
            {
                this.data = data;
            }

            public override void OnEliteHunted(Enemy enemy)
            {
                System.RequestOffer(data.TierChances);
            }
        }
    }
}
