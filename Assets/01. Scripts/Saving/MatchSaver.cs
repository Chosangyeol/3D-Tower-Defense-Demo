using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TowerDefense.Augments;
using TowerDefense.Buildings;
using TowerDefense.CameraSystem;
using TowerDefense.Combat;
using TowerDefense.Economy;
using TowerDefense.Enemies;
using TowerDefense.Game;
using TowerDefense.Magic;
using TowerDefense.Nests;
using TowerDefense.Placement;
using TowerDefense.Player;
using TowerDefense.Population;
using TowerDefense.Records;
using TowerDefense.Spawning;
using TowerDefense.Structures;
using TowerDefense.Upgrades;
using TowerDefense.Vision;
using TowerDefense.World;
using UnityEngine;

namespace TowerDefense.Saving
{
    /// <summary>
    /// 진행 중인 판을 저장하고 되살린다. 무엇을 어떤 순서로 되살릴지는 여기에서만 정하고, 각 상태를 읽고 쓰는 일은
    /// 그 상태를 가진 컴포넌트의 Capture·Restore가 맡는다.
    /// 진행 데이터의 간격마다와 게임을 끝낼 때 저장하고, 판이 끝나면 저장을 지운다. 시작 화면으로 나갈 때의 저장은
    /// 메뉴(PauseMenu)가 부른다. 날아가는 투사체와 시전 중인 스킬은 저장하지 않는다.
    /// 되살릴 때는 같은 맵 번호와 제약으로 씬을 다시 불러온 뒤 바로 일시정지하고, 시간이 멈춘 첫 프레임의 처리가
    /// 끝난 뒤에 상태를 덮어쓴다. 멈추기 전의 프레임에 흐른 시간은 덮어쓸 때 사라진다.
    /// </summary>
    // 다른 것들이 그 프레임의 처리를 마친 뒤에 덮어쓴다
    [DefaultExecutionOrder(20000)]
    public class MatchSaver : MonoBehaviour
    {
        // 시간이 멈추지 않아도 이만큼의 프레임이 지나면 되살린다
        private const int MaxWaitFrames = 10;

        [SerializeField] private GameSetup setup;
        [SerializeField] private MatchController match;
        [SerializeField] private EnemyNavigation navigation;
        [SerializeField] private MapGenerator generator;
        [SerializeField] private RunConstraints constraints;
        [SerializeField] private GameSpeed speed;
        [SerializeField] private EnemySpawner spawner;
        [SerializeField] private ResearchState research;
        [SerializeField] private AugmentSystem augments;
        [SerializeField] private BuildMenu menu;
        [SerializeField] private StructureBuilder builder;
        [SerializeField] private ResourceWallet wallet;
        [SerializeField] private RewardDispenser rewards;
        [SerializeField] private PopulationSystem population;
        [SerializeField] private Health baseHealth;
        [SerializeField] private PlayerLife life;
        [SerializeField] private FirstPersonController movement;
        [SerializeField] private PlayerMana mana;
        [SerializeField] private PlayerSkills skills;
        [SerializeField] private FogOfWar fog;
        [SerializeField] private MatchRecorder recorder;
        [SerializeField] private TopDownCameraController cameraRig;
        [SerializeField] private NestSystem nests;
        [SerializeField] private RoamingElites elites;

        private DataCatalog catalog;
        private MatchSave resuming;
        private int waited;
        // 다음에 저장하는 판의 시각
        private float nextAutoSave;

        /// <summary>되살린 판인지 여부.</summary>
        public bool IsResumed { get; private set; }

        /// <summary>저장한 이름으로 데이터를 찾는 곳.</summary>
        public DataCatalog Catalog
        {
            get
            {
                if (catalog != null) return catalog;

                catalog = new DataCatalog();
                catalog.Add(setup.Map);
                catalog.Add(setup.Campaign);
                foreach (StructureDefinition entry in menu.Entries) catalog.Add(entry);
                foreach (SkillDefinition skill in skills.Skills) catalog.Add(skill);
                return catalog;
            }
        }

        /// <summary>
        /// 지금 저장할 수 있는지 여부. 판의 시간이 흐르기 시작해 끝나지 않았어야 한다. 시작 화면에서는 저장하지 않는다.
        /// </summary>
        public bool CanSave => navigation.HasBase && match.Result == MatchResult.InProgress && resuming == null
                               && spawner.Elapsed > 0f;

