using TowerDefense.Data;
using UnityEngine;

namespace TowerDefense.Economy
{
    /// <summary>
    /// 자원 노드 종류: 어떤 자원이 나는 곳인지와 모형.
    /// </summary>
    [GameDataCategory("자원 노드", "ResourceNodes", 6)]
    [CreateAssetMenu(menuName = "Tower Defense/Resource Node", fileName = "ResourceNode")]
    public class ResourceNodeDefinition : GameData
    {
        [SerializeField] private ResourceDefinition resource;
        [Tooltip("무작위 맵에 만들 모형")]
        [SerializeField] private ResourceNode prefab;

        public ResourceDefinition Resource => resource;
        public ResourceNode Prefab => prefab;
    }
}
