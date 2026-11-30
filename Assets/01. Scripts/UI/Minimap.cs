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
using UnityEngine.UIElements;

namespace TowerDefense.UI
{
    /// <summary>
    /// 미니맵. 화면 오른쪽 위에 지형, 자원 노드, 설치물, 적, 둥지, 정예와 나타날 곳,
    /// 적이 나오는 가장자리와 대습격이 오는 가장자리, 탑뷰가 보는 범위를 보여준다. 전장의 안개를 따라, 못 본 곳은
    /// 가리고 본 곳은 지형·자원·둥지만 어둡게 보여주며, 적은 보이는 것만 보여준다. 부서졌다고 알리고 있는 설치물의
    /// 자리는 깜빡이는 가위표로 보여준다. 탑뷰에서 누르거나 누른 채 끌면 그곳으로 시점을 옮긴다. 북쪽이 위다.
    /// 점의 색은 테마의 --minimap- 값이며, 지형과 자원 노드의 색은 데이터를 따른다.
    /// </summary>
    public class Minimap : MonoBehaviour
    {
        // 다시 그리는 간격(초). 게임 속도와 상관없다
        private const float RefreshSeconds = 0.15f;
        // 본 곳의 밝기
        private const float ExploredBrightness = 0.45f;
        // 가장자리의 표시를 안쪽으로 칠하는 칸 수
        private const int AmbientDepth = 1;
        private const int RaidDepth = 3;
        private const float BlinkPerSecond = 2f;

        // 테마에서 읽는 점의 색
        private static readonly string[] ColorNames =
        {
            "ground", "unseen", "ambient", "raid", "raid-dim", "wall", "tower", "building", "base", "enemy", "flying",
            "boss", "nest", "nest-quiet", "guard", "elite", "player", "view", "lost"
        };

        private enum Dot
        {
            Ground, Unseen, Ambient, Raid, RaidDim, Wall, Tower, Building, Base, Enemy, Flying, Boss, Nest, NestQuiet,
            Guard, Elite, Player, View, Lost
        }

        [SerializeField] private HudRoot hud;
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
        [SerializeField] private AlertSources alerts;

        private readonly Vector2[] corners = new Vector2[4];
        private Texture2D texture;
        // 변하지 않는 지형과 자원 노드, 그리고 그 위에 그때그때의 것을 그리는 곳
        private Color32[] ground;
        private Color32[] pixels;
        private readonly Color32[] colors = new Color32[ColorNames.Length];
        // 지형이 없는 칸. 바탕색은 테마를 읽은 뒤에 칠한다
        private bool[] bare;
        private VisualElement panel;
        private VisualElement image;
        private float nextRefresh;

        public bool IsVisible => !researchPanel.IsOpen && !constraintPanel.IsOpen;
        /// <summary>지금 그려 둔 그림. 칸 하나가 점 하나다.</summary>
        public Texture2D Texture => texture;
        /// <summary>그림을 보여주는 화면 요소.</summary>
        public VisualElement Image => image;

        /// <summary>테마에서 읽은 점의 색. 이름은 테마의 --minimap- 뒤의 것이다.</summary>
        public Color32 GetColor(string dot)
        {
            return colors[System.Array.IndexOf(ColorNames, dot)];
        }

        /// <summary>미니맵의 영역. 화면 좌표(왼쪽 위 기준, 픽셀). 아직 배치되지 않았으면 빈 영역.</summary>
        public Rect GetRect()
        {
            return hud.GetScreenRect(panel);
        }

        /// <summary>그 위치를 보여주는 미니맵 위의 점. 화면 좌표(왼쪽 아래 기준).</summary>
        public Vector2 GetScreenPoint(Vector3 world)
        {
            Rect rect = hud.GetScreenRect(image);
            Vector3 local = world - grid.Origin;
            float u = local.x / (grid.Width * grid.CellSize);
            float v = local.z / (grid.Height * grid.CellSize);
            return new Vector2(rect.x + u * rect.width, Screen.height - rect.yMax + v * rect.height);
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
            if (navigation.HasBase) Fill(navigation.BaseCell, 2, Color(Dot.Base));
            DrawEnemies();
            DrawElites();
            DrawLost();
            if (!playerLife.IsDead) Fill(grid.WorldToCell(player.position), 1, Color(Dot.Player));
            if (modeController.CurrentMode == GameMode.Build) DrawView();
            texture.SetPixels32(pixels);
            texture.Apply(false);
            image.MarkDirtyRepaint();
        }

        private Color32 Color(Dot dot)
        {
            return colors[(int)dot];
        }

        // 지형과 노드가 만들어진 뒤에 바탕을 만든다
        private void Start()
        {
            ground = new Color32[grid.Width * grid.Height];
            pixels = new Color32[ground.Length];
            bare = new bool[ground.Length];
            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    TerrainDefinition found = terrain.Get(new Vector2Int(x, y));
                    bare[y * grid.Width + x] = found == null;
                    if (found != null) ground[y * grid.Width + x] = found.MapColor;
                }
            }
            foreach (MapLayout.Node node in generator.Layout.Nodes)
            {
                int index = node.Cell.y * grid.Width + node.Cell.x;
                ground[index] = node.Definition.Resource.Color;
                bare[index] = false;
            }
            texture = new Texture2D(grid.Width, grid.Height, TextureFormat.RGBA32, false)
            {
                name = "Minimap",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            panel = hud.Find("minimap");
            image = hud.Find("minimap-image");
            image.style.backgroundImage = new StyleBackground(texture);
            image.RegisterCallback<CustomStyleResolvedEvent>(OnStyle);
            image.RegisterCallback<PointerDownEvent>(OnPointerDown);
            image.RegisterCallback<PointerMoveEvent>(OnPointerMove);
            image.RegisterCallback<PointerUpEvent>(OnPointerUp);
            ReadColors(image.customStyle);
            Redraw();
        }

