using TowerDefense.Enemies;
using UnityEngine;

namespace TowerDefense.Magic
{
    /// <summary>
    /// 바라보는 쪽으로 수평으로 순간 이동한다. 적은 뚫고 지나가며, 벽과 지형·설치물에 막히면 그 앞에서 멈춘다.
    /// </summary>
    [CreateAssetMenu(menuName = "Tower Defense/Skill/Dash", fileName = "DashSkill")]
    public class DashSkill : SkillDefinition
    {
        // 바닥에 닿아 있는 것을 막힌 것으로 보지 않게, 몸의 아래를 이만큼 올려 확인한다
        private const float FloorClearance = 0.35f;
        // 막힌 것 앞에서 이만큼 떨어져 멈춘다
        private const float StopGap = 0.1f;
        // 이보다 짧게밖에 못 가면 쓰지 않는다
        private const float MinDistance = 0.5f;

        private static readonly RaycastHit[] hits = new RaycastHit[64];

        [SerializeField, Min(1f)] private float distance = 8f;

        public float Distance => distance;

        public override bool TryAim(SkillContext context, out SkillTarget target, out string problem)
        {
            target = default;
            float allowed = GetReach(context, out Vector3 direction);
            if (allowed < MinDistance)
            {
                problem = "앞이 막혀 있습니다";
                return false;
            }

            target.Point = context.Body.position + direction * allowed;
            problem = null;
            return true;
        }

        public override void Execute(SkillContext context, SkillTarget target)
        {
            // CharacterController가 켜져 있으면 위치를 바로 바꿀 수 없다
            CharacterController controller = context.Controller;
            controller.enabled = false;
            context.Body.position = target.Point;
            controller.enabled = true;
        }

        // 바라보는 수평 방향으로 몸이 걸리지 않고 갈 수 있는 거리
        private float GetReach(SkillContext context, out Vector3 direction)
        {
            direction = context.View.AimRay.direction;
            direction.y = 0f;
            direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : context.Body.forward;

            CharacterController controller = context.Controller;
            float radius = controller.radius;
            Vector3 center = context.Body.position + controller.center;
            float half = Mathf.Max(controller.height * 0.5f - radius, 0f);
            Vector3 top = center + Vector3.up * half;
            Vector3 bottom = center - Vector3.up * Mathf.Max(half - FloorClearance, 0f);

            float reach = distance;
            int count = Physics.CapsuleCastNonAlloc(bottom, top, radius, direction, hits, distance, Physics.AllLayers,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider collider = hits[i].collider;
                if (collider.transform.IsChildOf(context.Body) || collider.GetComponentInParent<Enemy>() != null) continue;
                // 처음부터 닿아 있는 것은 가려는 쪽에 있을 때만 막는다
                if (hits[i].distance <= 0f && Vector3.Dot(collider.bounds.center - center, direction) <= 0f) continue;

                reach = Mathf.Min(reach, hits[i].distance - StopGap);
            }

            // 맵 밖으로는 나가지 않는다
            Vector3 origin = context.Grid.Origin;
            float width = context.Grid.Width * context.Grid.CellSize;
            float depth = context.Grid.Height * context.Grid.CellSize;
            while (reach > 0f)
            {
                Vector3 end = context.Body.position + direction * reach;
                if (end.x >= origin.x + radius && end.x <= origin.x + width - radius
                    && end.z >= origin.z + radius && end.z <= origin.z + depth - radius) break;

                reach -= 0.5f;
            }
            return reach;
        }
    }
}
