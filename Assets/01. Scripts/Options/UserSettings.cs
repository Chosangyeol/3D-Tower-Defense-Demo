using System;
using UnityEngine;

namespace TowerDefense.Options
{
    /// <summary>
    /// 플레이어의 개인 설정: 시점, 탑뷰 이동, 화면 크기. 게임 데이터가 아니라 이 PC에 저장한다.
    /// 키 설정은 GameInput이 맡는다. 값을 바꾸면 바로 저장하고 Changed로 알린다.
    /// </summary>
    public static class UserSettings
    {
        public const float MinLook = 0.2f;
        public const float MaxLook = 3f;
        public const float MinPan = 0.5f;
        public const float MaxPan = 2f;
        public const float MinUiScale = 0.8f;
        public const float MaxUiScale = 1.2f;

        private const string Prefix = "settings.";
        private const string LookKey = Prefix + "lookSensitivity";
        private const string InvertKey = Prefix + "invertY";
        private const string FirstPersonKey = Prefix + "firstPerson";
        private const string PanKey = Prefix + "panSpeed";
        private const string EdgeKey = Prefix + "edgeScroll";
        private const string UiKey = Prefix + "uiScale";
        private const string WidthKey = Prefix + "width";
        private const string HeightKey = Prefix + "height";
        private const string FullScreenKey = Prefix + "fullScreen";
        private const string VSyncKey = Prefix + "vsync";

        /// <summary>설정을 바꾸거나 되돌렸을 때.</summary>
        public static event Action Changed;

        // 매 프레임 읽는 값은 저장소를 다시 읽지 않게 담아 둔다
        private static bool loaded;
        private static float look;
        private static bool invert;
        private static bool firstPerson;
        private static float pan;
        private static bool edge;
        private static float uiScale;

        /// <summary>시점 감도의 배율.</summary>
        public static float LookSensitivity
        {
            get { Load(); return look; }
            set => SetFloat(LookKey, Mathf.Clamp(value, MinLook, MaxLook));
        }

        /// <summary>마우스를 올리면 아래를 본다.</summary>
        public static bool InvertY
        {
            get { Load(); return invert; }
            set => SetBool(InvertKey, value);
        }

        /// <summary>전투 모드를 1인칭으로 본다. 기본은 뒤에서 보는 3인칭이다.</summary>
        public static bool FirstPerson
        {
            get { Load(); return firstPerson; }
            set => SetBool(FirstPersonKey, value);
        }

        /// <summary>탑뷰 이동 속도의 배율.</summary>
        public static float PanSpeed
        {
            get { Load(); return pan; }
            set => SetFloat(PanKey, Mathf.Clamp(value, MinPan, MaxPan));
        }

        /// <summary>마우스를 화면 가장자리에 대면 탑뷰가 움직인다.</summary>
        public static bool EdgeScroll
        {
            get { Load(); return edge; }
            set => SetBool(EdgeKey, value);
        }

        /// <summary>화면 글자와 패널의 크기 배율.</summary>
        public static float UiScale
        {
            get { Load(); return uiScale; }
            set => SetFloat(UiKey, Mathf.Clamp(value, MinUiScale, MaxUiScale));
        }

        /// <summary>해상도나 전체 화면을 고른 적이 있는지 여부. 없으면 실행 환경의 것을 그대로 쓴다.</summary>
        public static bool HasResolution => PlayerPrefs.HasKey(WidthKey) || PlayerPrefs.HasKey(FullScreenKey);

        public static Vector2Int Resolution
        {
            get => new Vector2Int(PlayerPrefs.GetInt(WidthKey, Screen.width), PlayerPrefs.GetInt(HeightKey, Screen.height));
            set
            {
                PlayerPrefs.SetInt(WidthKey, value.x);
                PlayerPrefs.SetInt(HeightKey, value.y);
                Save();
            }
        }

        public static bool FullScreen
        {
            get => PlayerPrefs.GetInt(FullScreenKey, Screen.fullScreen ? 1 : 0) != 0;
            set => SetBool(FullScreenKey, value);
        }

        public static bool HasVSync => PlayerPrefs.HasKey(VSyncKey);

        public static bool VSync
        {
            get => PlayerPrefs.GetInt(VSyncKey, QualitySettings.vSyncCount > 0 ? 1 : 0) != 0;
            set => SetBool(VSyncKey, value);
        }

        /// <summary>시점 설정을 기본값으로 되돌린다.</summary>
        public static void ResetControls()
        {
            Delete(LookKey, InvertKey, FirstPersonKey);
        }

        /// <summary>화면 설정을 기본값으로 되돌린다.</summary>
        public static void ResetDisplay()
        {
            Delete(WidthKey, HeightKey, FullScreenKey, VSyncKey);
        }

        /// <summary>글자·패널 크기와 탑뷰 이동 설정을 기본값으로 되돌린다.</summary>
        public static void ResetInterface()
        {
            Delete(UiKey, EdgeKey, PanKey);
        }

        private static void Delete(params string[] keys)
        {
            foreach (string key in keys) PlayerPrefs.DeleteKey(key);
            Save();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget()
        {
            loaded = false;
            Changed = null;
        }

        private static void Load()
        {
            if (loaded) return;

            loaded = true;
            look = PlayerPrefs.GetFloat(LookKey, 1f);
            invert = PlayerPrefs.GetInt(InvertKey, 0) != 0;
            firstPerson = PlayerPrefs.GetInt(FirstPersonKey, 0) != 0;
            pan = PlayerPrefs.GetFloat(PanKey, 1f);
            edge = PlayerPrefs.GetInt(EdgeKey, 1) != 0;
            uiScale = PlayerPrefs.GetFloat(UiKey, 1f);
        }

        private static void SetFloat(string key, float value)
        {
            // 0.1씩 바꿔도 어긋나지 않게 소수 둘째 자리에서 맞춘다
            PlayerPrefs.SetFloat(key, Mathf.Round(value * 100f) / 100f);
            Save();
        }

        private static void SetBool(string key, bool value)
        {
            PlayerPrefs.SetInt(key, value ? 1 : 0);
            Save();
        }

        private static void Save()
        {
            PlayerPrefs.Save();
            loaded = false;
            Changed?.Invoke();
        }
    }
}
