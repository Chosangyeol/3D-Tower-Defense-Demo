using TowerDefense.Player;
using UnityEngine;

namespace TowerDefense.Visuals
{
    /// <summary>
    /// 모형 파일이 있으면 만들어 붙이고 기본 도형을 감춘다. 없으면 아무것도 하지 않는다.
    /// 도형의 충돌체는 그대로 쓰고 모형의 충돌체는 없앤다. 감춘 도형은 forceRenderingOff를 쓰므로, 렌더러를 켜고
    /// 끄는 코드(안개, 기지 놓기)와 겹치지 않는다.
    /// </summary>
    public class ModelView : MonoBehaviour
    {
        [SerializeField] private ModelDefinition definition;
        [Tooltip("모형이 있을 때 감출 기본 도형")]
        [SerializeField] private Renderer[] replaced;
        [Tooltip("타워의 회전하는 부분")]
        [SerializeField] private Transform turret;

        private void Awake()
        {
            if (definition == null) return;

            int order = transform.GetSiblingIndex();
            GameObject source = definition.Pick(order);
            if (source == null) return;

            GameObject model = Instantiate(source, transform);
            model.name = "Model";
            float yaw = definition.Yaw + (definition.TurnVariants ? order % 4 * 90f : 0f);
            model.transform.SetPositionAndRotation(transform.position + transform.rotation * definition.Offset,
                transform.rotation * Quaternion.Euler(0f, yaw, 0f));
            SetWorldScale(model.transform, Vector3.Scale(source.transform.localScale, definition.Scale));
            Prepare(model);

            foreach (Transform part in model.GetComponentsInChildren<Transform>(true))
            {
                foreach (string hidden in definition.HiddenParts)
                {
                    if (part.name == hidden) part.gameObject.SetActive(false);
                }
            }

            var animator = model.GetComponentInChildren<Animator>();
            if (animator != null)
            {
                animator.runtimeAnimatorController = null;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.CullCompletely;
                if (definition.Idle != null) Animate(model, animator);
                Hold(animator, model.transform);
            }

            MoveTurretPart(model);

            foreach (Renderer part in replaced)
            {
                if (part != null) part.forceRenderingOff = true;
            }
        }

        // 플레이어의 모형은 플레이어의 이동과 시전을 따르고, 나머지는 적의 상태를 따른다
        private void Animate(GameObject model, Animator animator)
        {
            var player = GetComponentInParent<FirstPersonController>();
            if (player != null)
            {
                model.AddComponent<PlayerAnimator>()
                    .Play(animator, definition, player.GetComponent<CharacterController>());
            }
            else model.AddComponent<ModelAnimator>().Play(animator, definition);
        }

        // 충돌과 물리는 기본 도형의 것만 쓰고, 머티리얼은 URP용으로 바꾼다
        private void Prepare(GameObject model)
        {
            foreach (Collider part in model.GetComponentsInChildren<Collider>(true))
            {
                part.enabled = false;
                Destroy(part);
            }
            foreach (Rigidbody body in model.GetComponentsInChildren<Rigidbody>(true))
            {
                body.isKinematic = true;
                Destroy(body);
            }
            foreach (Renderer part in model.GetComponentsInChildren<Renderer>(true))
            {
                Material[] shared = part.sharedMaterials;
                for (int i = 0; i < shared.Length; i++)
                {
                    foreach (ModelDefinition.MaterialSwap swap in definition.Materials)
                    {
                        if (swap.from != null && swap.to != null && shared[i] == swap.from) shared[i] = swap.to;
                    }
                }
                part.sharedMaterials = shared;
            }
        }

        private void Hold(Animator animator, Transform model)
        {
            if (definition.Held == null || !animator.isHuman) return;

            Transform bone = animator.GetBoneTransform(definition.HeldBone);
            if (bone == null) return;

            GameObject item = Instantiate(definition.Held, bone);
            item.transform.SetPositionAndRotation(bone.position + model.rotation * definition.HeldOffset,
                model.rotation * Quaternion.Euler(definition.HeldRotation));
            SetWorldScale(item.transform, definition.HeldScale);
            Prepare(item);
        }

        private void MoveTurretPart(GameObject model)
        {
            if (turret == null || string.IsNullOrEmpty(definition.TurretPart)) return;

            foreach (Transform part in model.GetComponentsInChildren<Transform>())
            {
                if (part.name != definition.TurretPart) continue;

                part.SetParent(turret, true);
                return;
            }
        }

        // 부모의 크기가 1이 아니어도 정한 크기가 되게 한다
        private static void SetWorldScale(Transform target, Vector3 scale)
        {
            Vector3 parent = target.parent.lossyScale;
            target.localScale = new Vector3(scale.x / parent.x, scale.y / parent.y, scale.z / parent.z);
        }
    }
}
