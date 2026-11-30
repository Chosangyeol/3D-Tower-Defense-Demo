using TowerDefense.Controls;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TowerDefense.Game
{
    /// <summary>
    /// 탑뷰에서만 게임을 2배속으로 돌리거나 일시정지한다. 전투 모드에서는 1배속이 되며, 일시정지는 풀리고
    /// 고른 배속은 탑뷰로 돌아오면 다시 적용된다. 일시정지한 동안에도 설치와 관리는 할 수 있다.
    /// 선택 화면으로 멈추거나 판이 끝난 동안에는 시간을 건드리지 않는다.
    /// </summary>
    public class GameSpeed : MonoBehaviour
    {
        private const float FastScale = 2f;

        [SerializeField] private GameInput input;
        [SerializeField] private GameModeController modeController;
        [SerializeField] private GamePause pause;
        [SerializeField] private MatchController match;

        /// <summary>탑뷰에서 2배속을 쓰도록 골랐는지 여부.</summary>
        public bool IsFast { get; private set; }
        /// <summary>플레이어가 일시정지했는지 여부. 선택 화면이 멈춘 것은 GamePause가 맡는다.</summary>
        public bool IsStopped { get; private set; }

        private bool CanChangeTime => !pause.IsPaused && match.Result == MatchResult.InProgress;

        /// <summary>1배속과 2배속을 바꾼다. 탑뷰에서만 바꿀 수 있다.</summary>
        public bool Toggle()
        {
            if (modeController.CurrentMode != GameMode.Build || !CanChangeTime) return false;

            IsFast = !IsFast;
            Apply();
            return true;
        }

        /// <summary>일시정지하거나 다시 진행한다. 탑뷰에서만 바꿀 수 있다.</summary>
        public bool ToggleStop()
        {
            if (modeController.CurrentMode != GameMode.Build || !CanChangeTime) return false;

            IsStopped = !IsStopped;
            Apply();
            return true;
        }

        /// <summary>저장한 배속을 되살리고, 필요하면 일시정지한다.</summary>
        public void Restore(bool fast, bool stopped)
        {
            IsFast = fast;
            IsStopped = stopped;
            Apply();
        }

        private void OnEnable()
        {
            input.TogglePause.performed += OnTogglePause;
            input.ToggleSpeed.performed += OnToggle;
            modeController.ModeChanged += OnModeChanged;
        }

        private void OnDisable()
        {
            input.TogglePause.performed -= OnTogglePause;
            input.ToggleSpeed.performed -= OnToggle;
            modeController.ModeChanged -= OnModeChanged;
        }

        private void OnToggle(InputAction.CallbackContext context)
        {
            Toggle();
        }

        private void OnTogglePause(InputAction.CallbackContext context)
        {
            ToggleStop();
        }

        private void OnModeChanged(GameMode mode)
        {
            if (mode != GameMode.Build) IsStopped = false;
            Apply();
        }

        private void Apply()
        {
            if (!CanChangeTime) return;

            bool build = modeController.CurrentMode == GameMode.Build;
            Time.timeScale = build && IsStopped ? 0f : build && IsFast ? FastScale : 1f;
        }
    }
}
