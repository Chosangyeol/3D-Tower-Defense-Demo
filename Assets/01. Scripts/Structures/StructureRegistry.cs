using System.Collections.Generic;
using UnityEngine;

namespace TowerDefense.Structures
{
    /// <summary>
    /// 지금 설치되어 있는 설치물. 설치·제거한 쪽이 바로 알려주므로, 제거한 프레임에도 정확하다.
    /// 개수 제한과 건물 레벨을 확인할 때 쓴다.
    /// </summary>
    public class StructureRegistry : MonoBehaviour
    {
        private readonly List<Structure> placed = new List<Structure>();

        public IReadOnlyList<Structure> Placed => placed;

        public void Add(Structure structure)
        {
            if (structure != null && !placed.Contains(structure)) placed.Add(structure);
        }

        public void Remove(Structure structure)
        {
            placed.Remove(structure);
        }

        public int Count(StructureDefinition definition)
        {
            int count = 0;
            foreach (Structure structure in placed)
            {
                if (structure.Definition == definition) count++;
            }
            return count;
        }

        /// <summary>설치된 것 중 가장 높은 레벨. 하나도 없으면 0.</summary>
        public int GetLevel(StructureDefinition definition)
        {
            int level = 0;
            foreach (Structure structure in placed)
            {
                if (structure.Definition == definition) level = Mathf.Max(level, structure.Level);
            }
            return level;
        }
    }
}
