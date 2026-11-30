using System;
using System.IO;
using TowerDefense.Game;
using UnityEngine;

namespace TowerDefense.Saving
{
    /// <summary>
    /// 이어할 판의 저장 파일. 저장 칸은 진행 데이터마다 하나다. 쓰다가 꺼져도 앞의 저장이 남도록, 새 파일에 쓴 뒤
    /// 바꿔 넣는다.
    /// </summary>
    public static class SaveFile
    {
        public static string GetPath(CampaignDefinition campaign)
        {
            return Path.Combine(Application.persistentDataPath, "saves", campaign.name + ".json");
        }

        public static bool Exists(CampaignDefinition campaign)
        {
            return File.Exists(GetPath(campaign));
        }

        public static bool Write(CampaignDefinition campaign, MatchSave save)
        {
            try
            {
                string path = GetPath(campaign);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string temporary = path + ".new";
                File.WriteAllText(temporary, JsonUtility.ToJson(save));
                if (File.Exists(path)) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
                return true;
            }
            catch (Exception error)
            {
                Debug.LogWarning($"판을 저장하지 못했습니다: {error.Message}");
                return false;
            }
        }

        /// <summary>저장한 판을 읽는다.</summary>
        /// <param name="problem">읽지 못한 이유. 저장이 없으면 null</param>
        /// <returns>저장이 없거나 읽지 못하면 null</returns>
        public static MatchSave Read(CampaignDefinition campaign, out string problem)
        {
            problem = null;
            if (!Exists(campaign)) return null;

            try
            {
                var save = JsonUtility.FromJson<MatchSave>(File.ReadAllText(GetPath(campaign)));
                if (save != null && save.format == MatchSave.CurrentFormat) return save;

                problem = "저장한 형식이 지금 게임과 다릅니다";
            }
            catch (Exception error)
            {
                Debug.LogWarning($"저장한 판을 읽지 못했습니다: {error.Message}");
                problem = "저장 파일이 손상되었습니다";
            }
            return null;
        }

        public static void Delete(CampaignDefinition campaign)
        {
            string path = GetPath(campaign);
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