        /// <summary>저장한 판이 있는지 여부. 읽지 못하는 저장도 있는 것이다.</summary>
        public bool HasSave => SaveFile.Exists(setup.Campaign);

        /// <summary>지금 상태를 저장 파일에 쓴다.</summary>
        public bool Save()
        {
            return CanSave && SaveFile.Write(setup.Campaign, Capture());
        }

        /// <summary>이어할 수 있는 저장을 읽는다.</summary>
        /// <param name="problem">저장이 있는데 이어할 수 없는 이유</param>
        /// <returns>저장이 없거나 이어할 수 없으면 null</returns>
        public MatchSave ReadSave(out string problem)
        {
            MatchSave save = SaveFile.Read(setup.Campaign, out problem);
            if (save == null) return null;

            problem = FindProblem(save);
            return problem == null ? save : null;
        }

        public void DeleteSave()
        {
            SaveFile.Delete(setup.Campaign);
        }

        /// <summary>지금 상태를 저장하는 모양으로 만든다.</summary>
        public MatchSave Capture()
        {
            var save = new MatchSave
            {
                campaign = setup.Campaign.name,
                map = setup.Map.name,
                savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
                score = constraints.Score,
                seed = generator.Seed,
                constraints = constraints.Active.Select(constraint => constraint.name).ToList(),
                baseHealth = baseHealth.Current
            };
            spawner.Capture(save.clock);
            save.clock.fast = speed.IsFast;
            save.research = research.Done.Select(upgrade => upgrade.name).ToList();
            augments.Capture(save.augments);
            builder.Capture(save.structures);
            wallet.Capture(save.wallet);
            rewards.Capture(save.wallet.remainders);
            population.Capture(save.population);
            life.Capture(save.player);
            movement.Capture(save.player);
            save.player.mana = mana.Current;
            skills.Capture(save.player.cooldowns);
            save.explored = fog.Capture();
            recorder.Capture(save.record);
            cameraRig.Capture(save.camera);
            var order = new List<Enemy>();
            spawner.CaptureEnemies(save.combat.enemies, order);
            spawner.CaptureRaids(save.combat);
            nests.Capture(save.combat, order);
            elites.Capture(save.combat, order);
            return save;
        }

        /// <summary>
        /// 그 저장을 지금 게임에서 되살릴 수 있는지 확인한다. 일부만 되살리지 않도록 이름을 모두 확인한다.
        /// </summary>
        /// <returns>되살릴 수 없는 이유. 되살릴 수 있으면 null</returns>
        public string FindProblem(MatchSave save)
        {
            if (save == null) return "저장한 판이 없습니다";
            if (save.format != MatchSave.CurrentFormat) return "저장한 형식이 지금 게임과 다릅니다";
            if (save.campaign != setup.Campaign.name || save.map != setup.Map.name) return "다른 맵이나 진행의 저장입니다";

            var missing = new List<string>();
            Require<ConstraintDefinition>(save.constraints, missing);
            Require<UpgradeDefinition>(save.research, missing);
            Require<AugmentDefinition>(save.augments.acquired.Select(stack => stack.augment), missing);
            Require<AugmentDefinition>(save.augments.choices, missing);
            Require<StructureDefinition>(save.structures.Select(state => state.definition), missing);
            Require<AttachmentDefinition>(save.structures.Select(state => state.attachment)
                .Where(attachment => !string.IsNullOrEmpty(attachment)), missing);
            Require<ResourceDefinition>(save.structures.SelectMany(state => state.paid)
                .Concat(save.wallet.stock).Concat(save.wallet.reserves).Concat(save.record.gained)
                .Select(amount => amount.resource), missing);
            Require<ResourceDefinition>(save.population.jobOrder, missing);
            Require<ResourceDefinition>(save.wallet.remainders.Select(value => value.name), missing);
            Require<SkillDefinition>(save.player.cooldowns.Select(value => value.name), missing);
            Require<EnemyDefinition>(save.combat.enemies.Select(enemy => enemy.definition), missing);
            Require<EnemyAbility>(save.combat.enemies.SelectMany(enemy => enemy.abilities)
                .Select(ability => ability.ability), missing);
            if (save.combat.raids.Any(raid => !Matches(raid))) missing.Add("대습격의 구성");
            return missing.Count > 0 ? $"게임에서 사라진 데이터가 있습니다: {string.Join(", ", missing.Distinct())}" : null;
        }

