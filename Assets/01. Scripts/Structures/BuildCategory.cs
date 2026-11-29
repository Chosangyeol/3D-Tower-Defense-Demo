namespace TowerDefense.Structures
{
    /// <summary>하단 설치 막대의 분류. 순서가 화면의 순서다.</summary>
    public enum BuildCategory
    {
        Basic,   // 특수 기능이 없는 건물 (자원 채집 시설 등)
        Tower,
        Special  // 연구소처럼 특수 기능이 있는 건물
    }

    public static class BuildCategoryExtensions
    {
        public static string ToLabel(this BuildCategory category)
        {
            switch (category)
            {
                case BuildCategory.Basic: return "기본";
                case BuildCategory.Tower: return "타워";
                case BuildCategory.Special: return "특수";
                default: return category.ToString();
            }
        }
    }
}
