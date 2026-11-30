using UnityEngine;

namespace TowerDefense.Game
{
    /// <summary>
    /// 이번 판이 쓰는 데이터. 기지, 나오는 곳, 습격, 설치 목록, 플레이어는 모두 여기의 게임 구성을 읽어서 서로
    /// 어긋나지 않게 한다.
    /// </summary>
    public class GameSetup : MonoBehaviour
    {
        [SerializeField] private GameContentDefinition content;

        public GameContentDefinition Content => content;
        // 편집 중에 연결하기 전에도 장면의 안내선이 읽으므로 비어 있을 수 있다
        public MapDefinition Map => content != null ? content.Map : null;
        public CampaignDefinition Campaign => content != null ? content.Campaign : null;
    }
}
