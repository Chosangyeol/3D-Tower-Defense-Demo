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

            string text = DescribeLevel(level);
            if (!IsMaxLevel) text += $"\n다음 레벨: {DescribeLevel(level + 1)}";
            return text;
        }

        /// <summary>그 레벨에서 할 수 있는 것. 지금 적용되는 효과를 반영하려면 다시 정의한다.</summary>
        protected virtual string DescribeLevel(int value)
        {
            return Definition.GetDescription(value);
        }
    }
}
