using TowerDefense.Structures;

namespace TowerDefense.Buildings
{
    /// <summary>
    /// 설치된 건물. 1레벨로 지어지고, StructureBuilder를 통해 비용을 내고 레벨을 올린다.
    /// </summary>
    public class Building : Structure
    {
        private int level = 1;

        public new BuildingDefinition Definition => base.Definition as BuildingDefinition;
        public override int Level => level;
        public bool IsMaxLevel => Definition == null || level >= Definition.MaxLevel;

        public void RaiseLevel()
        {
            if (!IsMaxLevel) level++;
        }

        public override string Describe()
        {
            if (Definition == null) return "";

            string text = Definition.GetDescription(level);
            if (!IsMaxLevel) text += $"\n다음 레벨: {Definition.GetDescription(level + 1)}";
            return text;
        }
    }
}
