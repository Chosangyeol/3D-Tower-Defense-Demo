using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TowerDefense.Records;
using UnityEngine;

namespace TowerDefense.Game
{
    /// <summary>
    /// 판과 판 사이에 남는 기록: 클리어 횟수, 가장 오래 버틴 시간, 최고 난이도 클리어, 선택한 제약, 지난 판의 결과.
    /// 진행 데이터(에셋 이름)별로 저장한다. 지난 판의 결과는 크므로 파일에, 나머지는 PlayerPrefs에 둔다.
    /// 영구 성장은 아직 정해지지 않아 저장하지 않는다.
    /// </summary>
    public static class RunRecord
    {
        public static int ClearCount(CampaignDefinition campaign)
        {
            return PlayerPrefs.GetInt(Key(campaign, "clearCount"), 0);
        }

        /// <summary>가장 오래 버틴 시간(초).</summary>
        public static int BestSeconds(CampaignDefinition campaign)
        {
            return PlayerPrefs.GetInt(Key(campaign, "bestSeconds"), 0);
        }

        /// <summary>클리어한 판 중 가장 높은 난이도 점수.</summary>
        public static int BestScore(CampaignDefinition campaign)
        {
            return PlayerPrefs.GetInt(Key(campaign, "bestScore"), 0);
        }

        /// <summary>한 번이라도 클리어해야 제약을 고를 수 있다.</summary>
        public static bool IsConstraintUnlocked(CampaignDefinition campaign)
        {
            return ClearCount(campaign) > 0;
        }

        public static void Register(CampaignDefinition campaign, bool cleared, int survivedSeconds, int score)
        {
            PlayerPrefs.SetInt(Key(campaign, "bestSeconds"), Mathf.Max(BestSeconds(campaign), survivedSeconds));
            if (cleared)
            {
                PlayerPrefs.SetInt(Key(campaign, "bestScore"), Mathf.Max(BestScore(campaign), score));
                PlayerPrefs.SetInt(Key(campaign, "clearCount"), ClearCount(campaign) + 1);
            }
            PlayerPrefs.Save();
        }

        /// <summary>선택해 둔 제약. 아직 클리어하지 않았으면 비어 있다.</summary>
        public static List<ConstraintDefinition> SelectedConstraints(CampaignDefinition campaign)
        {
            if (!IsConstraintUnlocked(campaign)) return new List<ConstraintDefinition>();

            var names = new HashSet<string>(PlayerPrefs.GetString(Key(campaign, "constraints"), string.Empty).Split('\n'));
            return campaign.Constraints.Where(c => c != null && names.Contains(c.name)).ToList();
        }

        public static void SaveSelection(CampaignDefinition campaign, IEnumerable<ConstraintDefinition> selected)
        {
            PlayerPrefs.SetString(Key(campaign, "constraints"), string.Join("\n", selected.Select(c => c.name)));
            PlayerPrefs.Save();
        }

        /// <summary>끝낸 판의 결과. 최근 것이 앞이다.</summary>
        public static List<MatchReport> History(CampaignDefinition campaign)
        {
            string path = HistoryPath(campaign);
            if (!File.Exists(path)) return new List<MatchReport>();

            try
            {
                HistoryFile file = JsonUtility.FromJson<HistoryFile>(File.ReadAllText(path));
                return file?.matches ?? new List<MatchReport>();
            }
            catch (Exception error)
            {
                // 읽지 못하는 기록은 보여주지 않는다. 다음에 저장할 때 새로 쓴다
                Debug.LogWarning($"지난 판의 기록을 읽지 못했습니다: {error.Message}");
                return new List<MatchReport>();
            }
        }

        /// <summary>끝낸 판의 결과를 남긴다. 진행 데이터의 수를 넘으면 오래된 것부터 버린다.</summary>
        public static void AddReport(CampaignDefinition campaign, MatchReport report)
        {
            List<MatchReport> matches = History(campaign);
            matches.Insert(0, report);
            if (matches.Count > campaign.HistoryCount)
            {
                matches.RemoveRange(campaign.HistoryCount, matches.Count - campaign.HistoryCount);
            }
            try
            {
                string path = HistoryPath(campaign);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                // 쓰는 도중에 꺼져도 지난 기록이 남도록 임시 파일에 쓴 뒤 바꾼다
                string temporary = path + ".new";
                File.WriteAllText(temporary, JsonUtility.ToJson(new HistoryFile { matches = matches }));
                if (File.Exists(path)) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
            }
            catch (Exception error)
            {
                Debug.LogWarning($"판의 기록을 저장하지 못했습니다: {error.Message}");
            }
        }

        /// <summary>지난 판의 결과를 저장하는 파일.</summary>
        public static string HistoryPath(CampaignDefinition campaign)
        {
            return Path.Combine(Application.persistentDataPath, "records", campaign.name + ".json");
        }

        public static void Reset(CampaignDefinition campaign)
        {
            string history = HistoryPath(campaign);
            if (File.Exists(history)) File.Delete(history);
            // bestWave는 웨이브 방식이던 때의 기록이다
            foreach (string field in new[] { "clearCount", "bestSeconds", "bestWave", "bestScore", "constraints" })
            {
                PlayerPrefs.DeleteKey(Key(campaign, field));
            }
            PlayerPrefs.Save();
        }

        [Serializable]
        private class HistoryFile
        {
            public List<MatchReport> matches = new List<MatchReport>();
        }

        private static string Key(CampaignDefinition campaign, string field)
        {
            return $"run.{campaign.name}.{field}";
        }
    }
}
