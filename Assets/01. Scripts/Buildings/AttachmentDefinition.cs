using System.Collections.Generic;
using System.Globalization;
using TowerDefense.Data;
using TowerDefense.Economy;
using UnityEngine;

namespace TowerDefense.Buildings
{
    /// <summary>
    /// 건물에 붙이는 부착물(가시, 끈끈이). 건물마다 비용을 내고 하나만 붙이며, 붙인 건물 가까이의 지상의 적에게 작용한다.
    /// 여러 부착물이 한 적에게 닿아도 겹치지 않고 가장 강한 것을 따른다.
    /// 어느 건물에 붙일 수 있는지는 건물 데이터에, 해금은 연구 데이터에 둔다.
    /// </summary>
    [GameDataCategory("부착물", "Attachments", 3)]
    [CreateAssetMenu(menuName = "Tower Defense/Attachment Definition", fileName = "Attachment")]
    public class AttachmentDefinition : GameData
    {
        [Tooltip("건물 하나에 붙이는 비용")]
        [SerializeField] private ResourceAmount[] cost = new ResourceAmount[0];
        [Tooltip("적의 몸이 건물에서 이 거리 안이면 작용한다")]
        [SerializeField, Min(0f)] private float range = 0.7f;
        [Tooltip("가까운 적에게 초마다 주는 피해")]
        [SerializeField, Min(0f)] private float damagePerSecond;
        [Tooltip("가까운 적의 이동 속도를 줄이는 비율. 0.3은 30%")]
        [SerializeField, Range(0f, 0.9f)] private float slowRatio;
        [Tooltip("붙인 건물에 더해 보여주는 모형")]
        [SerializeField] private GameObject visual;

        public IReadOnlyList<ResourceAmount> Cost => cost;
        public float Range => range;
        public float DamagePerSecond => damagePerSecond;
        public float SlowRatio => slowRatio;
        public GameObject Visual => visual;

        /// <summary>"가까운 적에게 초당 3 피해"처럼 작용하는 내용.</summary>
        public string DescribeEffect()
        {
            var parts = new List<string>();
            if (damagePerSecond > 0f)
            {
                parts.Add($"가까운 적에게 초당 {damagePerSecond.ToString("0.##", CultureInfo.InvariantCulture)} 피해");
            }
            if (slowRatio > 0f) parts.Add($"가까운 적 {Mathf.RoundToInt(slowRatio * 100f)}% 감속");
            return string.Join(", ", parts);
        }
    }
}
