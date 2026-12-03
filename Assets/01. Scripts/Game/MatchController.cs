using System;
using TowerDefense.Combat;
using TowerDefense.Controls;
using TowerDefense.Spawning;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

namespace TowerDefense.Game
{
    public enum MatchResult
    {
        InProgress,
        Victory, // 마지막 보스를 처치함 (클리어)
        Defeat   // 기지 체력 0
    }

    /// <summary>
    /// 한 판의 승패를 판정하고 기록한다. 끝나면 게임을 멈추고, 지정한 컴포넌트를 꺼서 조작을 막는다.
    /// </summary>
    public class MatchController : MonoBehaviour
    {
        [SerializeField] private GameInput input;
        [SerializeField] private GameSetup setup;
        [SerializeField] private RunConstraints constraints;
        [FormerlySerializedAs("waveSpawner")]
        [SerializeField] private EnemySpawner spawner;
        [SerializeField] private Health baseHealth;
        [SerializeField] private Behaviour[] disableOnEnd = new Behaviour[0];

        public MatchResult Result { get; private set; }

        /// <summary>승패가 정해지고 기록을 남긴 뒤에 호출된다.</summary>
        public event Action<MatchResult> Ended;

        private void Awake()
        {
            // 시작 화면을 거치지 않고 게임 씬을 바로 실행하면 시작 화면으로 간다
            SceneEntry entry = SceneStart.Take();
            if (entry != SceneEntry.Play && entry != SceneEntry.Continue) SceneStart.Load(SceneEntry.Title);
        }

        private void OnEnable()
        {
            baseHealth.Died += OnBaseDestroyed;
            spawner.Won += OnWon;
            input.Restart.performed += OnRestart;
        }

        private void OnDisable()
        {
            baseHealth.Died -= OnBaseDestroyed;
            spawner.Won -= OnWon;
            input.Restart.performed -= OnRestart;
        }

        private void OnDestroy()
        {
            // 멈춘 상태가 다음 씬이나 다음 플레이에 남지 않게 한다
            Time.timeScale = 1f;
        }

        /// <summary>지금 판을 버리고 씬을 처음부터 불러온다.</summary>
        /// <param name="entry">불러온 뒤에 처음 보여줄 것. 새 판이 아니면 시작 화면의 씬으로 간다</param>
        public void Restart(SceneEntry entry = SceneEntry.Play)
        {
            SceneStart.Load(entry);
        }

        private void OnBaseDestroyed(Health health)
        {
            End(MatchResult.Defeat);
        }

        private void OnWon()
        {
            if (baseHealth.IsAlive) End(MatchResult.Victory);
        }

        private void End(MatchResult result)
        {
            if (Result != MatchResult.InProgress) return;

            Result = result;
            RunRecord.Register(setup.Campaign, result == MatchResult.Victory, Mathf.FloorToInt(spawner.Elapsed),
                constraints.Score);
            foreach (Behaviour behaviour in disableOnEnd)
            {
                if (behaviour != null) behaviour.enabled = false;
            }
            // 같은 프레임에 열린 메뉴가 닫히면서 시간을 되돌리므로, 알린 뒤에 멈춘다
            Ended?.Invoke(result);
            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void OnRestart(InputAction.CallbackContext context)
        {
            // 다시 시작 키는 게임이 끝난 뒤에만 동작한다
            if (Result != MatchResult.InProgress) Restart();
        }
    }
}