        private void OnStyle(CustomStyleResolvedEvent change)
        {
            ReadColors(change.customStyle);
            Redraw();
        }

        private void ReadColors(ICustomStyle style)
        {
            for (int i = 0; i < ColorNames.Length; i++)
            {
                if (style.TryGetValue(new CustomStyleProperty<Color>("--minimap-" + ColorNames[i]), out Color value))
                {
                    colors[i] = value;
                }
            }
        }

        // 누르거나 누른 채 끌면 그곳을 본다. 끌다가 미니맵을 벗어나도 이어진다
        private void OnPointerDown(PointerDownEvent pointer)
        {
            if (pointer.button != 0 || !hud.CanControl) return;

            image.CapturePointer(pointer.pointerId);
            MoveView(pointer.localPosition);
        }

        private void OnPointerMove(PointerMoveEvent pointer)
        {
            if (!image.HasPointerCapture(pointer.pointerId)) return;

            if (hud.CanControl) MoveView(pointer.localPosition);
            else image.ReleasePointer(pointer.pointerId);
        }

        private void OnPointerUp(PointerUpEvent pointer)
        {
            if (pointer.button == 0 && image.HasPointerCapture(pointer.pointerId))
            {
                image.ReleasePointer(pointer.pointerId);
            }
        }

        private void Update()
        {
            if (!IsVisible || Time.unscaledTime < nextRefresh) return;

            nextRefresh = Time.unscaledTime + RefreshSeconds;
            Redraw();
        }

        private void OnDestroy()
        {
            if (texture != null) Destroy(texture);
        }

        // 끌다가 미니맵을 벗어나면 가장자리를 본다
        private void MoveView(Vector2 local)
        {
            float u = Mathf.Clamp01(local.x / image.layout.width);
            float v = Mathf.Clamp01(1f - local.y / image.layout.height);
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
                    Color32 floor = bare[index] ? Color(Dot.Ground) : ground[index];
                    pixels[index] = fog.IsVisible(cell) ? floor
                        : fog.IsExplored(cell) ? Dim(floor)
                        : Color(Dot.Unseen);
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
                DrawEdge(spawn, AmbientDepth, Color(Dot.Ambient));
            }
            if (!spawner.TryGetAlert(out int number, out _, out _)) return;

            bool bright = Mathf.Repeat(Time.unscaledTime * BlinkPerSecond, 1f) < 0.5f;
            foreach (SpawnPoint side in spawner.GetRaidSides(number))
            {
                DrawEdge(side, RaidDepth, Color(bright ? Dot.Raid : Dot.RaidDim));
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
                Dot kind = tower ? Dot.Tower : structure.Definition.IsBarrier ? Dot.Wall : Dot.Building;
                Paint(structure.Cell, Color(kind));
            }
        }

        private void DrawEnemies()
        {
            foreach (Enemy enemy in Enemy.Active)
            {
                if (!enemy.IsAlive || !enemy.IsRevealed) continue;

                if (enemy.Definition.IsBoss) Fill(enemy.Cell, 1, Color(Dot.Boss));
                else if (enemy.IsGuarding) Paint(enemy.Cell, Color(Dot.Guard));
                else Paint(enemy.Cell, Color(enemy.IsFlying ? Dot.Flying : Dot.Enemy));
            }
        }

        // 발견한 둥지만 보여준다. 시야 안이면 적을 보내는 둥지는 밝게, 조용한 둥지는 어둡게 칠하고,
        // 본 곳의 둥지는 지금의 상태를 알 수 없어 흐리게 칠한다
        private void DrawNests()
        {
            foreach (Nest nest in nests.Nests)
            {
                if (!fog.IsAnyExplored(nest.Cell, Nest.HalfSize)) continue;

                Color32 color = !fog.IsAnyVisible(nest.Cell, Nest.HalfSize) ? Dim(Color(Dot.Nest))
                    : Color(nest.IsActive ? Dot.Nest : Dot.NestQuiet);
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
                    Fill(visit.Enemy.Cell, 1, Color(Dot.Elite));
                    continue;
                }
                if (!bright) continue;

                for (int i = -3; i <= 3; i++)
                {
                    Paint(visit.Cell + new Vector2Int(i, 0), Color(Dot.Elite));
                    Paint(visit.Cell + new Vector2Int(0, i), Color(Dot.Elite));
                }
            }
        }

        // 부서진 설치물의 자리. 정예의 십자와 구별되게 가위표로 그린다
        private void DrawLost()
        {
            if (Mathf.Repeat(Time.unscaledTime * BlinkPerSecond, 1f) >= 0.5f) return;

            foreach (Vector2Int cell in alerts.LostCells)
            {
                for (int i = -2; i <= 2; i++)
                {
                    Paint(cell + new Vector2Int(i, i), Color(Dot.Lost));
                    Paint(cell + new Vector2Int(i, -i), Color(Dot.Lost));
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
                    Paint(new Vector2Int(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y)), Color(Dot.View));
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
    }
}