        /// <summary>그 저장으로 씬을 다시 불러온다. 되살릴 수 없으면 이유를 돌려주고 아무것도 하지 않는다.</summary>
        public string Continue(MatchSave save)
        {
            string problem = FindProblem(save);
            if (problem != null) return problem;

            SceneStart.Resume = save;
            match.Restart(SceneEntry.Continue);
            return null;
        }

        // 저장한 대습격의 묶음이 지금 데이터에 있는지 확인한다
        private bool Matches(RaidState raid)
        {
            if (raid.number < 1 || raid.number > setup.Campaign.Raids.Count) return false;

            int groups = setup.Campaign.Raids[raid.number - 1].Groups.Count;
            return raid.waiting.Append(raid.current).SelectMany(batch => batch.lanes)
                .All(lane => lane.group >= 0 && lane.group < groups);
        }

        private void Require<T>(IEnumerable<string> names, List<string> missing) where T : TowerDefense.Data.GameData
        {
            foreach (string name in names)
            {
                if (Catalog.Find<T>(name) == null) missing.Add(name);
            }
        }

        private void OnEnable()
        {
            match.Ended += OnMatchEnded;
        }

        private void OnDisable()
        {
            match.Ended -= OnMatchEnded;
        }

        // 끝난 판은 이어할 수 없다
        private void OnMatchEnded(MatchResult result)
        {
            DeleteSave();
        }

        private void Update()
        {
            if (!CanSave || spawner.Elapsed < nextAutoSave) return;

            Save();
            ScheduleAutoSave();
        }

        // 늦어진 만큼 밀리지 않게 간격의 배수에 맞춘다
        private void ScheduleAutoSave()
        {
            float interval = setup.Campaign.AutoSaveSeconds;
            nextAutoSave = (Mathf.Floor(spawner.Elapsed / interval) + 1f) * interval;
        }

        // 창을 닫거나 게임을 끝낼 때
        private void OnApplicationQuit()
        {
            Save();
        }

        private void Start()
        {
            ScheduleAutoSave();
            resuming = SceneStart.Resume;
            SceneStart.Resume = null;
            // 배치 모드에서 일시정지한 채 시작한다
            if (resuming != null) speed.Restore(resuming.clock.fast, true);
        }

        private void LateUpdate()
        {
            if (resuming == null || !navigation.HasBase) return;
            // 멈추라고 한 프레임에는 지난 시간이 남아 있어, 되살린 값이 다시 흐른다
            if (Time.deltaTime > 0f && ++waited < MaxWaitFrames) return;

            MatchSave save = resuming;
            resuming = null;
            Apply(save);
        }

        // 효과(연구, 증강)를 먼저 적용해야 설치물과 플레이어의 수치가 맞는다
        private void Apply(MatchSave save)
        {
            research.Restore(save.research.Select(Catalog.Find<UpgradeDefinition>));
            augments.Restore(save.augments, Catalog);
            builder.Restore(save.structures, Catalog);
            // 설치물을 놓은 뒤에 창고를 맞춰, 되살리는 동안 자원이 쓰이지 않게 한다
            wallet.Restore(save.wallet, Catalog);
            rewards.Restore(save.wallet.remainders, Catalog);
            population.Restore(save.population, Catalog);
            spawner.Restore(save.clock);
            // 처음 세운 적을 치운 뒤, 둥지와 대습격을 맞추고 저장한 적을 넣는다. 설치물은 이미 놓여 있다
            spawner.Clear();
            nests.Restore(save.combat);
            spawner.RestoreRaids(save.combat);
            List<Enemy> enemies = spawner.RestoreEnemies(save.combat.enemies, Catalog);
            nests.RestoreGuards(save.combat.enemies, enemies);
            elites.Restore(save.combat, enemies);
            baseHealth.Restore(save.baseHealth);
            life.Restore(save.player);
            movement.Restore(save.player);
            mana.Restore(save.player.mana);
            skills.Restore(save.player.cooldowns, Catalog);
            fog.Restore(save.explored);
            recorder.Restore(save.record, Catalog);
            cameraRig.Restore(save.camera);
            // 고르던 증강이 있으면 그 화면이 이어서 열린다
            augments.ResumeOffer();
            ScheduleAutoSave();
            IsResumed = true;
        }
    }
}
