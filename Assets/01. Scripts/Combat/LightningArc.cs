using System.Collections.Generic;
using UnityEngine;

namespace TowerDefense.Combat
{
    /// <summary>
    /// 연쇄 번개가 지난 자리를 잠깐 보여주는 선. 지점 사이를 들쭉날쭉하게 잇고 점점 가늘어지며 사라진다.
    /// 판정에는 관여하지 않는다.
    /// </summary>
    [RequireComponent(typeof(LineRenderer))]
    public class LightningArc : MonoBehaviour
    {
        [SerializeField, Min(0.05f)] private float duration = 0.15f;
        [SerializeField, Min(0.01f)] private float width = 0.18f;
        [Tooltip("두 지점 사이를 나누는 수")]
        [SerializeField, Min(1)] private int segments = 4;
        [Tooltip("선이 곧은 길에서 벗어나는 크기")]
        [SerializeField, Min(0f)] private float jitter = 0.3f;

        private LineRenderer line;
        private float age;

        /// <param name="points">번개가 지나는 지점. 두 개 이상</param>
        public void Show(IReadOnlyList<Vector3> points)
        {
            line = GetComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = (points.Count - 1) * segments + 1;
            int index = 0;
            line.SetPosition(index++, points[0]);
            for (int i = 1; i < points.Count; i++)
            {
                for (int s = 1; s <= segments; s++)
                {
                    Vector3 position = Vector3.Lerp(points[i - 1], points[i], (float)s / segments);
                    // 맞은 지점은 그대로 두고 그 사이만 흔든다
                    if (s < segments) position += Random.insideUnitSphere * jitter;
                    line.SetPosition(index++, position);
                }
            }
            line.widthMultiplier = width;
        }

        private void Update()
        {
            age += Time.deltaTime;
            if (age >= duration)
            {
                Destroy(gameObject);
                return;
            }
            if (line != null) line.widthMultiplier = width * (1f - age / duration);
        }
    }
}
