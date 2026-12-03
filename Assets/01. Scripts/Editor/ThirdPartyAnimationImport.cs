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

        // 서기와 공격은 몸이 돌고 내딛고 앉는다. 게임은 루트 모션을 쓰지 않으므로 이 움직임을 자세에 넣지 않으면
        // 몸통은 그대로인 채 팔다리만 움직인다. 서기와 공격이 같은 방향으로 이어지도록 둘 다 원본의 방향을 쓴다
        private void OnPreprocessAnimation()
        {
            if (!assetPath.Contains(StaffMotions)) return;
            // 제자리 반복인 달리기와 점프는 원래 설정 그대로 둔다
            if (assetPath.Contains("_Run") || assetPath.Contains("_jump")) return;

            var importer = (ModelImporter)assetImporter;
            ModelImporterClipAnimation[] clips = importer.clipAnimations;
            if (clips.Length == 0) clips = importer.defaultClipAnimations;
            foreach (ModelImporterClipAnimation clip in clips)
            {
                clip.lockRootRotation = true;
                clip.keepOriginalOrientation = true;
                clip.lockRootHeightY = true;
                clip.keepOriginalPositionY = true;
                clip.lockRootPositionXZ = true;
                clip.keepOriginalPositionXZ = true;
            }
            importer.clipAnimations = clips;
        }
    }
}
