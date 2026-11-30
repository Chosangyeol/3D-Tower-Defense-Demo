using TowerDefense.Controls;
using TowerDefense.Game;
using TowerDefense.Options;
using TowerDefense.Saving;
using UnityEngine;

namespace TowerDefense.CameraSystem
{
    /// <summary>
    /// 탑뷰 카메라 리그. 리그(이 오브젝트)는 지면 위의 초점을 이동·회전하고,
    /// 자식 카메라는 거리와 각도만큼 떨어져 초점을 바라본다.
    /// </summary>
    public class TopDownCameraController : MonoBehaviour
    {
        // 시작·끊김 직후의 큰 프레임 시간으로 카메라가 튀지 않게 한다
        private const float MaxDeltaTime = 0.05f;

        [SerializeField] private GameInput input;
        [SerializeField] private GameModeController modeController;
        [SerializeField] private Transform cameraTransform;

        [Header("이동")]
        [SerializeField] private float panSpeed = 18f;
        [SerializeField] private bool edgeScroll = true;
        [SerializeField] private float edgeSize = 12f;
        [SerializeField] private Vector2 panLimit = new Vector2(20f, 20f);

        [Header("줌")]
        [SerializeField] private float distance = 28f;
        [SerializeField] private float minDistance = 12f;
        [SerializeField] private float maxDistance = 45f;
        [SerializeField] private float zoomStep = 3f;
        [SerializeField, Range(30f, 90f)] private float pitch = 60f;

        [Header("회전")]
        [SerializeField] private float rotateSpeed = 90f;

        // 마우스가 화면 안쪽에 한 번 들어온 뒤에만 가장자리 스크롤을 켠다.
        // 플레이 시작 직후의 마우스 위치 (0,0)을 가장자리로 오인하지 않기 위해서다
        private bool edgeArmed;

        /// <summary>
        /// 켜면 키, 휠, 화면 가장자리로 움직이지 않는다. 연구 화면처럼 맵을 가리는 화면이 열린 동안 쓴다.
        /// </summary>
        public bool Locked { get; set; }

        /// <summary>지금 바라보는 지면 위의 지점.</summary>
        public Vector3 FocusPoint => transform.position;

        /// <summary>바라보는 지점을 옮긴다. 이동 범위를 벗어나지 않는다.</summary>
        public void Focus(Vector3 point)
        {
            transform.position = new Vector3(Mathf.Clamp(point.x, -panLimit.x, panLimit.x), transform.position.y,
                Mathf.Clamp(point.z, -panLimit.y, panLimit.y));
        }

        /// <summary>보고 있는 곳, 방향, 거리를 적는다.</summary>
        public void Capture(CameraState state)
        {
            state.focus = transform.position;
            state.yaw = transform.eulerAngles.y;
            state.distance = distance;
        }

        public void Restore(CameraState state)
        {
            transform.rotation = Quaternion.Euler(0f, state.yaw, 0f);
            Focus(state.focus);
            distance = Mathf.Clamp(state.distance, minDistance, maxDistance);
            ApplyCameraOffset();
        }

        private void OnEnable()
        {
            edgeArmed = false;
            ApplyCameraOffset();
        }

        private void Update()
        {
            // 가장자리 스크롤은 포인터만으로 움직이므로 선택 화면에서는 따로 막는다
            if (modeController.CurrentMode != GameMode.Build || input.IsMenuOnly || Locked) return;

            float deltaTime = Mathf.Min(Time.unscaledDeltaTime, MaxDeltaTime);
            Rotate(deltaTime);
            Pan(deltaTime);
            Zoom();
            ApplyCameraOffset();
        }

        private void Rotate(float deltaTime)
        {
            float value = input.Rotate.ReadValue<float>();
            transform.Rotate(0f, value * rotateSpeed * deltaTime, 0f, Space.World);
        }

        private void Pan(float deltaTime)
        {
            Vector2 direction = input.Pan.ReadValue<Vector2>();
            if (edgeScroll && UserSettings.EdgeScroll) direction += ReadEdgeInput();
            direction = Vector2.ClampMagnitude(direction, 1f);

            // 멀리서 볼수록 빠르게 이동
            float speed = panSpeed * UserSettings.PanSpeed * (distance / maxDistance + 0.5f);
            Vector3 position = transform.position + transform.rotation * new Vector3(direction.x, 0f, direction.y) * (speed * deltaTime);
            position.x = Mathf.Clamp(position.x, -panLimit.x, panLimit.x);
            position.z = Mathf.Clamp(position.z, -panLimit.y, panLimit.y);
            transform.position = position;
        }

        private Vector2 ReadEdgeInput()
        {
            Vector2 pointer = input.Point.ReadValue<Vector2>();
            bool outside = pointer.x < 0f || pointer.y < 0f || pointer.x > Screen.width || pointer.y > Screen.height;
            if (outside || !Application.isFocused)
            {
                edgeArmed = false;
                return Vector2.zero;
            }

            Vector2 result = Vector2.zero;
            if (pointer.x <= edgeSize) result.x = -1f;
            else if (pointer.x >= Screen.width - edgeSize) result.x = 1f;
            if (pointer.y <= edgeSize) result.y = -1f;
            else if (pointer.y >= Screen.height - edgeSize) result.y = 1f;

            if (result == Vector2.zero) edgeArmed = true;
            return edgeArmed ? result : Vector2.zero;
        }

        private void Zoom()
        {
            // 휠 값의 크기는 설정에 따라 달라서 방향만 사용한다
            float scroll = input.Zoom.ReadValue<float>();
            if (Mathf.Approximately(scroll, 0f)) return;

            distance = Mathf.Clamp(distance - Mathf.Sign(scroll) * zoomStep, minDistance, maxDistance);
        }

        private void ApplyCameraOffset()
        {
            if (cameraTransform == null) return;

            Quaternion rotation = Quaternion.Euler(pitch, 0f, 0f);
            cameraTransform.localRotation = rotation;
            cameraTransform.localPosition = rotation * new Vector3(0f, 0f, -distance);
        }
    }
}
