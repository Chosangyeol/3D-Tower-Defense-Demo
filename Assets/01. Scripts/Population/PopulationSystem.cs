using System.Collections.Generic;
using TowerDefense.Buildings;
using TowerDefense.Economy;
using TowerDefense.Enemies;
using TowerDefense.Game;
using TowerDefense.Grid;
using TowerDefense.Power;
using TowerDefense.Saving;
using TowerDefense.Structures;
using UnityEngine;

namespace TowerDefense.Population
{
    /// <summary>
    /// 주민, 일손, 식량. 기지를 놓으면 시작 주민이 생기고, 빈자리와 식량이 있으면 천천히 늘어난다.
    /// 주민은 일손이 필요한 시설에 생산 자원의 순서대로(같으면 먼저 지은 곳부터) 자동으로 들어가며,
    /// 꺼 둔 곳, 마력이 닿지 않는 곳, 생산할 것이 없는 곳에는 들어가지 않는다. 주민은 식량을 먹고, 식량이 바닥나면 다시 쌓일 때까지
    /// 식량을 만드는 곳을 뺀 시설이 느려지고 주민이 늘지 않는다.
    /// </summary>
    // 마력을 나눈 뒤, 시설이 생산하기 전에 일손을 정한다
    [DefaultExecutionOrder(-30)]
    public class PopulationSystem : MonoBehaviour
    {
        [SerializeField] private GameSetup setup;
        [SerializeField] private ResourceWallet wallet;
        [SerializeField] private BuildGrid grid;
        [SerializeField] private EnemyNavigation navigation;
        [SerializeField] private StructureRegistry registry;
        [SerializeField] private PowerGrid power;
        [SerializeField] private HarvestSystem harvest;

        // 일손을 먼저 보내는 순서
        private readonly List<ResourceDefinition> order = new List<ResourceDefinition>();
        private readonly List<Structure> jobs = new List<Structure>();
        // 마지막으로 일손을 나눈 상태
        private (int grid, int structures, int power, int harvest, int residents, int changes, bool hungry) assigned
            = (-1, -1, -1, -1, -1, -1, false);
        // 순서나 켜고 끄기를 바꿀 때마다 늘어난다
        private int changes;
        private bool started;
        private int residents;
        private int capacity;
        private int working;
        private int needed;
        // 다음 주민까지 쌓인 시간과, 아직 먹지 않은 식량의 양
        private float growth;
        private float appetite;

        private MapDefinition Map => setup.Map;

        public int Residents
        {
            get
            {
                Refresh();
                return residents;
            }
        }

        /// <summary>살 수 있는 주민의 수. 기지의 정원에 집의 정원을 더한다.</summary>
        public int Capacity
        {
            get
            {
                Refresh();
                return capacity;
            }
        }

        /// <summary>시설에서 일하는 주민의 수.</summary>
        public int Working
        {
            get
            {
                Refresh();
                return working;
            }
        }

        /// <summary>켜져 있고 마력이 닿는 시설에 필요한 일손.</summary>
        public int Needed
        {
            get
            {
                Refresh();
                return needed;
            }
        }

        /// <summary>식량이 바닥나서 다시 쌓일 때까지인지 여부.</summary>
        public bool IsHungry { get; private set; }
        public ResourceDefinition Food => Map.Food;
        public int FoodStock => wallet.GetAmount(Food);
        /// <summary>식량의 증감을 이 시간(초)을 기준으로 말한다.</summary>
        public float FoodSeconds => Map.FoodSeconds;
        /// <summary>일손을 먼저 보내는 자원의 순서.</summary>
        public IReadOnlyList<ResourceDefinition> JobOrder => order;

        /// <summary>지금 속도라면 FoodSeconds마다 늘거나 주는 식량.</summary>
        public float GetFoodBalance()
        {
            Refresh();
            float made = 0f;
            foreach (Structure structure in registry.Placed)
            {
                if (structure is ProductionBuilding facility && facility.Definition.Resource == Food)
                {
                    made += facility.Amount / facility.Interval * facility.Speed * Map.FoodSeconds;
                }
            }
            return made - residents * Map.FoodPerResident;
        }

        /// <summary>그 자원을 만드는 시설에서 일하는 수와 필요한 수.</summary>
        public void GetJobs(ResourceDefinition product, out int workers, out int required)
        {
            Refresh();
            workers = 0;
            required = 0;
            foreach (Structure structure in registry.Placed)
            {
                if (structure.Workers <= 0 || structure.Definition.JobProduct != product || !IsOpen(structure)) continue;

                workers += structure.AssignedWorkers;
                required += structure.Workers;
            }
        }

        /// <summary>일손을 보내는 순서에서 한 칸 앞(-1)이나 뒤(+1)로 옮긴다.</summary>
        public bool MoveJob(ResourceDefinition product, int step)
        {
            int index = order.IndexOf(product);
            int target = index + step;
            if (index < 0 || target < 0 || target >= order.Count || step == 0) return false;

            order.RemoveAt(index);
            order.Insert(target, product);
            changes++;
            return true;
        }

