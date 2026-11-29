using System.Collections.Generic;
using TowerDefense.Enemies;
using TowerDefense.Game;
using TowerDefense.Grid;
using TowerDefense.Structures;
using UnityEngine;

namespace TowerDefense.Power
{
    /// <summary>연결되어 마력을 공급하는 곳 하나. 기지이거나 마력탑이다.</summary>
    public readonly struct PowerSource
    {
        public PowerSource(Vector2Int cell, int range, int supply)
        {
            Cell = cell;
            Range = range;
            Supply = supply;
        }

        public Vector2Int Cell { get; }
        /// <summary>마력이 닿는 반지름 (칸).</summary>
        public int Range { get; }
        public int Supply { get; }

        public bool Covers(Vector2Int cell)
        {
            return (cell - Cell).sqrMagnitude <= Range * Range;
        }
    }

    /// <summary>
    /// 마력 공급망. 기지에서 시작해, 이미 닿는 범위 안의 마력탑이 차례로 이어진다. 연결된 공급원의 양을 모두 합쳐
    /// 범위 안의 타워와 시설이 함께 쓰며, 모자라면 모두 같은 비율로 느려지고 범위 밖의 것은 멈춘다.
    /// 설치물이 바뀔 때마다 다시 계산해서 설치물에 알려준다.
    /// </summary>
    // 타워와 시설이 움직이기 전에 계산한다
    [DefaultExecutionOrder(-40)]
    public class PowerGrid : MonoBehaviour
    {
        [SerializeField] private BuildGrid grid;
        [SerializeField] private EnemyNavigation navigation;
        [SerializeField] private GameSetup setup;
        [SerializeField] private StructureRegistry registry;

        private readonly List<PowerSource> sources = new List<PowerSource>();
        private readonly List<Structure> waiting = new List<Structure>();
        // 마지막으로 계산한 상태
        private (int grid, int structures, bool hasBase) computed = (-1, -1, false);
        private int supply;
        private int demand;
        private int version;

        /// <summary>연결된 공급원. 첫 번째는 기지다. 기지를 놓기 전에는 비어 있다.</summary>
        public IReadOnlyList<PowerSource> Sources
        {
            get
            {
                Refresh();
                return sources;
            }
        }

        /// <summary>연결된 공급원의 양을 합친 것.</summary>
        public int Supply
        {
            get
            {
                Refresh();
                return supply;
            }
        }

        /// <summary>마력이 닿는 타워와 시설이 쓰는 양.</summary>
        public int Demand
        {
            get
            {
                Refresh();
                return demand;
            }
        }

        /// <summary>마력이 닿는 것이 작동하는 속도. 넉넉하면 1, 모자라면 공급을 소비로 나눈 값.</summary>
        public float Efficiency
        {
            get
            {
                Refresh();
                return demand <= supply ? 1f : (float)supply / demand;
            }
        }

        /// <summary>다시 계산할 때마다 늘어난다.</summary>
        public int Version
        {
            get
            {
                Refresh();
                return version;
            }
        }

        /// <summary>그 칸에 마력이 닿는지 확인한다.</summary>
        public bool IsCovered(Vector2Int cell)
        {
            Refresh();
            return Covers(cell);
        }

        /// <summary>설치물이 바뀌었으면 다시 계산한다.</summary>
        public void Refresh()
        {
            var state = (grid.Version, registry.Placed.Count, navigation.HasBase);
            if (state == computed) return;

            computed = state;
            version++;
            Connect();
            Distribute();
        }

        private void Update()
        {
            Refresh();
        }

        // 기지에서 시작해, 닿는 범위 안의 마력탑을 더 잇지 못할 때까지 잇는다
        private void Connect()
        {
            sources.Clear();
            waiting.Clear();
            supply = 0;
            foreach (Structure structure in registry.Placed)
            {
                if (structure.Definition.GetPowerSupply(structure.Level) > 0) waiting.Add(structure);
            }
            if (navigation.HasBase)
            {
                Add(new PowerSource(navigation.BaseCell, setup.Map.BasePowerRange, setup.Map.BasePowerSupply));
            }

            bool added = true;
            while (added)
            {
                added = false;
                for (int i = waiting.Count - 1; i >= 0; i--)
                {
                    Structure tower = waiting[i];
                    if (!Covers(tower.Cell)) continue;

                    Add(new PowerSource(tower.Cell, tower.Definition.GetPowerRange(tower.Level),
                        tower.Definition.GetPowerSupply(tower.Level)));
                    tower.SetPower(1f, true);
                    waiting.RemoveAt(i);
                    added = true;
                }
            }
            foreach (Structure tower in waiting) tower.SetPower(1f, false);
        }

        private void Add(PowerSource source)
        {
            sources.Add(source);
            supply += source.Supply;
        }

        private void Distribute()
        {
            demand = 0;
            foreach (Structure structure in registry.Placed)
            {
                if (structure.PowerUse > 0 && Covers(structure.Cell)) demand += structure.PowerUse;
            }

            float ratio = demand <= supply ? 1f : (float)supply / demand;
            foreach (Structure structure in registry.Placed)
            {
                if (structure.PowerUse > 0) structure.SetPower(Covers(structure.Cell) ? ratio : 0f, false);
            }
        }

        private bool Covers(Vector2Int cell)
        {
            foreach (PowerSource source in sources)
            {
                if (source.Covers(cell)) return true;
            }
            return false;
        }
    }
}
