using TowerDefense.Saving;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TowerDefense.Game
{
    /// <summary>씬을 불러온 뒤 처음에 보여줄 것.</summary>
    public enum SceneEntry
    {
        Title,       // 시작 화면의 메뉴
        Play,        // 새 판
        Constraints, // 시작 화면의 제약 선택
        Continue     // 저장한 판을 이어서
    }

    /// <summary>
    /// 시작 화면의 씬과 게임 씬을 오가며, 불러온 씬에서 처음에 보여줄 것을 넘긴다. 게임을 켜면 시작 화면이다.
    /// 씬을 바꾸는 일은 여기에서만 한다.
    /// </summary>
    public static class SceneStart
    {
        /// <summary>시작 화면의 씬. 빌드 목록의 첫 번째다.</summary>
        public const string TitleScene = "Title";
        /// <summary>판을 진행하는 씬.</summary>
        public const string GameScene = "Prototype";

        public static SceneEntry Next { get; private set; }

        /// <summary>
        /// 불러온 게임 씬에서 이어할 저장. 맵과 제약은 씬이 만들어질 때 이것을 따르고, 나머지는 MatchSaver가 되살린다.
        /// 없으면 새 판이다.
        /// </summary>
        public static MatchSave Resume { get; set; }

        /// <summary>
        /// 그것을 보여주는 씬을 처음부터 불러온다. 시작 화면과 제약 선택은 시작 화면의 씬, 나머지는 게임 씬이다.
        /// </summary>
        public static void Load(SceneEntry entry)
        {
            Next = entry;
            Time.timeScale = 1f;
            bool title = entry == SceneEntry.Title || entry == SceneEntry.Constraints;
            SceneManager.LoadScene(title ? TitleScene : GameScene);
        }

        /// <summary>넘겨받은 것을 꺼낸다. 다음에 따로 정하지 않으면 시작 화면이다.</summary>
        public static SceneEntry Take()
        {
            SceneEntry entry = Next;
            Next = SceneEntry.Title;
            return entry;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            Next = SceneEntry.Title;
            Resume = null;
        }
    }
}
