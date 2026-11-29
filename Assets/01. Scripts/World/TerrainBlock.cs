using UnityEngine;

namespace TowerDefense.World
{
    /// <summary>지형 칸 하나의 모형.</summary>
    public class TerrainBlock : MonoBehaviour
    {
        public TerrainDefinition Definition { get; private set; }

        public void Initialize(TerrainDefinition definition)
        {
            Definition = definition;
        }
    }
}
