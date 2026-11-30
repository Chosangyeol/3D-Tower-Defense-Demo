namespace TowerDefense.Structures
{
    /// <summary>하단 설치 막대의 분류. 순서가 화면의 순서다.</summary>
    public enum BuildCategory
    {
        Basic,      // 벽, 마력탑, 집처럼 특수 기능이 없는 건물
        Tower,
        Production, // 자원을 생산하거나 가공하는 시설
        Special     // 연구소처럼 특수 기능이 있는 건물
    }

    public static class BuildCategoryExtensions
    {
        public static string ToLabel(this BuildCategory category)
        {
            switch (category)
            {
                case BuildCategory.Basic: return "기본";
                case BuildCategory.Tower: return "타워";
                case BuildCategory.Production: return "생산";
                case BuildCategory.Special: return "특수";
                default: return category.ToString();
            }
        }
    }
}
