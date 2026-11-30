using System.Collections.Generic;
using TowerDefense.Data;
using TowerDefense.Player;
using TowerDefense.Structures;
using UnityEngine;

namespace TowerDefense.Game
{
    /// <summary>
    /// 게임이 쓰는 데이터의 묶음: 맵, 진행, 설치할 수 있는 것, 플레이어. 시작 화면과 게임 씬이 같은 에셋을 읽어,
    /// 시작 화면에서도 저장한 판을 되살릴 수 있는지 확인할 수 있게 한다.
    /// </summary>
    [GameDataCategory("게임 구성", "Contents", 46)]
    public class GameContentDefinition : GameData
    {
        [SerializeField] private MapDefinition map;
        [SerializeField] private CampaignDefinition campaign;
        [Tooltip("설치할 수 있는 타워와 건물. 설치 막대의 분류마다 이 순서로 나오고, 그 순서가 숫자 키 번호다")]
        [SerializeField] private StructureDefinition[] structures = new StructureDefinition[0];
        [SerializeField] private PlayerStatsDefinition player;

        public MapDefinition Map => map;
        public CampaignDefinition Campaign => campaign;
        public IReadOnlyList<StructureDefinition> Structures => structures;
        public PlayerStatsDefinition Player => player;
    }
}
