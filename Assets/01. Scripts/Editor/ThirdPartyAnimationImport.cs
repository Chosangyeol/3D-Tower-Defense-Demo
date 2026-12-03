using UnityEditor;

namespace TowerDefense.EditorTools
{
    /// <summary>
    /// 원래 Generic인 에셋 스토어의 동작을 사람 모형에 옮겨 쓸 수 있게 Humanoid로 가져온다. 파일과 .meta는 저장소에
    /// 올리지 않으므로, 어느 PC에서나 같은 설정이 되도록 여기서 정한다.
    /// </summary>
    public class ThirdPartyAnimationImport : AssetPostprocessor
    {
        private const string StaffMotions = "/ThirdParty/RPG Motion Master_Female/";

        private void OnPreprocessModel()
        {
            if (!assetPath.Contains(StaffMotions)) return;

            var importer = (ModelImporter)assetImporter;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            // 함께 들어 있는 인형은 쓰지 않는다
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
        }
    }
}
