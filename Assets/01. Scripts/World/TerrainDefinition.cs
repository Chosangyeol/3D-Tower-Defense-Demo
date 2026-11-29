using TowerDefense.Data;
using UnityEngine;

namespace TowerDefense.World
{
    /// <summary>
    /// 지형 종류(바위, 물, 늪)의 데이터. 지형 칸에는 아무것도 지을 수 없다.
    /// </summary>
    [GameDataCategory("지형", "Terrains", 55)]
    [CreateAssetMenu(menuName = "Tower Defense/Terrain Definition", fileName = "Terrain")]
    public class TerrainDefinition : GameData
    {
        [Tooltip("칸마다 놓는 모형. 통과를 막으려면 콜라이더를 둔다")]
        [SerializeField] private TerrainBlock prefab;
        [Tooltip("적과 플레이어가 지나갈 수 있는지 여부")]
        [SerializeField] private bool passable;
        [Tooltip("지나는 동안의 이동 속도 비율. 0.6은 40% 느려짐")]
        [SerializeField, Range(0.1f, 1f)] private float speed = 1f;
        [Tooltip("플레이어의 마법이 막히는지 여부. 타워의 공격은 항상 넘어간다")]
        [SerializeField] private bool blocksMagic;
        [Tooltip("모형의 높이를 칸마다 이 비율 안에서 다르게 한다")]
        [SerializeField, Range(0f, 0.5f)] private float heightVariation;
        [Tooltip("미니맵에 칠하는 색")]
        [SerializeField] private Color mapColor = Color.gray;

        public TerrainBlock Prefab => prefab;
        public bool Passable => passable;
        public float Speed => speed;
        public bool BlocksMagic => blocksMagic;
        public float HeightVariation => heightVariation;
        public Color MapColor => mapColor;
    }
}
