using System;
using TowerDefense.Enemies;
using TowerDefense.Game;
using TowerDefense.Grid;
using TowerDefense.Player;
using TowerDefense.Structures;
using UnityEngine;

namespace TowerDefense.Vision
{
    /// <summary>
    /// 전장의 안개. 칸마다 지금 시야 안인지, 한 번이라도 본 곳인지를 알려준다. 시야는 기지, 설치물, 살아 있는
    /// 플레이어의 둘레를 원으로 밝히며 지형에 가려지지 않는다. 적에게는 보이는지를 알려주어, 안 보이는 적은
    /// 그려지지 않고 타워가 공격하지 않는다. 화면의 안개는 FogView가 그린다. 기지를 놓기 전에는 아무것도 보이지 않는다.
    /// </summary>
    // 타워가 대상을 고르기 전에 계산한다
    [DefaultExecutionOrder(-40)]
    public class FogOfWar : MonoBehaviour
    {
        [SerializeField] private BuildGrid grid;
        [SerializeField] private GameSetup setup;
        [SerializeField] private EnemyNavigation navigation;
        [SerializeField] private StructureRegistry registry;
        [SerializeField] private PlayerLife player;

        private bool[] visible;
        private bool[] explored;
        // 마지막으로 계산한 상태
        private (int grid, int structures, Vector2Int player, bool alive) computed = (-1, -1, default, false);
        private int version;

        /// <summary>다시 계산할 때마다 늘어난다.</summary>
        public int Version
        {
            get
            {
                Refresh();
                return version;
            }
        }

        /// <summary>그 칸이 지금 시야 안인지 확인한다.</summary>
        public bool IsVisible(Vector2Int cell)
        {
            Refresh();
            return grid.Contains(cell) && visible[Index(cell)];
        }

        /// <summary>그 칸을 본 적이 있는지 확인한다. 지금 시야 안인 칸도 본 곳이다.</summary>
        public bool IsExplored(Vector2Int cell)
        {
            Refresh();
            return grid.Contains(cell) && explored[Index(cell)];
        }

        /// <summary>가운데 칸에서 radius칸까지의 네모에 시야 안인 칸이 있는지 확인한다.</summary>
        public bool IsAnyVisible(Vector2Int center, int radius)
        {
            Refresh();
            return Any(visible, center, radius);
        }

        /// <summary>가운데 칸에서 radius칸까지의 네모에 본 칸이 있는지 확인한다.</summary>
        public bool IsAnyExplored(Vector2Int center, int radius)
        {
            Refresh();
            return Any(explored, center, radius);
        }

        /// <summary>시야를 만드는 것이 달라졌으면 다시 계산한다.</summary>
        public void Refresh()
        {
            Allocate();
            if (!navigation.HasBase) return;

            Vector2Int playerCell = grid.WorldToCell(player.transform.position);
            var state = (grid.Version, registry.Placed.Count, playerCell, !player.IsDead);
            if (state == computed) return;

            computed = state;
            version++;
            Array.Clear(visible, 0, visible.Length);
            Reveal(navigation.BaseCell, setup.Map.BaseSight);
            foreach (Structure structure in registry.Placed)
            {
                Reveal(structure.Cell, structure.Definition.GetSight(structure.Level));
            }
            if (!player.IsDead) Reveal(playerCell, player.SightRadius);
        }

        /// <summary>본 적이 있는 칸을 칸마다 한 비트로 적는다.</summary>
        public string Capture()
        {
            Refresh();
            var bits = new byte[(explored.Length + 7) / 8];
            for (int i = 0; i < explored.Length; i++)
            {
                if (explored[i]) bits[i / 8] |= (byte)(1 << (i % 8));
            }
            return Convert.ToBase64String(bits);
        }

        /// <summary>저장한 칸을 본 곳으로 되살리고 지금의 시야를 다시 계산한다.</summary>
        public void Restore(string saved)
        {
            Allocate();
            byte[] bits = string.IsNullOrEmpty(saved) ? new byte[0] : Convert.FromBase64String(saved);
            for (int i = 0; i < explored.Length; i++)
            {
                explored[i] = i / 8 < bits.Length && (bits[i / 8] & (1 << (i % 8))) != 0;
            }
            computed = (-1, -1, default, false);
            Refresh();
        }

        private void Awake()
        {
            Allocate();
        }

        private void Update()
        {
            RevealEnemies();
        }

        // 이번 프레임에 나왔거나 움직인 적을 그리기 전에 맞춘다
        private void LateUpdate()
        {
            RevealEnemies();
        }

        private void RevealEnemies()
        {
            Refresh();
            foreach (Enemy enemy in Enemy.Active)
            {
                if (enemy.IsAlive) enemy.SetRevealed(IsVisible(enemy.Cell));
            }
        }

        private void Allocate()
        {
            if (visible != null) return;

            visible = new bool[grid.Width * grid.Height];
            explored = new bool[visible.Length];
        }

        // 칸의 가운데가 반지름 안인 칸을 밝힌다. 마력의 범위와 같은 방식이다
        private void Reveal(Vector2Int center, int radius)
        {
            for (int y = Mathf.Max(center.y - radius, 0); y <= Mathf.Min(center.y + radius, grid.Height - 1); y++)
            {
                for (int x = Mathf.Max(center.x - radius, 0); x <= Mathf.Min(center.x + radius, grid.Width - 1); x++)
                {
                    if ((x - center.x) * (x - center.x) + (y - center.y) * (y - center.y) > radius * radius) continue;

                    int index = y * grid.Width + x;
                    visible[index] = true;
                    explored[index] = true;
                }
            }
        }

        private bool Any(bool[] cells, Vector2Int center, int radius)
        {
            for (int y = center.y - radius; y <= center.y + radius; y++)
            {
                for (int x = center.x - radius; x <= center.x + radius; x++)
                {
                    var cell = new Vector2Int(x, y);
                    if (grid.Contains(cell) && cells[Index(cell)]) return true;
                }
            }
            return false;
        }

        private int Index(Vector2Int cell)
        {
            return cell.y * grid.Width + cell.x;
        }
    }
}
