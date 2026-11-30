using TowerDefense.Effects;
using TowerDefense.Game;
using TowerDefense.Player;
using UnityEngine;

namespace TowerDefense.Magic
{
    /// <summary>
    /// 마법에 쓰는 마나. 배치·전투 모드와 관계없이 시간이 지나면 회복한다.
    /// </summary>
    public class PlayerMana : MonoBehaviour
    {
        [SerializeField] private GameSetup setup;
        [SerializeField] private RunModifiers modifiers;

        private PlayerStatsDefinition Stats => setup.Content.Player;
        public float Max => modifiers.Get(Stat.PlayerMaxMana, Stats.MaxMana);
        public float Current { get; private set; }

        private void Awake()
        {
            Current = Max;
        }

        private void Update()
        {
            float regen = modifiers.Get(Stat.PlayerManaRegen, Stats.ManaRegenPerSecond);
            Current = Mathf.Min(Current + regen * Time.deltaTime, Max);
        }

        /// <summary>마나를 가득 채운다.</summary>
        public void Refill()
        {
            Current = Max;
        }

        /// <summary>저장해 둔 마나로 맞춘다.</summary>
        public void Restore(float current)
        {
            Current = Mathf.Clamp(current, 0f, Max);
        }

        /// <summary>마나가 충분하면 소모하고 true를 돌려준다.</summary>
        public bool TrySpend(float amount)
        {
            if (amount < 0f || Current < amount) return false;

            Current -= amount;
            return true;
        }
    }
}
