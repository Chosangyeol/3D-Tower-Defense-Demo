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
    /// 게임 모드가 없는 씬(시작 화면)에서는 공통 액션만 켠다.
    /// 선택 화면이 게임을 멈춘 동안에는 선택 액션(Choice 맵)만 켠다.
    /// 설정 화면에서 바꾼 키는 SaveBindings로 저장되며 다음 실행 때 다시 적용된다. 바꿀 수 있는 조작은 Keys이고,
    /// 같은 모드에서 이미 쓰는 키를 고르면 서로 바꾼다.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class GameInput : MonoBehaviour
    {
        private const string BindingsKey = "input.bindingOverrides";
        public const int SlotCount = 9;
        private const string Escape = "<Keyboard>/escape";

        /// <summary>설정 화면에서 키를 바꿀 수 있는 조작 하나.</summary>
        public class KeyEntry
        {
            internal KeyEntry(string group, string label, InputAction action, int binding)
            {
                Group = group;
                Label = label;
                Action = action;
                Binding = binding;
            }

            public string Group { get; }
            public string Label { get; }
            public InputAction Action { get; }
            public int Binding { get; }
            /// <summary>지금 키의 글자.</summary>
            public string Text => Action.GetBindingDisplayString(Binding);
        }

        // 바꿀 수 있는 조작: (묶음, 맵, 액션, 합친 입력의 한쪽, 이름)
        private static readonly (string group, string map, string action, string part, string label)[] Rebindable =
        {
            ("공통", "Global", "ToggleMode", null, "배치 ↔ 전투 전환"),
            ("공통", "Global", "Restart", null, "다시 시작 (결과 화면)"),
            ("배치 모드", "Build", "Pan", "up", "시점 위로"),
            ("배치 모드", "Build", "Pan", "down", "시점 아래로"),
            ("배치 모드", "Build", "Pan", "left", "시점 왼쪽으로"),
            ("배치 모드", "Build", "Pan", "right", "시점 오른쪽으로"),
            ("배치 모드", "Build", "Rotate", "negative", "시점 왼쪽 회전"),
            ("배치 모드", "Build", "Rotate", "positive", "시점 오른쪽 회전"),
            ("배치 모드", "Build", "CategoryBasic", null, "기본 분류"),
            ("배치 모드", "Build", "CategoryTower", null, "타워 분류"),
            ("배치 모드", "Build", "CategoryProduction", null, "생산 분류"),
            ("배치 모드", "Build", "CategorySpecial", null, "특수 분류"),
            ("배치 모드", "Build", "Slot1", null, "설치 칸 1"),
            ("배치 모드", "Build", "Slot2", null, "설치 칸 2"),
            ("배치 모드", "Build", "Slot3", null, "설치 칸 3"),
            ("배치 모드", "Build", "Slot4", null, "설치 칸 4"),
            ("배치 모드", "Build", "Slot5", null, "설치 칸 5"),
            ("배치 모드", "Build", "Slot6", null, "설치 칸 6"),
            ("배치 모드", "Build", "Slot7", null, "설치 칸 7"),
            ("배치 모드", "Build", "Slot8", null, "설치 칸 8"),
            ("배치 모드", "Build", "Slot9", null, "설치 칸 9"),
            ("배치 모드", "Build", "KeepPlacing", null, "연속 설치"),
            ("배치 모드", "Build", "Research", null, "연구"),
            ("배치 모드", "Build", "Jobs", null, "일자리"),
            ("배치 모드", "Build", "ToggleSpeed", null, "2배속"),
            ("배치 모드", "Build", "TogglePause", null, "일시정지"),
            ("전투 모드", "Combat", "Move", "up", "앞으로"),
            ("전투 모드", "Combat", "Move", "down", "뒤로"),
            ("전투 모드", "Combat", "Move", "left", "왼쪽으로"),
            ("전투 모드", "Combat", "Move", "right", "오른쪽으로"),
            ("전투 모드", "Combat", "Jump", null, "점프"),
            ("전투 모드", "Combat", "Sprint", null, "달리기"),
            ("전투 모드", "Combat", "Cast", null, "마법"),
            ("전투 모드", "Combat", "SkillOvercharge", null, "과충전"),
            ("전투 모드", "Combat", "SkillRepair", null, "긴급 수리"),
            ("전투 모드", "Combat", "SkillStasis", null, "정지장"),
            ("전투 모드", "Combat", "SkillBombard", null, "광역 폭격"),
            ("전투 모드", "Combat", "SkillDash", null, "돌진"),
            ("전투 모드", "Combat", "SkillRecall", null, "귀환"),
            ("증강 선택", "Choice", "Pick1", null, "첫 번째 후보"),
            ("증강 선택", "Choice", "Pick2", null, "두 번째 후보"),
            ("증강 선택", "Choice", "Pick3", null, "세 번째 후보"),
            ("증강 선택", "Choice", "Reroll", null, "다시 뽑기")
        };

        // 다른 조작이 가져갈 수 없는 고정된 입력
        private static readonly HashSet<string> Fixed = new HashSet<string>
        {
            "Global/Menu", "Build/Place", "Build/Cancel", "Build/Back", "Build/Zoom", "Combat/Look"
        };

        // 겹쳐도 되는 것: 화면의 포인터, 꺼 둔 제단의 키
        private static readonly HashSet<string> Ignored = new HashSet<string>
        {
            "Global/Point", "Global/Click", "Combat/Interact"
        };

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
        private readonly List<KeyEntry> keys = new List<KeyEntry>();
        private InputActionRebindingExtensions.RebindingOperation rebinding;

        /// <summary>선택 화면처럼 포인터와 클릭만 받는 상태인지 여부.</summary>
        public bool IsMenuOnly { get; private set; }

        /// <summary>키 설정 화면에서 바인딩을 바꿀 때 사용한다.</summary>
        public InputActionAsset Actions => actions;
        /// <summary>설정 화면에서 바꿀 수 있는 조작.</summary>
        public IReadOnlyList<KeyEntry> Keys => keys;
        /// <summary>새 키를 누르기를 기다리는 중인지 여부.</summary>
        public bool IsRebinding => rebinding != null;

        /// <summary>그 조작의 첫 번째 키의 글자.</summary>
        public string KeyText(InputAction action)
        {
            return action.GetBindingDisplayString(0);
        }

        /// <summary>
        /// 다음에 누르는 키로 바꾼다. ESC를 누르면 그만둔다.
        /// </summary>
        /// <param name="done">바꾼 뒤. 알릴 말이 없으면 null</param>
        /// <param name="canceled">그만뒀을 때</param>
        public void StartRebind(KeyEntry entry, System.Action<string> done, System.Action canceled)
        {
            CancelRebind();
            bool enabled = entry.Action.enabled;
            if (enabled) entry.Action.Disable();
            string chosen = null;

            void Finish()
            {
                rebinding?.Dispose();
                rebinding = null;
                if (enabled) entry.Action.Enable();
            }

            rebinding = entry.Action.PerformInteractiveRebinding(entry.Binding)
                .WithControlsExcluding("<Mouse>/position")
                .WithControlsExcluding("<Mouse>/delta")
                .WithControlsExcluding("<Mouse>/scroll")
                .WithCancelingThrough(Escape)
                .OnApplyBinding((_, path) => chosen = path)
                .OnComplete(_ =>
                {
                    Finish();
                    done?.Invoke(Rebind(entry, chosen));
                })
                .OnCancel(_ =>
                {
                    Finish();
                    canceled?.Invoke();
                });
            rebinding.Start();
        }

        public void CancelRebind()
        {
            rebinding?.Cancel();
        }

        /// <summary>
        /// 그 조작의 키를 바꾼다. 같은 모드의 다른 조작이 쓰는 키면 서로 바꾸고, 고정된 키면 바꾸지 않는다.
        /// </summary>
        /// <returns>알릴 말. 없으면 null</returns>
        public string Rebind(KeyEntry entry, string path)
        {
            InputBinding binding = entry.Action.bindings[entry.Binding];
            string old = binding.effectivePath;
            if (string.IsNullOrEmpty(path) || Same(old, path)) return null;

            string shown = InputControlPath.ToHumanReadableString(path,
                InputControlPath.HumanReadableStringOptions.OmitDevice);
            // 증강을 고를 때의 왼쪽 클릭은 카드를 누르는 데 쓴다
            bool choiceClick = entry.Action.actionMap == choiceMap && Same(path, "<Mouse>/leftButton");
            if (Same(path, Escape) || choiceClick) return $"{shown}은(는) 고정된 키라 쓸 수 없습니다";

            List<(InputAction action, int index)> taken = FindUsers(entry.Action.actionMap, path, entry.Action,
                entry.Binding);
            foreach ((InputAction action, int index) in taken)
            {
                if (Fixed.Contains($"{action.actionMap.name}/{action.name}"))
                {
                    return $"{shown}은(는) 고정된 키라 쓸 수 없습니다";
                }
                // 넘겨받는 쪽에서 예전 키가 또 겹치면 바꾸지 않는다
                foreach ((InputAction other, int at) in FindUsers(action.actionMap, old, action, index))
                {
                    bool swapping = (other == entry.Action && at == entry.Binding) || taken.Contains((other, at));
                    if (!swapping) return $"{shown}(으)로 바꾸면 다른 조작과 키가 겹칩니다";
                }
            }
            entry.Action.ApplyBindingOverride(entry.Binding, path);
            var names = new List<string>();
            foreach ((InputAction action, int index) in taken)
            {
                action.ApplyBindingOverride(index, old);
                KeyEntry listed = keys.Find(k => k.Action == action && k.Binding == index);
                names.Add(listed != null ? listed.Label : action.name);
            }
            SaveBindings();
            return names.Count > 0 ? $"'{string.Join(", ", names)}'와(과) 키를 서로 바꿨습니다" : null;
        }

        // 함께 켜지는 맵에서 그 키를 쓰는 입력
        private List<(InputAction, int)> FindUsers(InputActionMap map, string path, InputAction self, int selfIndex)
        {
            var result = new List<(InputAction, int)>();
            foreach (InputActionMap other in new[] { globalMap, buildMap, combatMap, choiceMap })
            {
                bool together = other == map || (map == globalMap && (other == buildMap || other == combatMap))
                                || (other == globalMap && (map == buildMap || map == combatMap));
                if (!together) continue;

                foreach (InputAction action in other.actions)
                {
                    if (Ignored.Contains($"{other.name}/{action.name}")) continue;

                    for (int i = 0; i < action.bindings.Count; i++)
                    {
                        if (action == self && i == selfIndex) continue;
                        if (!action.bindings[i].isComposite && Same(action.bindings[i].effectivePath, path))
                        {
                            result.Add((action, i));
                        }
                    }
                }
            }
            return result;
        }

        private static bool Same(string a, string b)
        {
            return string.Equals(a, b, System.StringComparison.OrdinalIgnoreCase);
        }

        private void BuildKeys()
        {
            keys.Clear();
            foreach ((string group, string map, string name, string part, string label) in Rebindable)
            {
                InputAction action = actions.FindActionMap(map, true).FindAction(name, true);
                for (int i = 0; i < action.bindings.Count; i++)
                {
                    InputBinding binding = action.bindings[i];
                    bool match = part != null ? binding.isPartOfComposite && binding.name == part
                        : !binding.isComposite && !binding.isPartOfComposite;
                    if (!match) continue;

                    keys.Add(new KeyEntry(group, label, action, i));
                    break;
                }
            }
        }

        // 공통
        public InputAction ToggleMode { get; private set; }
        public InputAction Restart { get; private set; }
        public InputAction Point { get; private set; }
        public InputAction Click { get; private set; }
        /// <summary>열린 것을 닫거나 메뉴를 연다. 선택 화면이 게임을 멈춘 동안에도 받는다.</summary>
        public InputAction Menu { get; private set; }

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
            Menu = globalMap.FindAction("Menu", true);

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

            BuildKeys();
            LoadBindings();
        }

        private void OnEnable()
        {
            globalMap.Enable();
            if (modeController != null) modeController.ModeChanged += ApplyMode;
        }

        private void Start()
        {
            if (modeController != null) ApplyMode(modeController.CurrentMode);
        }

        private void OnDisable()
        {
            if (modeController != null) modeController.ModeChanged -= ApplyMode;
            CancelRebind();
            globalMap.Disable();
            buildMap.Disable();
            combatMap.Disable();
            choiceMap.Disable();
        }

        /// <summary>
        /// 켜면 Point, Click, Menu와 선택 액션을 뺀 모든 액션을 끈다. 끄면 선택 액션을 끄고 지금 모드의 액션을 다시 켠다.
        /// </summary>
        public void SetMenuOnly(bool menuOnly)
        {
            if (IsMenuOnly == menuOnly) return;

            IsMenuOnly = menuOnly;
            foreach (InputAction action in new[] { ToggleMode, Restart })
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
