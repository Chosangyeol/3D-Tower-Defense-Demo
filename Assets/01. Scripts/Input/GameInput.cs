using TowerDefense.Game;
using TowerDefense.Magic;
using TowerDefense.Structures;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TowerDefense.Controls
{
    /// <summary>
    /// 게임의 모든 입력이 지나는 곳. 다른 컴포넌트는 키를 직접 읽지 않고 여기의 액션을 사용한다.
    /// 키 설정은 GameControls.inputactions에 있고, 게임 모드에 따라 배치·전투 액션을 켜고 끈다.
    /// 선택 화면이 게임을 멈춘 동안에는 선택 액션(Choice 맵)만 켠다.
    /// 설정 화면에서 바꾼 키는 SaveBindings로 저장되며 다음 실행 때 다시 적용된다.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class GameInput : MonoBehaviour
    {
        private const string BindingsKey = "input.bindingOverrides";
        public const int SlotCount = 9;

        [SerializeField] private InputActionAsset actions;
        [SerializeField] private GameModeController modeController;

        private InputActionMap globalMap;
        private InputActionMap buildMap;
        private InputActionMap combatMap;
        private InputActionMap choiceMap;
        private readonly InputAction[] picks = new InputAction[SlotCount];
        private readonly InputAction[] slots = new InputAction[SlotCount];
        private readonly InputAction[] categories = new InputAction[System.Enum.GetValues(typeof(BuildCategory)).Length];
        private readonly Dictionary<SkillKey, InputAction> skills = new Dictionary<SkillKey, InputAction>();

        /// <summary>선택 화면처럼 포인터와 클릭만 받는 상태인지 여부.</summary>
        public bool IsMenuOnly { get; private set; }

        /// <summary>키 설정 화면에서 바인딩을 바꿀 때 사용한다.</summary>
        public InputActionAsset Actions => actions;

        // 공통
        public InputAction ToggleMode { get; private set; }
        public InputAction Restart { get; private set; }
        public InputAction Point { get; private set; }
        public InputAction Click { get; private set; }
        public InputAction Constraints { get; private set; }

        // 배치 모드
        public InputAction Pan { get; private set; }
        public InputAction Rotate { get; private set; }
        public InputAction Zoom { get; private set; }
        public InputAction Place { get; private set; }
        /// <summary>설치 모드나 선택을 취소한다.</summary>
        public InputAction Cancel { get; private set; }
        /// <summary>누른 채 설치하면 설치 모드를 유지한다.</summary>
        public InputAction KeepPlacing { get; private set; }
        public InputAction Research { get; private set; }
        /// <summary>일자리 창을 여닫는다.</summary>
        public InputAction Jobs { get; private set; }
        public InputAction ToggleSpeed { get; private set; }
        /// <summary>일시정지하거나 다시 진행한다.</summary>
        public InputAction TogglePause { get; private set; }
        /// <summary>열려 있는 화면을 닫는다.</summary>
        public InputAction Back { get; private set; }

        // 전투 모드
        public InputAction Move { get; private set; }
        public InputAction Look { get; private set; }
        public InputAction Jump { get; private set; }
        public InputAction Sprint { get; private set; }
        public InputAction Cast { get; private set; }
        public InputAction Interact { get; private set; }

        // 선택 화면
        /// <summary>후보를 다시 뽑는다.</summary>
        public InputAction Reroll { get; private set; }

        /// <summary>선택 화면의 후보를 고른다. index는 0부터 SlotCount - 1까지.</summary>
        public InputAction Pick(int index)
        {
            return picks[index];
        }

        /// <summary>전투 모드의 지원 스킬.</summary>
        public InputAction Skill(SkillKey key)
        {
            return skills[key];
        }

        /// <summary>설치 목록의 분류를 펼치거나 접는다.</summary>
        public InputAction Category(BuildCategory category)
        {
            return categories[(int)category];
        }

        /// <summary>설치물 선택 칸. index는 0부터 SlotCount - 1까지.</summary>
        public InputAction Slot(int index)
        {
            return slots[index];
        }

        private void Awake()
        {
            globalMap = actions.FindActionMap("Global", true);
            buildMap = actions.FindActionMap("Build", true);
            combatMap = actions.FindActionMap("Combat", true);
            choiceMap = actions.FindActionMap("Choice", true);
            Reroll = choiceMap.FindAction("Reroll", true);
            for (int i = 0; i < SlotCount; i++)
            {
                picks[i] = choiceMap.FindAction($"Pick{i + 1}", true);
            }

            ToggleMode = globalMap.FindAction("ToggleMode", true);
            Restart = globalMap.FindAction("Restart", true);
            Point = globalMap.FindAction("Point", true);
            Click = globalMap.FindAction("Click", true);
            Constraints = globalMap.FindAction("Constraints", true);

            Pan = buildMap.FindAction("Pan", true);
            Rotate = buildMap.FindAction("Rotate", true);
            Zoom = buildMap.FindAction("Zoom", true);
            Place = buildMap.FindAction("Place", true);
            Cancel = buildMap.FindAction("Cancel", true);
            KeepPlacing = buildMap.FindAction("KeepPlacing", true);
            Research = buildMap.FindAction("Research", true);
            Jobs = buildMap.FindAction("Jobs", true);
            ToggleSpeed = buildMap.FindAction("ToggleSpeed", true);
            TogglePause = buildMap.FindAction("TogglePause", true);
            Back = buildMap.FindAction("Back", true);
            foreach (BuildCategory category in System.Enum.GetValues(typeof(BuildCategory)))
            {
                categories[(int)category] = buildMap.FindAction($"Category{category}", true);
            }
            for (int i = 0; i < SlotCount; i++)
            {
                slots[i] = buildMap.FindAction($"Slot{i + 1}", true);
            }

            Move = combatMap.FindAction("Move", true);
            Look = combatMap.FindAction("Look", true);
            Jump = combatMap.FindAction("Jump", true);
            Sprint = combatMap.FindAction("Sprint", true);
            Cast = combatMap.FindAction("Cast", true);
            Interact = combatMap.FindAction("Interact", true);
            foreach (SkillKey key in System.Enum.GetValues(typeof(SkillKey)))
            {
                skills[key] = combatMap.FindAction($"Skill{key}", true);
            }

            LoadBindings();
        }

        private void OnEnable()
        {
            globalMap.Enable();
            modeController.ModeChanged += ApplyMode;
        }

        private void Start()
        {
            ApplyMode(modeController.CurrentMode);
        }

        private void OnDisable()
        {
            modeController.ModeChanged -= ApplyMode;
            globalMap.Disable();
            buildMap.Disable();
            combatMap.Disable();
            choiceMap.Disable();
        }

        /// <summary>
        /// 켜면 Point, Click과 선택 액션을 뺀 모든 액션을 끈다. 끄면 선택 액션을 끄고 지금 모드의 액션을 다시 켠다.
        /// </summary>
        public void SetMenuOnly(bool menuOnly)
        {
            if (IsMenuOnly == menuOnly) return;

            IsMenuOnly = menuOnly;
            foreach (InputAction action in new[] { ToggleMode, Restart, Constraints })
            {
                if (menuOnly) action.Disable();
                else action.Enable();
            }
            ApplyMode(modeController.CurrentMode);
        }

        /// <summary>지금의 키 설정을 저장한다.</summary>
        public void SaveBindings()
        {
            PlayerPrefs.SetString(BindingsKey, actions.SaveBindingOverridesAsJson());
            PlayerPrefs.Save();
        }

        /// <summary>저장한 키 설정을 적용한다. 저장한 것이 없으면 기본 키를 쓴다.</summary>
        public void LoadBindings()
        {
            actions.RemoveAllBindingOverrides();
            string json = PlayerPrefs.GetString(BindingsKey, string.Empty);
            if (!string.IsNullOrEmpty(json)) actions.LoadBindingOverridesFromJson(json);
        }

        /// <summary>키 설정을 기본값으로 되돌리고 저장한 내용을 지운다.</summary>
        public void ResetBindings()
        {
            actions.RemoveAllBindingOverrides();
            PlayerPrefs.DeleteKey(BindingsKey);
            PlayerPrefs.Save();
        }

        private void ApplyMode(GameMode mode)
        {
            if (IsMenuOnly) choiceMap.Enable();
            else choiceMap.Disable();

            if (IsMenuOnly)
            {
                buildMap.Disable();
                combatMap.Disable();
            }
            else if (mode == GameMode.Build)
            {
                combatMap.Disable();
                buildMap.Enable();
            }
            else
            {
                buildMap.Disable();
                combatMap.Enable();
            }
        }
    }
}
