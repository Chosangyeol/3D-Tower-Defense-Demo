using System;
using System.Collections.Generic;
using UnityEngine;

namespace TowerDefense.Records
{
    /// <summary>
    /// 끝난 판 하나의 기록. 결과 화면과 시작 화면의 기록이 보여주며, 파일에 남긴다. 데이터가 바뀌어도 지난 기록을
    /// 읽을 수 있게 이름과 색을 그대로 적는다. 제약의 에셋 이름은 나중의 보상 조건에 쓸 수 있게 함께 남긴다.
    /// 필드 이름은 파일에 저장되므로 바꾸면 지난 기록을 읽지 못한다.
    /// </summary>
    [Serializable]
    public class MatchReport
    {
        /// <summary>획득 속도는 지난 이만큼(초)의 평균이다.</summary>
        public const float RateSeconds = 60f;

        [Serializable]
        public class Resource
        {
            public string name;
            public Color color;
        }

        [Serializable]
        public class Augment
        {
            public string name;
            public int count;
            public bool superior;
        }

        [Serializable]
        public class Research
        {
            public string branch;
            public string names;
        }

        /// <summary>끝난 날짜와 시각.</summary>
        public string playedAt;
        public bool victory;
        public float seconds;
        public int score;
        public float baseHealth;
        public float baseMax;
        public int kills;
        public int raidsRepelled;
        public int raidCount;
        public int nestsDestroyed;
        public int nestsTotal;
        public int deaths;
        public List<string> constraintIds = new List<string>();
        public List<string> constraintNames = new List<string>();
        public List<Augment> augments = new List<Augment>();
        public List<Research> research = new List<Research>();
        public int researchDone;
        public int researchTotal;
        public List<Resource> resources = new List<Resource>();
        /// <summary>resources에서 식량의 순서. 없으면 -1.</summary>
        public int food = -1;
        public List<MatchSample> samples = new List<MatchSample>();
        /// <summary>대습격이 온 시각(초).</summary>
        public List<float> raidTimes = new List<float>();

        /// <summary>그 기록까지의 분당 획득량. 지난 RateSeconds 안의 기록과 견준다. 첫 기록은 0.</summary>
        public float GetGainRate(int index, int resource)
        {
            if (index <= 0 || index >= samples.Count) return 0f;

            int from = index - 1;
            while (from > 0 && samples[index].time - samples[from - 1].time <= RateSeconds + 0.5f) from--;
            float span = samples[index].time - samples[from].time;
            if (span <= 0f) return 0f;

            return (samples[index].GetGained(resource) - samples[from].GetGained(resource)) * 60f / span;
        }
    }

    /// <summary>한 시각의 창고와 마을의 상태. 자원의 순서는 기록의 resources를 따른다.</summary>
    [Serializable]
    public class MatchSample
    {
        /// <summary>판의 시각(초).</summary>
        public float time;
        public int[] stock = new int[0];
        /// <summary>그때까지 새로 얻은 양의 합.</summary>
        public int[] gained = new int[0];
        public int residents;
        public int capacity;
        public int powerDemand;
        public int powerSupply;

        // 뒤에 처음 생긴 자원은 앞의 기록에 없다
        public int GetStock(int resource)
        {
            return resource >= 0 && resource < stock.Length ? stock[resource] : 0;
        }

        public int GetGained(int resource)
        {
            return resource >= 0 && resource < gained.Length ? gained[resource] : 0;
        }
    }
}
