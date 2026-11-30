using System.Collections.Generic;
using TowerDefense.Augments;
using TowerDefense.Economy;
using TowerDefense.Grid;
using TowerDefense.Nests;
using TowerDefense.World;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TowerDefense.Vision
{
    /// <summary>
    /// 안개를 화면에 그린다. 못 본 곳의 지형, 자원 노드, 둥지, 제단은 감추고, 화면을 덮는 면 하나가 깊이로
    /// 바닥의 위치를 찾아 못 본 곳은 가리고 본 곳은 어둡게 한다. 이 면보다 나중에 그리는 반투명한 표시(적이 나오는
    /// 곳, 설치 미리보기 등)는 어두워지지 않는다. 색과 진하기는 머티리얼에서 정한다.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class FogView : MonoBehaviour
    {
        // 안개 그림의 값. 사이의 값은 이웃한 칸을 부드럽게 잇는다
        private const byte SeenNow = 0;
        private const byte SeenBefore = 128;
        private const byte NeverSeen = 255;

        private static readonly int FogTextureId = Shader.PropertyToID("_FogTex");
        private static readonly int FogAreaId = Shader.PropertyToID("_FogArea");

        // 못 본 곳에서 감추는 것 하나
        private struct Hidden
        {
            public Vector2Int Cell;
            public int Radius;
            public Renderer[] Parts;
        }

        [SerializeField] private FogOfWar fog;
        [SerializeField] private BuildGrid grid;
        [SerializeField] private TerrainMap terrain;
        [Tooltip("자원 노드가 담긴 곳")]
        [SerializeField] private Transform nodeRoot;
        [SerializeField] private NestSystem nests;
        [SerializeField] private AugmentAltar altar;
        [SerializeField] private Camera viewCamera;

        private readonly List<Hidden> hidden = new List<Hidden>();
        private Texture2D texture;
        private byte[] pixels;
        private Mesh mesh;
        private int drawn = -1;
        private bool collected;

        private void Awake()
        {
            texture = new Texture2D(grid.Width, grid.Height, TextureFormat.R8, false, true)
            {
                name = "FogOfWar",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            pixels = new byte[grid.Width * grid.Height];

            // 화면을 덮는 삼각형 하나. 꼭짓점은 화면 좌표이고, 어디를 보든 그려지도록 범위를 크게 한다
            mesh = new Mesh { name = "FogOfWar" };
            mesh.vertices = new[] { new Vector3(-1f, -1f), new Vector3(3f, -1f), new Vector3(-1f, 3f) };
            mesh.triangles = new[] { 0, 1, 2 };
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
            GetComponent<MeshFilter>().sharedMesh = mesh;

            var meshRenderer = GetComponent<MeshRenderer>();
            meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            var block = new MaterialPropertyBlock();
            block.SetTexture(FogTextureId, texture);
            Vector3 origin = grid.Origin;
            block.SetVector(FogAreaId, new Vector4(origin.x, origin.z, 1f / (grid.Width * grid.CellSize),
                1f / (grid.Height * grid.CellSize)));
            meshRenderer.SetPropertyBlock(block);

            viewCamera.GetUniversalAdditionalCameraData().requiresDepthTexture = true;
        }

        // 지형, 노드, 둥지가 모두 놓인 뒤에 그려야 하므로 첫 LateUpdate에서 모은다
        private void LateUpdate()
        {
            if (!collected)
            {
                collected = true;
                Collect();
            }
            if (fog.Version == drawn) return;

            drawn = fog.Version;
            DrawTexture();
            Discover();
        }

        private void OnDestroy()
        {
            if (texture != null) Destroy(texture);
            if (mesh != null) Destroy(mesh);
        }

        private void Collect()
        {
            foreach (TerrainBlock block in terrain.GetComponentsInChildren<TerrainBlock>())
            {
                Hide(block, grid.WorldToCell(block.transform.position), 0);
            }
            foreach (ResourceNode node in nodeRoot.GetComponentsInChildren<ResourceNode>())
            {
                Hide(node, grid.WorldToCell(node.transform.position), 0);
            }
            foreach (Nest nest in nests.Nests) Hide(nest, nest.Cell, Nest.HalfSize);
            if (altar != null && altar.isActiveAndEnabled)
            {
                Hide(altar, grid.WorldToCell(altar.transform.position), 1);
            }
        }

        private void Hide(Component target, Vector2Int cell, int radius)
        {
            var entry = new Hidden { Cell = cell, Radius = radius, Parts = target.GetComponentsInChildren<Renderer>() };
            foreach (Renderer part in entry.Parts) part.enabled = false;
            hidden.Add(entry);
        }

        // 한 번 본 것은 다시 감추지 않는다
        private void Discover()
        {
            for (int i = hidden.Count - 1; i >= 0; i--)
            {
                Hidden entry = hidden[i];
                if (!fog.IsAnyExplored(entry.Cell, entry.Radius)) continue;

                foreach (Renderer part in entry.Parts)
                {
                    // 부서진 둥지는 이미 없다
                    if (part != null) part.enabled = true;
                }
                hidden.RemoveAt(i);
            }
        }

        private void DrawTexture()
        {
            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    var cell = new Vector2Int(x, y);
                    pixels[y * grid.Width + x] =
                        fog.IsVisible(cell) ? SeenNow : fog.IsExplored(cell) ? SeenBefore : NeverSeen;
                }
            }
            texture.SetPixelData(pixels, 0);
            texture.Apply(false);
        }
    }
}
