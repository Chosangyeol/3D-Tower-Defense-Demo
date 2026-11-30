using TowerDefense.CameraSystem;
using TowerDefense.Controls;
using TowerDefense.Enemies;
using TowerDefense.Game;
using TowerDefense.Grid;
using TowerDefense.Nests;
using TowerDefense.Player;
using TowerDefense.Spawning;
using TowerDefense.Structures;
using TowerDefense.Towers;
using TowerDefense.Vision;
using TowerDefense.World;
using UnityEngine;

namespace TowerDefense.UI
{
    /// <summary>
    /// 프로토타입용 임시 미니맵. 화면 오른쪽 위에 지형, 자원 노드, 설치물, 적, 둥지, 정예와 나타날 곳,
    /// 적이 나오는 가장자리와 대습격이 오는 가장자리, 탑뷰가 보는 범위를 보여준다. 전장의 안개를 따라, 못 본 곳은
    /// 가리고 본 곳은 지형·자원·둥지만 어둡게 보여주며, 적은 보이는 것만 보여준다. 탑뷰에서 누르거나 누른 채 끌면
    /// 그곳으로 시점을 옮긴다. 북쪽이 위다.
    /// 클릭은 PlacementController가 전달한다. 정식 UI가 생기면 교체한다.
    /// </summary>
    public class Minimap : MonoBehaviour, IMapOverlay
    {
        // 화면 가장자리 스크롤의 폭보다 넓게 띄워, 미니맵을 누를 때 화면이 밀리지 않게 한다
        private const float Margin = 14f;
        private const float MaxSize = 288f;
        private const float ScreenRatio = 0.3f;
        private const float Border = 2f;
        // 다시 그리는 간격(초). 게임 속도와 상관없다
        private const float RefreshSeconds = 0.15f;
        // 본 곳의 밝기
        private const float ExploredBrightness = 0.45f;
        // 가장자리의 표시를 안쪽으로 칠하는 칸 수
        private const int AmbientDepth = 1;
        private const int RaidDepth = 3;
        private const float BlinkPerSecond = 2f;

        private static readonly Color32 GroundColor = new Color32(46, 54, 60, 255);
        private static readonly Color32 UnseenColor = new Color32(8, 10, 15, 255);
        private static readonly Color32 AmbientColor = new Color32(150, 60, 50, 255);
        private static readonly Color32 RaidColor = new Color32(255, 150, 30, 255);
        private static readonly Color32 RaidDimColor = new Color32(170, 95, 25, 255);
        private static readonly Color32 WallColor = new Color32(190, 190, 190, 255);
        private static readonly Color32 TowerColor = new Color32(70, 230, 255, 255);
        private static readonly Color32 BuildingColor = new Color32(255, 240, 200, 255);
        private static readonly Color32 BaseColor = new Color32(255, 215, 40, 255);
        private static readonly Color32 EnemyColor = new Color32(255, 50, 40, 255);
        private static readonly Color32 FlyingColor = new Color32(255, 140, 210, 255);
        private static readonly Color32 BossColor = new Color32(255, 0, 255, 255);
        private static readonly Color32 NestColor = new Color32(190, 70, 230, 255);
        private static readonly Color32 SleepingNestColor = new Color32(110, 60, 140, 255);
        private static readonly Color32 GuardColor = new Color32(255, 120, 60, 255);
        private static readonly Color32 EliteColor = new Color32(255, 170, 0, 255);
        private static readonly Color32 PlayerColor = new Color32(60, 255, 90, 255);
        private static readonly Color32 ViewColor = new Color32(255, 255, 255, 255);

        [SerializeField] private GameInput input;
        [SerializeField] private GameModeController modeController;
        [SerializeField] private BuildGrid grid;
        [SerializeField] private TerrainMap terrain;
        [SerializeField] private MapGenerator generator;
        [SerializeField] private EnemyNavigation navigation;
        [SerializeField] private EnemySpawner spawner;
        [SerializeField] private NestSystem nests;
        [SerializeField] private RoamingElites elites;
        [SerializeField] private StructureRegistry registry;
        [SerializeField] private TopDownCameraController cameraRig;
        [SerializeField] private Camera viewCamera;
        [SerializeField] private Transform player;
        [SerializeField] private PlayerLife playerLife;
        [SerializeField] private ResearchPanel researchPanel;
        [SerializeField] private ConstraintPanel constraintPanel;
        [SerializeField] private FogOfWar fog;

        private readonly Vector2[] corners = new Vector2[4];
        private Texture2D texture;
        // 변하지 않는 지형과 자원 노드, 그리고 그 위에 그때그때의 것을 그리는 곳
        private Color32[] ground;
        private Color32[] pixels;
        private float nextRefresh;
        private bool dragging;

        public bool IsVisible => !researchPanel.IsOpen && !constraintPanel.IsOpen;
        /// <summary>지금 그려 둔 그림. 칸 하나가 점 하나다.</summary>
        public Texture2D Texture => texture;

        /// <summary>미니맵의 영역. GUI 좌표(왼쪽 위 기준).</summary>
        public Rect GetRect()
        {
            float size = Mathf.Floor(Mathf.Min(MaxSize, Screen.height * ScreenRatio));
            return new Rect(Screen.width - size - Margin, Margin, size, size);
        }

