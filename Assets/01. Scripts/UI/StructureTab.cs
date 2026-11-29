using TowerDefense.Structures;
using UnityEngine;

namespace TowerDefense.UI
{
    /// <summary>
    /// 설치물 창에 "정보" 다음으로 붙는 기능 탭. 특수 기능이 있는 설치물이 생기면 상속해서 만들고
    /// StructureWindow의 탭 목록에 넣는다. 좌표는 GUI 좌표(왼쪽 위 기준)다.
    /// </summary>
    public abstract class StructureTab : MonoBehaviour
    {
        public abstract string Title { get; }

        /// <summary>이 설치물에 탭을 붙이는지 여부.</summary>
        public abstract bool AppliesTo(Structure structure);

        /// <param name="area">탭의 내용을 그릴 영역</param>
        public abstract void Draw(Rect area, Structure structure, GUIStyle text);

        public abstract void Click(Vector2 point, Rect area, Structure structure);
    }
}
