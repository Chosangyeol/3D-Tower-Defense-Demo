using System;
using TowerDefense.Controls;
using TowerDefense.Effects;
using TowerDefense.Game;
using TowerDefense.Magic;
using TowerDefense.Options;
using TowerDefense.Saving;
using TowerDefense.World;
using UnityEngine;

namespace TowerDefense.Player
{
    /// <summary>
    /// 전투 모드의 이동·점프·시점(1·3인칭 공통, 카메라 위치는 PlayerView). 전투 모드에서만 입력을 받고, 중력은 항상 적용한다.
    /// 공격은 Magic 폴더의 PlayerSpellCaster가 맡는다. 공격하는 동안에는 서 있는다(보는 방향은 바꿀 수 있다).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonController : MonoBehaviour
    {
        [SerializeField] private GameInput input;
        [SerializeField] private GameModeController modeController;
        [SerializeField] private Transform head;
        [SerializeField] private GameSetup setup;
        [SerializeField] private RunModifiers modifiers;
        [Tooltip("느린 지형에서는 이동 속도가 줄어든다")]
        [SerializeField] private TerrainMap terrain;

        [Header("시점")]
        [Tooltip("감도 설정이 1배일 때 마우스 이동에 곱하는 값")]
        [SerializeField] private float lookSensitivity = 0.1f;
        [SerializeField] private float maxPitch = 85f;

        private PlayerStatsDefinition Stats => setup.Content.Player;
        private CharacterController controller;
        private float pitch;
        private float verticalVelocity;
        private PlayerSkills skills;
        private float standUntil;

        /// <summary>
        /// 공격하려고 멈춰 설 때마다 호출된다. 값은 휘두르는 순간까지의 시간과 동작 한 번의 시간(초)이다.
        /// </summary>
        public event Action<float, float> StoodToAttack;

        /// <summary>공격하느라 이동과 점프를 할 수 없는지 여부.</summary>
        public bool IsStanding => Time.time < standUntil
                                  || (skills != null && skills.Casting != null && skills.Casting.StandsStill);

        /// <summary>서 있기로 한 시간이 얼마나 남았는지(초). 스킬 시전은 치지 않는다.</summary>
        public float StandRemaining => standUntil - Time.time;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            skills = GetComponent<PlayerSkills>();
        }

        /// <summary>
        /// 마법을 쏘거나 겨누는 스킬을 쓸 때 잠시 멈춰 선다. 적어도 휘두르는 순간까지는 서 있는다.
        /// </summary>
        public void StandToAttack(float strikeSeconds, float motionSeconds)
        {
            KeepStanding(Time.time + Mathf.Max(Stats.CastStandSeconds, strikeSeconds));
            StoodToAttack?.Invoke(strikeSeconds, motionSeconds);
        }

        /// <summary>그때까지 서 있게 한다. 이미 더 오래 서 있기로 했으면 그대로 둔다.</summary>
        public void KeepStanding(float until)
        {
            standUntil = Mathf.Max(standUntil, until);
        }

        /// <summary>몸을 그 방향으로 돌리고 시선을 수평으로 맞춘다.</summary>
        public void Face(Vector3 direction)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) return;

            transform.rotation = Quaternion.LookRotation(direction);
            pitch = 0f;
            head.localRotation = Quaternion.identity;
        }

        /// <summary>위아래로 보는 각도를 적는다.</summary>
        public void Capture(PlayerState state)
        {
            state.pitch = pitch;
        }

        public void Restore(PlayerState state)
        {
            pitch = Mathf.Clamp(state.pitch, -maxPitch, maxPitch);
            head.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            verticalVelocity = 0f;
        }

        private void Update()
        {
            bool active = modeController.CurrentMode == GameMode.Combat;
            if (active) Look();
            Move(active);
        }

        private void Look()
        {
            // 커서가 잠기기 전의 마우스 이동은 무시한다
            if (Cursor.lockState != CursorLockMode.Locked) return;

            // 마우스 delta는 프레임당 이동량이라 deltaTime을 곱하지 않는다
            Vector2 delta = input.Look.ReadValue<Vector2>() * (lookSensitivity * UserSettings.LookSensitivity);
            transform.Rotate(0f, delta.x, 0f);
            float up = UserSettings.InvertY ? -delta.y : delta.y;
            pitch = Mathf.Clamp(pitch - up, -maxPitch, maxPitch);
            head.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        private void Move(bool active)
        {
            bool free = active && !IsStanding;
            Vector2 direction = free ? Vector2.ClampMagnitude(input.Move.ReadValue<Vector2>(), 1f) : Vector2.zero;
            float baseSpeed = input.Sprint.IsPressed() ? Stats.SprintSpeed : Stats.WalkSpeed;
            float speed = modifiers.Get(Stat.PlayerMoveSpeed, baseSpeed) * terrain.GetSpeedAt(transform.position);
            Vector3 velocity = transform.rotation * new Vector3(direction.x, 0f, direction.y) * speed;

            if (controller.isGrounded)
            {
                // 지면에 붙어 있도록 약한 하강 속도를 유지
                verticalVelocity = -2f;
                if (free && input.Jump.WasPressedThisFrame())
                {
                    verticalVelocity = Mathf.Sqrt(Mathf.Max(-2f * Stats.Gravity * Stats.JumpHeight, 0f));
                }
            }

            verticalVelocity += Stats.Gravity * Time.deltaTime;
            velocity.y = verticalVelocity;
            // 맵 밖에는 갈 수 없다. 바닥이 맵보다 조금 넓을 뿐이라 나가면 끝없이 떨어진다
            Vector3 step = velocity * Time.deltaTime;
            Vector3 next = terrain.Grid.ClampInside(transform.position + step, controller.radius);
            step.x = next.x - transform.position.x;
            step.z = next.z - transform.position.z;
            controller.Move(step);
        }
    }
}
