using TowerDefense.Controls;
using TowerDefense.Effects;
using TowerDefense.Game;
using TowerDefense.Player;
using UnityEngine;

namespace TowerDefense.Magic
{
    /// <summary>
    /// 전투 모드에서 마법을 시전한다. 버튼을 누르고 있으면 일정 간격으로 계속 쏜다. 마나 소모는 마법 데이터를 따른다(기본 마법은 0).
    /// 시전을 시작하고 잠깐 뒤에 투사체가 그때 겨눈 곳으로 나간다(공격 동작의 휘두르는 순간). 그 사이에 전투 모드를
    /// 벗어나면 나가지 않으며, 마나는 시작할 때 쓴 것으로 남는다. 시간은 게임 시간이다.
    /// </summary>
    [RequireComponent(typeof(PlayerMana))]
    public class PlayerSpellCaster : MonoBehaviour
    {
        [SerializeField] private GameInput input;
        [SerializeField] private GameModeController modeController;
        [SerializeField] private PlayerView view;
        [SerializeField] private SpellDefinition spell;
        [SerializeField] private RunModifiers modifiers;

        // 누르고 있을 때 서기가 끊기지 않게 미리 잇는 여유(초)
        private const float StandMargin = 0.1f;

        private PlayerMana mana;
        private FirstPersonController movement;
        private float nextCastTime;
        // 시전을 시작했지만 아직 나가지 않은 투사체
        private SpellStats? pending;
        private float releaseTime;

        public SpellDefinition Spell => spell;
        public SpellStats Stats => SpellStats.From(spell, modifiers);

        private void Awake()
        {
            mana = GetComponent<PlayerMana>();
            movement = GetComponent<FirstPersonController>();
        }

        private void OnDisable()
        {
            pending = null;
        }

        private void Update()
        {
            if (modeController.CurrentMode != GameMode.Combat)
            {
                pending = null;
                return;
            }
            if (pending.HasValue && Time.time >= releaseTime) Release();
            // 커서가 풀린 상태의 클릭(창 선택 등)은 시전으로 보지 않는다
            if (Cursor.lockState != CursorLockMode.Locked) return;

            if (!input.Cast.IsPressed()) return;

            // 한 번 쏘면 잠깐만 선다. 계속 누르고 있고 다음 것을 쏠 마나가 있으면 사이에 움직이지 않고 이어 선다
            if (!TryCast() && Time.time < nextCastTime && movement.StandRemaining < StandMargin
                && mana.Current >= Stats.ManaCost)
            {
                movement.KeepStanding(nextCastTime + StandMargin);
            }
        }

        /// <summary>시전 간격이 지났고 마나가 충분하면 시전을 시작한다. 투사체는 잠깐 뒤에 나간다.</summary>
        public bool TryCast()
        {
            if (spell == null || spell.ProjectilePrefab == null) return false;
            SpellStats stats = Stats;
            if (Time.time < nextCastTime || !mana.TrySpend(stats.ManaCost)) return false;

            // 계속 쏠 때는 프레임 때문에 늦어진 만큼을 다음 간격에서 뺀다
            bool continuing = Time.time - nextCastTime <= Time.deltaTime;
            float start = continuing ? nextCastTime : Time.time;
            nextCastTime = start + stats.CastInterval;
            releaseTime = start + stats.CastDelay;
            pending = stats;
            movement.StandToAttack(stats.CastDelay, stats.CastInterval);
            return true;
        }

        private void Release()
        {
            SpellStats stats = pending.Value;
            pending = null;
            SpellProjectile projectile = Instantiate(spell.ProjectilePrefab, view.AimRay.origin, view.AimRotation);
            projectile.Initialize(transform, spell, stats, view.CastPoint);
        }
    }
}