        /// <summary>시설을 켜거나 끈다. 꺼 둔 곳에는 일손을 보내지 않는다.</summary>
        public void SetSwitchedOff(Structure structure, bool off)
        {
            if (structure == null || structure.Workers <= 0 || structure.IsSwitchedOff == off) return;

            structure.SetSwitchedOff(off);
            changes++;
            Refresh();
        }

        public void Capture(PopulationState state)
        {
            state.residents = residents;
            state.growth = growth;
            state.appetite = appetite;
            state.hungry = IsHungry;
            foreach (ResourceDefinition product in order) state.jobOrder.Add(product.name);
        }

        /// <summary>저장한 주민의 상태로 맞춘다. 설치물을 되살린 뒤에 부른다.</summary>
        public void Restore(PopulationState state, DataCatalog catalog)
        {
            order.Clear();
            foreach (string name in state.jobOrder)
            {
                ResourceDefinition product = catalog.Find<ResourceDefinition>(name);
                if (product != null) order.Add(product);
            }
            started = true;
            residents = state.residents;
            growth = state.growth;
            appetite = state.appetite;
            IsHungry = state.hungry;
            changes++;
            Refresh();
        }

        /// <summary>정원과 일손 배치를 지금 상태에 맞춘다.</summary>
        public void Refresh()
        {
            if (!started) return;

            capacity = Map.BaseHousing;
            foreach (Structure structure in registry.Placed) capacity += structure.Definition.Housing;
            // 집이 사라져 정원을 넘은 주민은 바로 사라진다
            residents = Mathf.Min(residents, capacity);

            harvest.Refresh();
            var state = (grid.Version, registry.Placed.Count, power.Version, harvest.Version, residents, changes,
                IsHungry);
            if (state == assigned) return;

            assigned = state;
            Assign();
        }

        private void Awake()
        {
            foreach (ResourceDefinition product in Map.JobOrder)
            {
                if (product != null && !order.Contains(product)) order.Add(product);
            }
        }

        private void Update()
        {
            if (!navigation.HasBase) return;

            if (!started)
            {
                started = true;
                residents = Map.StartResidents;
            }
            Refresh();
            float deltaTime = Time.deltaTime;
            if (deltaTime <= 0f) return;

            Eat(deltaTime);
            Grow(deltaTime);
            Refresh();
        }

        private void Eat(float deltaTime)
        {
            appetite += residents * Map.FoodPerResident * deltaTime / Map.FoodSeconds;
            int meals = Mathf.FloorToInt(appetite);
            if (meals > 0)
            {
                // 모자란 만큼은 빚으로 남기지 않는다
                appetite -= meals;
                int stock = FoodStock;
                wallet.TrySpend(new[] { new ResourceAmount(Food, Mathf.Min(meals, stock)) });
                if (stock <= meals) IsHungry = true;
            }
            if (IsHungry && FoodStock >= Map.FoodToRecover) IsHungry = false;
        }

        private void Grow(float deltaTime)
        {
            if (residents >= capacity || IsHungry || FoodStock < Map.FoodToRecover)
            {
                growth = 0f;
                return;
            }

            growth += deltaTime;
            while (growth >= Map.ResidentSeconds && residents < capacity)
            {
                growth -= Map.ResidentSeconds;
                residents++;
            }
        }

        private static bool IsOpen(Structure structure)
        {
            return !structure.IsSwitchedOff && structure.IsPowered
                   && !(structure is ProductionBuilding facility && !facility.HasWork);
        }

        private void Assign()
        {
            jobs.Clear();
            working = 0;
            needed = 0;
            foreach (Structure structure in registry.Placed)
            {
                if (structure.Workers <= 0) continue;

                if (IsOpen(structure)) jobs.Add(structure);
                else structure.SetStaff(0, 0f);
            }

            int remaining = residents;
            // 목록에 없는 자원을 만드는 곳은 맨 뒤다. 같은 순서에서는 먼저 지은 곳부터다
            for (int rank = 0; rank <= order.Count; rank++)
            {
                foreach (Structure structure in jobs)
                {
                    if (GetRank(structure) != rank) continue;

                    int count = Mathf.Min(structure.Workers, remaining);
                    remaining -= count;
                    working += count;
                    needed += structure.Workers;
                    float ratio = (float)count / structure.Workers;
                    if (IsHungry && structure.Definition.JobProduct != Food) ratio *= Map.HungrySpeed;
                    structure.SetStaff(count, ratio);
                }
            }
        }

        private int GetRank(Structure structure)
        {
            int rank = order.IndexOf(structure.Definition.JobProduct);
            return rank >= 0 ? rank : order.Count;
        }
    }
}
