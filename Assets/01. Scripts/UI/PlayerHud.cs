using TowerDefense.Controls;
using TowerDefense.Game;
using TowerDefense.Magic;
using TowerDefense.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TowerDefense.UI
{
    /// <summary>
    /// 프로토타입용 임시 플레이어 화면. 전투 모드에서는 체력, 스킬, 시전 진행을 보여주고, 배치 모드에서는 몸이
    /// 공격받으면 알린다. 쓰러지면 두 모드에서 되살아나기까지의 시간을 보여준다. 정식 UI가 생기면 교체한다.
    /// </summary>
    public class PlayerHud : MonoBehaviour
    {
        private const float BarWidth = 260f;
        private const float BarHeight = 24f;
        private const float SkillWidth = 108f;
        private const float SkillHeight = 46f;
        private const float SkillGap = 4f;
        // 맞은 뒤 이 시간(게임 시간, 초) 동안 알린다
        private const float AlertSeconds = 3f;
        // 맞은 직후 화면 가장자리를 붉게 하는 시간
        private const float FlashSeconds = 0.4f;
        private const float FlashWidth = 14f;
        private const float NoticeSeconds = 2f;

        [SerializeField] private GameInput input;
        [SerializeField] private GameModeController modeController;
        [SerializeField] private MatchController match;
        [SerializeField] private PlayerLife life;
        [SerializeField] private PlayerSkills skills;
        [SerializeField] private BuildBar buildBar;

        private GUIStyle center;
        private GUIStyle small;
        private GUIStyle banner;
        private float lockedUntil;

        /// <summary>배치 모드에서 보여주는 피격 알림. 알릴 것이 없으면 null.</summary>
        public string Alert => modeController.CurrentMode == GameMode.Build && !life.IsDead
                               && life.TimeSinceHit < AlertSeconds
            ? $"플레이어가 공격받고 있습니다 · 체력 {Mathf.CeilToInt(life.Health.Current)}/{life.Health.Max:0}"
            : null;

        /// <summary>쓰러진 동안 보여주는 글자. 살아 있으면 null.</summary>
        public string DeathMessage => life.IsDead
            ? $"쓰러졌습니다 · {Mathf.CeilToInt(life.RespawnRemaining)}초 뒤 기지에서 부활"
            : null;

        private void OnEnable()
        {
            input.ToggleMode.performed += OnToggleMode;
        }

        private void OnDisable()
        {
            input.ToggleMode.performed -= OnToggleMode;
        }

        private void OnToggleMode(InputAction.CallbackContext context)
        {
            if (life.IsDead) lockedUntil = Time.unscaledTime + NoticeSeconds;
        }

        private void OnGUI()
        {
            if (match.Result != MatchResult.InProgress) return;

            EnsureStyles();
            if (life.IsDead)
            {
                DrawBanner(new Rect(0f, Screen.height * 0.28f, Screen.width, 40f), DeathMessage);
                if (Time.unscaledTime < lockedUntil)
                {
                    DrawBanner(new Rect(0f, Screen.height * 0.28f + 46f, Screen.width, 30f),
                        "부활한 뒤에 전투 모드로 바꿀 수 있습니다");
                }
                return;
            }

            if (modeController.CurrentMode == GameMode.Build)
            {
                string alert = Alert;
                if (alert != null) DrawBanner(new Rect(0f, buildBar.Top - 76f, Screen.width, 30f), alert);
                return;
            }

            DrawFlash();
            DrawHealth();
            DrawSkills();
            DrawCast();
        }

        private void DrawBanner(Rect area, string message)
        {
            float width = banner.CalcSize(new GUIContent(message)).x + 32f;
            var box = new Rect(area.x + (area.width - width) * 0.5f, area.y, width, area.height);
            Fill(box, new Color(0.35f, 0.05f, 0.05f, 0.9f));
            GUI.Label(box, message, banner);
        }

        private void DrawFlash()
        {
            float left = FlashSeconds - life.TimeSinceHit;
            if (left <= 0f) return;

            var color = new Color(0.9f, 0.1f, 0.05f, 0.7f * left / FlashSeconds);
            Fill(new Rect(0f, 0f, Screen.width, FlashWidth), color);
            Fill(new Rect(0f, Screen.height - FlashWidth, Screen.width, FlashWidth), color);
            Fill(new Rect(0f, FlashWidth, FlashWidth, Screen.height - FlashWidth * 2f), color);
            Fill(new Rect(Screen.width - FlashWidth, FlashWidth, FlashWidth, Screen.height - FlashWidth * 2f), color);
        }

        // 마나 막대의 위에 둔다
        private void DrawHealth()
        {
            var area = new Rect((Screen.width - BarWidth) * 0.5f, Screen.height - 68f, BarWidth, BarHeight);
            GUI.Box(area, GUIContent.none);
            float fill = life.Health.Current / life.Health.Max;
            Fill(new Rect(area.x + 2f, area.y + 2f, (area.width - 4f) * fill, area.height - 4f),
                new Color(0.8f, 0.2f, 0.2f));
            GUI.Label(area, $"체력 {Mathf.CeilToInt(life.Health.Current)}/{life.Health.Max:0}", center);
        }

        private void DrawSkills()
        {
            int count = skills.Skills.Count;
            float width = SkillWidth * count + SkillGap * Mathf.Max(count - 1, 0);
            float x = (Screen.width - width) * 0.5f;
            float y = Screen.height - 68f - SkillHeight - 8f;
            foreach (SkillDefinition skill in skills.Skills)
            {
                if (skill == null) continue;

                var area = new Rect(x, y, SkillWidth, SkillHeight);
                x += SkillWidth + SkillGap;

                bool unlocked = skills.IsUnlocked(skill);
                float cooldown = skills.GetCooldown(skill);
                bool active = skills.Holding == skill || skills.Casting == skill;
                Fill(area, active ? new Color(0.25f, 0.55f, 1f, 0.6f) : new Color(0.06f, 0.07f, 0.09f, 0.8f));

                Color previous = GUI.color;
                if (!unlocked || cooldown > 0f) GUI.color = new Color(1f, 1f, 1f, 0.5f);
                string key = input.Skill(skill.Key).GetBindingDisplayString();
                GUI.Label(new Rect(area.x, area.y + 3f, area.width, 20f), $"[{key}] {skill.DisplayName}", center);
                string state = !unlocked ? "잠김"
                    : cooldown > 0f ? $"{Mathf.CeilToInt(cooldown)}초"
                    : skill.IsHeld ? $"마나 {skill.ManaCost:0}/초"
                    : skill.ManaCost > 0f ? $"마나 {skill.ManaCost:0}"
                    : "준비";
                GUI.Label(new Rect(area.x, area.y + 24f, area.width, 18f), state, small);
                GUI.color = previous;
            }
        }

        // 조준점 아래에 시전 진행과 쓰지 못한 이유를 보여준다
        private void DrawCast()
        {
            float y = Screen.height * 0.5f + 62f;
            if (skills.Casting != null)
            {
                var area = new Rect((Screen.width - BarWidth) * 0.5f, y, BarWidth, BarHeight);
                GUI.Box(area, GUIContent.none);
                Fill(new Rect(area.x + 2f, area.y + 2f, (area.width - 4f) * skills.CastProgress, area.height - 4f),
                    new Color(0.25f, 0.55f, 1f));
                GUI.Label(area, $"{skills.Casting.DisplayName} 시전 중", center);
                y += BarHeight + 4f;
            }
            if (skills.Notice != null) GUI.Label(new Rect(0f, y, Screen.width, 20f), skills.Notice, center);
        }

        private void EnsureStyles()
        {
            if (center != null) return;

            center = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = false };
            small = new GUIStyle(center) { fontSize = 11 };
            banner = new GUIStyle(center) { fontSize = 16, fontStyle = FontStyle.Bold };
        }

        private static void Fill(Rect area, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = previous;
        }
    }
}
