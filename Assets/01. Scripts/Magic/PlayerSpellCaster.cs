using TowerDefense.Controls;
using TowerDefense.Effects;
using TowerDefense.Game;
using TowerDefense.Player;
using UnityEngine;

namespace TowerDefense.Magic
{
    /// <summary>
    /// 전투 모드에서 마법을 시전한다. 버튼을 누르고 있으면 일정 간격으로 계속 쏘며, 마나를 소모한다.
    /// </summary>
    [RequireComponent(typeof(PlayerMana))]
    public class PlayerSpellCaster : MonoBehaviour
    {
        [SerializeField] private GameInput input;
        [SerializeField] private GameModeController modeController;
        [SerializeField] private PlayerView view;
        [SerializeField] private SpellDefinition spell;
        [SerializeField] private RunModifiers modifiers;

        private PlayerMana mana;
        private FirstPersonController movement;
        private float nextCastTime;

        public SpellDefinition Spell => spell;

        private void Awake()
        {
            mana = GetComponent<PlayerMana>();
            movement = GetComponent<FirstPersonController>();
        }

        private void Update()
        {
            if (modeController.CurrentMode != GameMode.Combat) return;
            // 커서가 풀린 상태의 클릭(창 선택 등)은 시전으로 보지 않는다
            if (Cursor.lockState != CursorLockMode.Locked) return;

            if (input.Cast.IsPressed()) TryCast();
        }

        /// <summary>시전 간격이 지났고 마나가 충분하면 조준 방향으로 투사체를 쏜다.</summary>
        public bool TryCast()
        {
            if (spell == null || spell.ProjectilePrefab == null) return false;
            SpellStats stats = SpellStats.From(spell, modifiers);
            if (Time.time < nextCastTime || !mana.TrySpend(stats.ManaCost)) return false;

            // 계속 쏠 때는 프레임 때문에 늦어진 만큼을 다음 간격에서 뺀다
            bool continuing = Time.time - nextCastTime <= Time.deltaTime;
            nextCastTime = (continuing ? nextCastTime : Time.time) + stats.CastInterval;
            SpellProjectile projectile = Instantiate(spell.ProjectilePrefab, view.AimRay.origin, view.AimRotation);
            projectile.Initialize(transform, spell, stats, view.CastPoint);
            movement.StandToAttack();
            return true;
        }
    }
}
