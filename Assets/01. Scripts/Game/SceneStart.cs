using TowerDefense.Saving;
using UnityEngine;

namespace TowerDefense.Game
{
    /// <summary>씬을 불러온 뒤 처음에 보여줄 것.</summary>
    public enum SceneEntry
    {
        Title,       // 시작 화면
        Play,        // 시작 화면 없이 바로 새 판
        Constraints, // 시작 화면의 제약 선택
        Continue     // 시작 화면 없이 저장한 판을 이어서
    }

    /// <summary>씬을 다시 불러올 때 다음 판을 어떻게 시작할지 넘긴다. 게임을 켜면 시작 화면이다.</summary>
    public static class SceneStart
    {
        public static SceneEntry Next { get; set; }

        /// <summary>
        /// 다시 불러온 씬에서 이어할 저장. 맵과 제약은 씬이 만들어질 때 이것을 따르고, 나머지는 MatchSaver가 되살린다.
        /// 없으면 새 판이다.
        /// </summary>
        public static MatchSave Resume { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            Next = SceneEntry.Title;
            Resume = null;
        }
    }
}
