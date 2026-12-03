using TowerDefense.Structures;
using UnityEngine;
using UnityEngine.Rendering;

namespace TowerDefense.Placement
{
    /// <summary>
    /// 배치할 때 보이는 것: 설치 전 고스트(가능·불가 색상)와 범위 원.
    /// </summary>
    public class PlacementPreview : MonoBehaviour
    {
        [SerializeField] private RangeIndicator rangeIndicator;
        [SerializeField] private Material validMaterial;
        [SerializeField] private Material invalidMaterial;

        private Structure ghost;
        private StructureDefinition ghostDefinition;
        private Renderer[] ghostRenderers;

        /// <summary>설치할 칸에 고스트와 범위를 보여준다.</summary>
        /// <param name="ground">칸의 바닥 위치. 범위는 바닥에 그린다</param>
        /// <param name="position">설치물이 놓일 위치. 벽 위에 올리면 바닥보다 높다</param>
        public void ShowGhost(StructureDefinition definition, Vector3 ground, Vector3 position, bool canPlace,
            float range)
        {
            EnsureGhost(definition);
            ghost.transform.position = position;
            ghost.gameObject.SetActive(true);
            SetGhostMaterial(canPlace ? validMaterial : invalidMaterial);
            ShowIndicator(ground, range);
        }

        /// <summary>설치된 것의 범위만 보여준다.</summary>
        public void ShowRange(Vector3 position, float range)
        {
            HideGhost();
            ShowIndicator(position, range);
        }

        public void Hide()
        {
            HideGhost();
            if (rangeIndicator != null) rangeIndicator.Hide();
        }

        private void ShowIndicator(Vector3 position, float range)
        {
            if (range > 0f) rangeIndicator.Show(position, range);
            else rangeIndicator.Hide();
        }

        private void HideGhost()
        {
            if (ghost != null) ghost.gameObject.SetActive(false);
        }

        private void EnsureGhost(StructureDefinition definition)
        {
            if (ghost != null && ghostDefinition == definition) return;

            if (ghost != null) Destroy(ghost.gameObject);

            ghostDefinition = definition;
            ghost = Instantiate(definition.Prefab, transform);
            ghost.name = "Ghost";
            ghost.enabled = false;
            foreach (Collider ghostCollider in ghost.GetComponentsInChildren<Collider>())
            {
                ghostCollider.enabled = false;
            }
            ghostRenderers = ghost.GetComponentsInChildren<Renderer>();
            foreach (Renderer ghostRenderer in ghostRenderers)
            {
                ghostRenderer.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private void SetGhostMaterial(Material material)
        {
            if (material == null) return;

            // 모형은 머티리얼이 여럿일 수 있어 모든 칸을 바꾼다
            foreach (Renderer ghostRenderer in ghostRenderers)
            {
                Material[] shared = ghostRenderer.sharedMaterials;
                for (int i = 0; i < shared.Length; i++) shared[i] = material;
                ghostRenderer.sharedMaterials = shared;
            }
        }
    }
}