        /// <summary>그 위치를 보여주는 미니맵 위의 점. 화면 좌표(왼쪽 아래 기준).</summary>
        public Vector2 GetScreenPoint(Vector3 world)
        {
            Rect rect = GetRect();
            Vector3 local = world - grid.Origin;
            float u = local.x / (grid.Width * grid.CellSize);
            float v = local.z / (grid.Height * grid.CellSize);
            return new Vector2(rect.x + u * rect.width, Screen.height - rect.yMax + v * rect.height);
        }

        public bool IsPointerOver(Vector2 screenPoint)
        {
            return IsVisible && modeController.CurrentMode == GameMode.Build && GetRect().Contains(ToGui(screenPoint));
        }

        public void Click(Vector2 screenPoint)
        {
            if (!IsPointerOver(screenPoint)) return;

            dragging = true;
            MoveView(screenPoint);
        }

        /// <summary>지금 상태로 다시 그린다.</summary>
        public void Redraw()
        {
            if (texture == null) return;

            DrawGround();
            DrawSpawns();
            DrawStructures();
            DrawNests();
            // 곁에 선 플레이어를 그려도 보이도록 기지는 크게 그린다
            if (navigation.HasBase) Fill(navigation.BaseCell, 2, BaseColor);
            DrawEnemies();
            DrawElites();
            if (!playerLife.IsDead) Fill(grid.WorldToCell(player.position), 1, PlayerColor);
            if (modeController.CurrentMode == GameMode.Build) DrawView();
            texture.SetPixels32(pixels);
            texture.Apply(false);
        }

        // 지형과 노드가 만들어진 뒤에 바탕을 만든다
        private void Start()
        {
            ground = new Color32[grid.Width * grid.Height];
            pixels = new Color32[ground.Length];
            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    TerrainDefinition found = terrain.Get(new Vector2Int(x, y));
                    ground[y * grid.Width + x] = found != null ? (Color32)found.MapColor : GroundColor;
                }
            }
            foreach (MapLayout.Node node in generator.Layout.Nodes)
            {
                ground[node.Cell.y * grid.Width + node.Cell.x] = node.Definition.Resource.Color;
            }
            texture = new Texture2D(grid.Width, grid.Height, TextureFormat.RGBA32, false)
            {
                name = "Minimap",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            Redraw();
        }

        private void Update()
        {
            if (dragging)
            {
                if (!input.Place.IsPressed() || !IsVisible || modeController.CurrentMode != GameMode.Build)
                {
                    dragging = false;
                }
                else
                {
                    MoveView(input.Point.ReadValue<Vector2>());
                }
            }
            if (!IsVisible || Time.unscaledTime < nextRefresh) return;

            nextRefresh = Time.unscaledTime + RefreshSeconds;
            Redraw();
        }

        private void OnDisable()
        {
            dragging = false;
        }

        private void OnDestroy()
        {
            if (texture != null) Destroy(texture);
        }

        // 끌다가 미니맵을 벗어나면 가장자리를 본다
        private void MoveView(Vector2 screenPoint)
        {
            Rect rect = GetRect();
            Vector2 point = ToGui(screenPoint);
            float u = Mathf.Clamp01((point.x - rect.x) / rect.width);
            float v = Mathf.Clamp01((rect.yMax - point.y) / rect.height);
            cameraRig.Focus(grid.Origin + new Vector3(u * grid.Width, 0f, v * grid.Height) * grid.CellSize);
        }

