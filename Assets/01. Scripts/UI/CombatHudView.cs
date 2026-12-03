using System.Collections.Generic;
using TowerDefense.Augments;
using TowerDefense.Controls;
using TowerDefense.Economy;
using TowerDefense.Game;
using TowerDefense.Magic;
using TowerDefense.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace TowerDefense.UI
{
    /// <summary>
    /// 전투 모드에만 보이는 화면: 조준점, 맞은 직후의 붉은 가장자리, 아래 가운데의 스킬 칸과 체력·마나, 조준점 아래의
    /// 시전 진행·쓰지 못한 이유·제단 안내. 스킬 칸은 플레이어의 스킬 목록만큼 만들고 넘치면 줄을 바꾼다.
    /// 전투에만 쓰는 화면을 더할 때는 Hud.uxml의 combat 안에 자리를 만든다(양쪽 아래 구석 combat-left·combat-right는
    /// 비워 두었다). 커서를 잠그고 쓰는 화면이라 누를 수 있는 것은 없다.
    /// </summary>
    public class CombatHudView : MonoBehaviour
    {
        // 맞은 직후 화면 가장자리를 붉게 하는 시간(게임 시간)과 가장 진할 때의 정도
        private const float FlashSeconds = 0.4f;
        private const float FlashOpacity = 0.7f;
        // 재사용 시간이 끝난 칸이 반짝이는 시간
        private const long FlashSkillMs = 200;

        private class Slot
        {
            public SkillDefinition Skill;
            public VisualElement Root;
            public VisualElement Cooldown;
            public Label Key;
            public Label State;
            public bool WasCooling;
        }

        [SerializeField] private HudRoot hud;
        [SerializeField] private GameInput input;
        [SerializeField] private GameModeController modeController;
        [SerializeField] private MatchController match;
        [SerializeField] private PlayerLife life;
        [SerializeField] private PlayerMana mana;
        [SerializeField] private PlayerSkills skills;
        [SerializeField] private PlayerAltarUser altarUser;

        private readonly List<Slot> slots = new List<Slot>();
        private VisualElement combat;
        private VisualElement flash;
        private VisualElement healthFill;
        private Label health;
        private VisualElement manaFill;
        private Label manaText;
        private VisualElement cast;
        private Label castText;
        private VisualElement castFill;
        private Label notice;
        private VisualElement altar;
        private Label altarText;
        private VisualElement altarFill;

        /// <summary>그 스킬의 칸. 목록에 없으면 null.</summary>
        public VisualElement GetSlot(SkillDefinition skill)
        {
            return slots.Find(slot => slot.Skill == skill)?.Root;
        }

        private void Start()
        {
            combat = hud.Find("combat");
            flash = hud.Find("combat-flash");
            healthFill = hud.Find("health-fill");
            health = hud.Find<Label>("health-text");
            manaFill = hud.Find("mana-fill");
            manaText = hud.Find<Label>("mana-text");
            cast = hud.Find("cast");
            castText = hud.Find<Label>("cast-text");
            castFill = hud.Find("cast-fill");
            notice = hud.Find<Label>("skill-notice");
            altar = hud.Find("altar");
            altarText = hud.Find<Label>("altar-text");
            altarFill = hud.Find("altar-fill");

            VisualElement bar = hud.Find("skill-bar");
            foreach (SkillDefinition skill in skills.Skills)
            {
                if (skill == null) continue;

                Slot slot = CreateSlot(skill);
                slots.Add(slot);
                bar.Add(slot.Root);
            }
        }

        private void LateUpdate()
        {
            bool shown = modeController.CurrentMode == GameMode.Combat && match.Result == MatchResult.InProgress
                         && !life.IsDead;
            HudRoot.Show(combat, shown);
            if (!shown) return;

            flash.style.opacity = FlashOpacity * Mathf.Clamp01((FlashSeconds - life.TimeSinceHit) / FlashSeconds);
            Fill(healthFill, life.Health.Current / life.Health.Max);
            health.text = $"체력 {Mathf.CeilToInt(life.Health.Current)}/{life.Health.Max:0}";
            Fill(manaFill, mana.Current / mana.Max);
            manaText.text = $"마나 {Mathf.FloorToInt(mana.Current)}/{mana.Max:0}";
            foreach (Slot slot in slots) Refresh(slot);
            RefreshCast();
            RefreshAltar();
        }

        private void RefreshCast()
        {
            HudRoot.Show(cast, skills.Casting != null);
            if (skills.Casting != null)
            {
                castText.text = $"{skills.Casting.DisplayName} 시전 중";
                Fill(castFill, skills.CastProgress);
            }
            string message = skills.Notice;
            HudRoot.Show(notice, message != null);
            if (message != null) notice.text = message;
        }

        // 조준한 제단의 비용 안내와 구매 진행도
        private void RefreshAltar()
        {
            AugmentAltar target = altarUser.Target;
            HudRoot.Show(altar, target != null);
            if (target == null) return;

            string cost = ResourceAmount.Describe(target.GetCost());
            altarText.text = !target.HasStock ? "제단: 얻을 수 있는 증강이 없습니다"
                : target.CanPurchase ? $"{input.Interact.GetBindingDisplayString()} 길게: 증강 구매 ({cost})"
                : $"제단: 자원 부족 ({cost})";
            Fill(altarFill, altarUser.Progress);
        }

        private Slot CreateSlot(SkillDefinition skill)
        {
            var slot = new Slot
            {
                Skill = skill,
                Root = new VisualElement { pickingMode = PickingMode.Ignore },
                Cooldown = new VisualElement { pickingMode = PickingMode.Ignore },
                Key = CreateLabel("skill__key"),
                State = CreateLabel("skill__state")
            };
            slot.Root.AddToClassList("skill");
            slot.Cooldown.AddToClassList("skill__cooldown");
            Label title = CreateLabel("skill__name");
            title.text = skill.DisplayName;
            title.AddToClassList("bold");
            slot.Root.Add(slot.Cooldown);
            slot.Root.Add(slot.Key);
            slot.Root.Add(title);
            slot.Root.Add(slot.State);
            return slot;
        }

        private void Refresh(Slot slot)
        {
            SkillDefinition skill = slot.Skill;
            bool unlocked = skills.IsUnlocked(skill);
            float cooldown = skills.GetCooldown(skill);
            slot.Root.EnableInClassList("skill--active", skills.Holding == skill || skills.Casting == skill);
            slot.Root.EnableInClassList("skill--locked", !unlocked);
            slot.Root.EnableInClassList("skill--cooling", unlocked && cooldown > 0f);
            Flash(slot, unlocked && cooldown > 0f);
            // 남은 재사용 시간만큼 아래에서부터 덮는다
            float covered = unlocked && skill.Cooldown > 0f ? Mathf.Clamp01(cooldown / skill.Cooldown) : 0f;
            slot.Cooldown.style.height = Length.Percent(100f * covered);
            slot.Key.text = input.Skill(skill.Key).GetBindingDisplayString();
            slot.State.text = !unlocked ? "잠김"
                : cooldown > 0f ? $"{Mathf.CeilToInt(cooldown)}초"
                : skill.IsHeld ? $"마나 {skill.ManaCost:0}/초"
                : skill.ManaCost > 0f ? $"마나 {skill.ManaCost:0}"
                : "준비";
        }

        // 재사용 시간이 끝나는 순간에 잠깐 반짝인다
        private static void Flash(Slot slot, bool cooling)
        {
            bool ready = slot.WasCooling && !cooling;
            slot.WasCooling = cooling;
            if (!ready) return;

            slot.Root.AddToClassList("skill--flash");
            slot.Root.schedule.Execute(() => slot.Root.RemoveFromClassList("skill--flash")).StartingIn(FlashSkillMs);
        }

        private static Label CreateLabel(string style)
        {
            var label = new Label { pickingMode = PickingMode.Ignore };
            label.AddToClassList("text");
            label.AddToClassList(style);
            return label;
        }

        private static void Fill(VisualElement fill, float ratio)
        {
            fill.style.width = Length.Percent(100f * Mathf.Clamp01(ratio));
        }
    }
}
