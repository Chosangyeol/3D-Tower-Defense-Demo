using UnityEngine;

namespace TowerDefense.UI
{
    /// <summary>
    /// 탑뷰에서 맵 위에 놓이는 화면. 포인터가 위에 있으면 클릭은 맵이 아니라 이 화면이 받는다.
    /// 클릭은 PlacementController가 한곳에서 전달한다.
    /// </summary>
    public interface IMapOverlay
    {
        /// <summary>화면 좌표(왼쪽 아래 기준)가 지금 보이는 화면 위에 있는지 확인한다.</summary>
        bool IsPointerOver(Vector2 screenPoint);

        /// <param name="screenPoint">누른 위치. 화면 좌표(왼쪽 아래 기준)</param>
        void Click(Vector2 screenPoint);
    }
}
