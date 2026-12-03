using TowerDefense.Enemies;
using TowerDefense.Game;
using TowerDefense.Options;
using UnityEngine;

namespace TowerDefense.Player
{
    /// <summary>
    /// 전투 모드의 시점(1인칭 또는 뒤에서 보는 3인칭, 개인 설정)과 조준선. 전투 카메라를 머리에 두거나 뒤에 두고,
    /// 카메라가 머리 가까이에 있으면 몸을 감춘다. 마법·스킬·제단은 화면 가운데를 지나는 AimRay를 따른다.
    /// 3인칭의 카메라는 머리에서 뒤쪽 위로 뻗은 자리에 있고, 막히면 그 선을 따라 머리 쪽으로 당겨진다. 조준선은
    /// 카메라와 같은 높이로 머리 위를 지나며 당겨진 만큼 낮아져, 늘 화면 가운데와 같다.
    /// </summary>
    // 카메라를 쓰는 CinemachineBrain보다 먼저 옮긴다
    [DefaultExecutionOrder(-100)]
    public class PlayerView : MonoBehaviour
    {
        // 카메라가 벽에 파묻히지 않게 두는 여유
        private const float CameraRadius = 0.25f;
        // 카메라가 머리에서 이보다 가까우면 몸이 화면을 가리므로 감춘다
        private const float HideDistance = 1.5f;
        // 막힌 것이 치워진 뒤 카메라가 물러나는 속도 (m/s)
        private const float ReturnSpeed = 12f;

        private static readonly RaycastHit[] hits = new RaycastHit[32];

        [SerializeField] private Transform head;
        [Tooltip("머리의 자식인 전투 모드 가상 카메라")]
        [SerializeField] private Transform combatCamera;
        [SerializeField] private Camera viewCamera;
        [SerializeField] private GameModeController modeController;
        [Tooltip("1인칭에서 감추는 몸의 모형")]
        [SerializeField] private GameObject body;

        [Tooltip("충돌체가 없지만 카메라를 막는 것 (기지)")]
        [SerializeField] private Renderer[] blockers;

        [Header("3인칭")]
        [Tooltip("조준선에서 카메라까지의 뒤쪽 거리")]
        [SerializeField, Min(0f)] private float distance = 5.5f;
        [Tooltip("카메라와 조준선이 머리보다 높은 정도")]
        [SerializeField, Min(0f)] private float height = 1.1f;
        [Tooltip("마법 투사체의 모형이 출발하는 곳 (몸의 기준점에서)")]
        [SerializeField] private Vector3 castPoint = new Vector3(0.35f, 1.2f, 0.6f);

        private Renderer[] bodyRenderers;
        private bool bodyHidden;
        // 뒤로 뻗은 정도. 1이면 정한 거리, 0이면 머리
        private float arm = 1f;

        public bool IsFirstPerson => UserSettings.FirstPerson;

        /// <summary>화면 가운데를 지나는 조준선. 머리 높이에서 시작해, 카메라와 몸 사이의 것은 맞지 않는다.</summary>
        public Ray AimRay => new Ray(head.position + head.up * AimHeight, head.forward);

        public Quaternion AimRotation => head.rotation;

        /// <summary>조준선이 머리보다 높은 만큼 늘어나는 닿는 거리.</summary>
        public float ReachBonus => AimHeight;

        private float AimHeight => IsFirstPerson ? 0f : height * arm;

        /// <summary>3인칭에서 마법의 모형이 출발할 곳. 1인칭이면 없다(투사체의 기본 위치를 쓴다).</summary>
        public Vector3? CastPoint => IsFirstPerson ? (Vector3?)null : transform.TransformPoint(castPoint);

        private void Start()
        {
            // 모형은 Awake에서 붙으므로 여기서 모은다
            bodyRenderers = body != null ? body.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
        }

        private void LateUpdate()
        {
            PlaceCamera();
            bool hide = modeController.CurrentMode == GameMode.Combat
                        && (viewCamera.transform.position - head.position).sqrMagnitude < HideDistance * HideDistance;
            if (hide == bodyHidden) return;

            bodyHidden = hide;
            foreach (Renderer part in bodyRenderers)
            {
                if (part != null) part.enabled = !hide;
            }
        }

        private void PlaceCamera()
        {
            if (IsFirstPerson)
            {
                combatCamera.localPosition = Vector3.zero;
                return;
            }

            Vector3 reach = head.up * height - head.forward * distance;
            float length = reach.magnitude;
            if (length <= 0f)
            {
                combatCamera.localPosition = Vector3.zero;
                return;
            }

            float free = GetFreeDistance(head.position, reach / length, length) / length;
            // 막히면 바로 당기고, 치워지면 부드럽게 물러난다
            arm = free < arm ? free : Mathf.MoveTowards(arm, free, ReturnSpeed / length * Time.unscaledDeltaTime);
            combatCamera.position = head.position + reach * arm;
        }

        // 지형·설치물·바닥에 막히지 않고 갈 수 있는 거리. 적과 자신은 카메라를 막지 않는다
        private float GetFreeDistance(Vector3 origin, Vector3 direction, float length)
        {
            float free = length;
            int count = Physics.SphereCastNonAlloc(origin, CameraRadius, direction, hits, length,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider candidate = hits[i].collider;
                // 처음부터 겹친 것(거리 0)은 어느 쪽에 있는지 알 수 없어 넘긴다
                if (hits[i].distance <= 0f || candidate.transform.IsChildOf(transform)) continue;
                if (candidate.GetComponentInParent<Enemy>() != null) continue;

                free = Mathf.Min(free, hits[i].distance);
            }
            var ray = new Ray(origin, direction);
            foreach (Renderer blocker in blockers)
            {
                if (blocker == null) continue;

                Bounds bounds = blocker.bounds;
                bounds.Expand(CameraRadius * 2f);
                // 안에서 시작하면 거리가 0 이하라 위와 같이 넘긴다
                if (bounds.IntersectRay(ray, out float at) && at > 0f) free = Mathf.Min(free, at);
            }
            return free;
        }
    }
}