        // 지형과 자원 노드를 시야에 맞춰 칠한다
        private void DrawGround()
        {
            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    var cell = new Vector2Int(x, y);
                    int index = y * grid.Width + x;
                    pixels[index] = fog.IsVisible(cell) ? ground[index]
                        : fog.IsExplored(cell) ? Dim(ground[index])
                        : UnseenColor;
                }
            }
        }

        private static Color32 Dim(Color32 color)
        {
            return new Color32((byte)(color.r * ExploredBrightness), (byte)(color.g * ExploredBrightness),
                (byte)(color.b * ExploredBrightness), 255);
        }

        private void DrawSpawns()
        {
            float time = Mathf.Max(spawner.Elapsed, spawner.SpawnStartTime);
            foreach (SpawnPoint spawn in spawner.GetAmbientSpawns(time))
            {
                DrawEdge(spawn, AmbientDepth, AmbientColor);
            }
            if (!spawner.TryGetAlert(out int number, out _, out _)) return;

            bool bright = Mathf.Repeat(Time.unscaledTime * BlinkPerSecond, 1f) < 0.5f;
            foreach (SpawnPoint side in spawner.GetRaidSides(number))
            {
                DrawEdge(side, RaidDepth, bright ? RaidColor : RaidDimColor);
            }
        }

        private void DrawEdge(SpawnPoint spawn, int depth, Color32 color)
        {
            Vector2Int inward = spawn.Side switch
            {
                MapSide.North => Vector2Int.down,
                MapSide.East => Vector2Int.left,
                MapSide.South => Vector2Int.up,
                _ => Vector2Int.right
            };
            foreach (Vector2Int cell in spawn.Cells)
            {
                for (int i = 0; i < depth; i++) Paint(cell + inward * i, color);
            }
        }

        private void DrawStructures()
        {
            foreach (Structure structure in registry.Placed)
            {
                if (structure == null) continue;

                // 타워가 올라간 벽은 타워로 보여준다
                bool tower = structure is Tower || structure.Rider != null;
                Paint(structure.Cell, tower ? TowerColor : structure.Definition.IsBarrier ? WallColor : BuildingColor);
            }
        }

        private void DrawEnemies()
        {
            foreach (Enemy enemy in Enemy.Active)
            {
                if (!enemy.IsAlive || !enemy.IsRevealed) continue;

                if (enemy.Definition.IsBoss) Fill(enemy.Cell, 1, BossColor);
                else if (enemy.IsGuarding) Paint(enemy.Cell, GuardColor);
                else Paint(enemy.Cell, enemy.IsFlying ? FlyingColor : EnemyColor);
            }
        }

        // 발견한 둥지만 보여준다. 시야 안이면 적을 보내는 둥지는 밝게, 조용한 둥지는 어둡게 칠하고,
        // 본 곳의 둥지는 지금의 상태를 알 수 없어 흐리게 칠한다
        private void DrawNests()
        {
            foreach (Nest nest in nests.Nests)
            {
                if (!fog.IsAnyExplored(nest.Cell, Nest.HalfSize)) continue;

                Color32 color = !fog.IsAnyVisible(nest.Cell, Nest.HalfSize) ? Dim(NestColor)
                    : nest.IsActive ? NestColor : SleepingNestColor;
                Fill(nest.Cell, Nest.HalfSize, color);
            }
        }

        // 보이는 정예는 크게, 예고한 곳과 안개에 가려진 정예가 나타난 곳은 깜빡이는 십자로 보여준다
        private void DrawElites()
        {
            bool bright = Mathf.Repeat(Time.unscaledTime * BlinkPerSecond, 1f) < 0.5f;
            foreach (RoamingElites.Visit visit in elites.Visits)
            {
                if (visit.Enemy != null && visit.Enemy.IsRevealed)
                {
                    Fill(visit.Enemy.Cell, 1, EliteColor);
                    continue;
                }
                if (!bright) continue;

                for (int i = -3; i <= 3; i++)
                {
                    Paint(visit.Cell + new Vector2Int(i, 0), EliteColor);
                    Paint(visit.Cell + new Vector2Int(0, i), EliteColor);
                }
            }
        }

        // 화면의 네 모서리가 지면에 닿는 곳을 이어, 보고 있는 범위를 그린다
        private void DrawView()
        {
            var plane = new Plane(Vector3.up, grid.transform.position);
            for (int i = 0; i < corners.Length; i++)
            {
                var viewport = new Vector3(i == 1 || i == 2 ? 1f : 0f, i >= 2 ? 1f : 0f, 0f);
                Ray ray = viewCamera.ViewportPointToRay(viewport);
                if (!plane.Raycast(ray, out float distance)) return;

                Vector3 local = ray.GetPoint(distance) - grid.Origin;
                corners[i] = new Vector2(local.x, local.z) / grid.CellSize;
            }
            for (int i = 0; i < corners.Length; i++)
            {
                Vector2 from = corners[i];
                Vector2 to = corners[(i + 1) % corners.Length];
                int steps = Mathf.CeilToInt(Mathf.Max(Mathf.Abs(to.x - from.x), Mathf.Abs(to.y - from.y)));
                for (int s = 0; s <= steps; s++)
                {
                    Vector2 point = Vector2.Lerp(from, to, steps > 0 ? (float)s / steps : 0f);
                    Paint(new Vector2Int(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y)), ViewColor);
                }
            }
        }

        // 가운데 칸에서 radius칸까지의 네모를 칠한다
        private void Fill(Vector2Int center, int radius, Color32 color)
        {
            for (int y = -radius; y <= radius; y++)
            {
                for (int x = -radius; x <= radius; x++) Paint(center + new Vector2Int(x, y), color);
            }
        }

        private void Paint(Vector2Int cell, Color32 color)
        {
            if (grid.Contains(cell)) pixels[cell.y * grid.Width + cell.x] = color;
        }

        private static Vector2 ToGui(Vector2 screenPoint)
        {
            return new Vector2(screenPoint.x, Screen.height - screenPoint.y);
        }

        private void OnGUI()
        {
            if (!IsVisible || texture == null) return;

            // 맵 위의 글자보다 앞, 선택 화면보다 뒤에 그린다
            GUI.depth = 5;
            Rect rect = GetRect();
            Color previous = GUI.color;
            GUI.color = new Color(0.05f, 0.06f, 0.08f, 0.95f);
            GUI.DrawTexture(new Rect(rect.x - Border, rect.y - Border, rect.width + Border * 2f,
                rect.height + Border * 2f), Texture2D.whiteTexture);
            GUI.color = previous;
            GUI.DrawTexture(rect, texture);
        }
    }
}
