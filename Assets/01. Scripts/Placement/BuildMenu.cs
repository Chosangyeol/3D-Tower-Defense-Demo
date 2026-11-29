using System.Collections.Generic;
using TowerDefense.Structures;
using UnityEngine;
using UnityEngine.Serialization;

namespace TowerDefense.Placement
{
    /// <summary>
    /// 설치할 수 있는 것의 목록. 하단 설치 막대의 분류마다 이 순서로 나오고, 그 순서가 숫자 키 번호다.
    /// </summary>
    public class BuildMenu : MonoBehaviour
    {
        [FormerlySerializedAs("towers")]
        [SerializeField] private StructureDefinition[] entries = new StructureDefinition[0];

        public IReadOnlyList<StructureDefinition> Entries => entries;

        /// <summary>그 분류의 설치물. 목록의 순서를 따른다.</summary>
        public List<StructureDefinition> GetEntries(BuildCategory category)
        {
            var result = new List<StructureDefinition>();
            foreach (StructureDefinition entry in entries)
            {
                if (entry != null && entry.Category == category) result.Add(entry);
            }
            return result;
        }
    }
}
