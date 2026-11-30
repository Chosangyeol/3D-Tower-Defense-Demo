using TowerDefense.Structures;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerDefense.UI
{
    /// <summary>
    /// 설치물 창에 "정보" 다음으로 붙는 기능 탭. 특수 기능이 있는 설치물이 생기면 상속해서 만들고
    /// StructureWindow의 탭 목록에 넣는다.
    /// </summary>
    public abstract class StructureTab : MonoBehaviour
    {
        public abstract string Title { get; }

        /// <summary>이 설치물에 탭을 붙이는지 여부.</summary>
        public abstract bool AppliesTo(Structure structure);

        /// <summary>탭의 내용을 한 번 만든다. 보이고 감추는 것은 설치물 창이 맡는다.</summary>
        public abstract VisualElement CreateContent();

        /// <summary>탭이 보이는 동안 매 프레임 내용을 맞춘다.</summary>
        public abstract void Refresh(Structure structure);
    }
}
