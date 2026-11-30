using System.Collections.Generic;
using System.Linq;
using TowerDefense.Augments;
using TowerDefense.Buildings;
using TowerDefense.Economy;
using TowerDefense.Enemies;
using TowerDefense.Game;
using TowerDefense.Magic;
using TowerDefense.Structures;
using TowerDefense.Upgrades;

namespace TowerDefense.Saving
{
    /// <summary>
    /// 저장 칸. 저장 파일을 읽고 쓰고 지우며, 그 저장을 지금의 데이터로 되살릴 수 있는지 확인한다.
    /// 게임 구성 데이터만으로 동작해 시작 화면의 씬과 게임 씬이 함께 쓴다.
    /// </summary>
    public class SaveSlot
    {
        private readonly GameContentDefinition content;
        private DataCatalog catalog;

        public SaveSlot(GameContentDefinition content)
        {
            this.content = content;
        }

        /// <summary>저장한 이름으로 데이터를 찾는 곳.</summary>
        public DataCatalog Catalog
        {
            get
            {
                if (catalog != null) return catalog;

                catalog = new DataCatalog();
                catalog.Add(content);
                return catalog;
            }
        }

        /// <summary>저장한 판이 있는지 여부. 읽지 못하는 저장도 있는 것이다.</summary>
        public bool Exists => SaveFile.Exists(content.Campaign);

        public bool Write(MatchSave save)
        {
            return SaveFile.Write(content.Campaign, save);
        }

        /// <summary>이어할 수 있는 저장을 읽는다.</summary>
        /// <param name="problem">저장이 있는데 이어할 수 없는 이유</param>
        /// <returns>저장이 없거나 이어할 수 없으면 null</returns>
        public MatchSave Read(out string problem)
        {
            MatchSave save = SaveFile.Read(content.Campaign, out problem);
            if (save == null) return null;

            problem = FindProblem(save);
            return problem == null ? save : null;
        }

        public void Delete()
        {
            SaveFile.Delete(content.Campaign);
        }

        /// <summary>
        /// 그 저장을 지금 게임에서 되살릴 수 있는지 확인한다. 일부만 되살리지 않도록 이름을 모두 확인한다.
        /// </summary>
        /// <returns>되살릴 수 없는 이유. 되살릴 수 있으면 null</returns>
        public string FindProblem(MatchSave save)
        {
            if (save == null) return "저장한 판이 없습니다";
            if (save.format != MatchSave.CurrentFormat) return "저장한 형식이 지금 게임과 다릅니다";
            if (save.campaign != content.Campaign.name || save.map != content.Map.name)
            {
                return "다른 맵이나 진행의 저장입니다";
            }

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

        // 저장한 대습격의 묶음이 지금 데이터에 있는지 확인한다
        private bool Matches(RaidState raid)
        {
            if (raid.number < 1 || raid.number > content.Campaign.Raids.Count) return false;

            int groups = content.Campaign.Raids[raid.number - 1].Groups.Count;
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
    }
}
