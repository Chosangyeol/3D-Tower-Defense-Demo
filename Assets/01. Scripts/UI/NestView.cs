using System.Collections.Generic;
using TowerDefense.Economy;
using TowerDefense.Enemies;
using TowerDefense.Game;
using TowerDefense.Nests;
using TowerDefense.Spawning;
using TowerDefense.Vision;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerDefense.UI
{
    /// <summary>
    /// 보이는 둥지의 레벨과 체력, 보이는 정예의 체력을 그 위에 보여준다. 정예의 예고와 둥지를 부숴
    /// 얻은 자원의 알림 글자도 만들며, 이것은 가운데 위의 안내가 보여준다.
    /// </summary>
    [DefaultExecutionOrder(MapMarkerLayer.Order)]
    public class NestView : MonoBehaviour
    {
        private class Tag
        {
            public VisualElement Anchor;
            public Label Name;
            public VisualElement Fill;
            // 이번 프레임에 쓰였는지 여부
            public bool Used;
        }

        // 둥지와 정예의 표시를 바닥에서 띄우는 높이
        private const float NestHeight = 6f;
        private const float EliteHeight = 3.2f;
        // 전투 모드에서는 이만큼 가까운 것만 보여준다
        private const float CombatRange = 90f;
        // 알림을 보여주는 시간(게임 속도와 상관없음)
        private const float NoticeSeconds = 4f;

        [SerializeField] private GameSetup setup;
        [SerializeField] private NestSystem nests;
        [SerializeField] private RoamingElites elites;
        [SerializeField] private EnemySpawner spawner;
        [SerializeField] private GameModeController modeController;
        [SerializeField] private Camera viewCamera;
        [SerializeField] private HudRoot hud;
        [SerializeField] private MapMarkerLayer layer;
        [SerializeField] private FogOfWar fog;

        private readonly Dictionary<Component, Tag> tags = new Dictionary<Component, Tag>();
        private readonly List<Component> unused = new List<Component>();
        private string notice = "";
        private float noticeUntil;

        /// <summary>지금 보여주는 알림. 없으면 빈 글자.</summary>
        public string Notice => Time.unscaledTime < noticeUntil ? notice : "";

        /// <summary>예고했거나 나타나 있는 정예의 안내. 없으면 빈 글자.</summary>
        public string DescribeElites()
        {
            string text = "";
            foreach (RoamingElites.Visit visit in elites.Visits)
            {
                if (text.Length > 0) text += "\n";
                text += visit.Enemy == null
                    ? $"정예 출현 {Clock(visit.Time - spawner.Elapsed)} 뒤 · 미니맵의 주황 십자"
                    : $"정예 출현 · {Clock(elites.GetStayLeft(visit))} 안에 처치하면 증강";
            }
            return text;
        }

        /// <summary>그 둥지나 정예의 표시를 찾는다. 보여주지 않으면 false.</summary>
        /// <param name="text">표시의 글자</param>
        public bool TryGetTag(Component target, out string text)
        {
            text = null;
            if (target == null || !tags.TryGetValue(target, out Tag tag)) return false;

            text = tag.Name.text;
            return true;
        }

        private void OnEnable()
        {
            nests.NestDestroyed += OnNestDestroyed;
        }

        private void OnDisable()
        {
            nests.NestDestroyed -= OnNestDestroyed;
        }

        private void OnNestDestroyed(Nest nest, IReadOnlyList<ResourceAmount> reward)
        {
            notice = $"{nest.Direction}쪽 둥지를 부쉈습니다 · {ResourceAmount.Describe(reward)}";
            noticeUntil = Time.unscaledTime + NoticeSeconds;
        }

        private void LateUpdate()
        {
            foreach (Tag tag in tags.Values) tag.Used = false;
            if (hud.IsVisible)
            {
                foreach (Nest nest in nests.Nests)
                {
                    if (!fog.IsAnyVisible(nest.Cell, Nest.HalfSize)) continue;

                    string state = nest.IsActive ? "" : " (조용함)";
                    Show(nest, nest.transform.position + Vector3.up * NestHeight, $"둥지 Lv.{nest.Level}{state}",
                        nest.Health.Current, nest.Health.Max, "tag--nest");
                }
                foreach (Enemy enemy in Enemy.Active)
                {
                    if (!enemy.IsAlive || !enemy.IsRevealed || !IsElite(enemy)) continue;

                    Show(enemy, enemy.transform.position + Vector3.up * EliteHeight, "정예", enemy.Health.Current,
                        enemy.Health.Max, "tag--elite");
                }
            }
            RemoveUnused();
        }

        // 정예는 떠도는 것과 둥지를 지키는 것이 있다
        private bool IsElite(Enemy enemy)
        {
            NestDefinition nest = setup.Map.Nest;
            return enemy.Definition == setup.Campaign.Elite || (nest != null && enemy.Definition == nest.Elite);
        }

        private void Show(Component target, Vector3 position, string text, float health, float max, string style)
        {
            if (modeController.CurrentMode == GameMode.Combat
                && (position - viewCamera.transform.position).sqrMagnitude > CombatRange * CombatRange) return;
            if (!layer.TryProject(position, out Vector2 point)) return;

            if (!tags.TryGetValue(target, out Tag tag))
            {
                tag = CreateTag(style);
                tags.Add(target, tag);
            }
            tag.Used = true;
            MapMarkerLayer.Place(tag.Anchor, point);
            tag.Name.text = $"{text}  {Mathf.CeilToInt(health)}/{Mathf.CeilToInt(max)}";
            tag.Fill.style.width = Length.Percent(100f * Mathf.Clamp01(health / max));
        }

        private Tag CreateTag(string style)
        {
            var body = new VisualElement();
            body.AddToClassList("tag");
            body.AddToClassList(style);
            var tag = new Tag
            {
                Name = new Label { pickingMode = PickingMode.Ignore },
                Fill = new VisualElement { pickingMode = PickingMode.Ignore }
            };
            tag.Name.AddToClassList("text");
            var bar = new VisualElement { pickingMode = PickingMode.Ignore };
            bar.AddToClassList("bar");
            tag.Fill.AddToClassList("bar__fill");
            bar.Add(tag.Fill);
            body.Add(tag.Name);
            body.Add(bar);
            tag.Anchor = layer.Create(body);
            return tag;
        }

        private void RemoveUnused()
        {
            unused.Clear();
            foreach (KeyValuePair<Component, Tag> pair in tags)
            {
                if (!pair.Value.Used) unused.Add(pair.Key);
            }
            foreach (Component target in unused)
            {
                tags[target].Anchor.RemoveFromHierarchy();
                tags.Remove(target);
            }
        }

        private static string Clock(float seconds)
        {
            int total = Mathf.Max(Mathf.CeilToInt(seconds), 0);
            return $"{total / 60}:{total % 60:00}";
        }
    }
}
