using System.Collections.Generic;
using UnityEngine;

namespace TowerDefense.Grid
{
    /// <summary>
    /// XZ 평면의 건설 그리드. 이 오브젝트의 위치가 그리드 중심이다. (회전·스케일은 지원하지 않음)
    /// 칸은 비어 있거나, 건물이 점유했거나, 막힌 칸(기지, 제단 등)이거나, 예약한 칸(적이 나오는 곳)이거나,
    /// 부지(자원 노드 등) 상태다. 부지에는 그 부지를 요구하는 것만 설치할 수 있다.
    /// 적은 칸에 상관없이 움직이되, 막힌 칸과 빈 부지는 지나가지 못하고 설치물은 부수어야 지나갈 수 있다.
    /// </summary>
    public class BuildGrid : MonoBehaviour
    {
        [SerializeField, Min(1)] private int width = 20;
        [SerializeField, Min(1)] private int height = 20;
        [SerializeField, Min(0.1f)] private float cellSize = 2f;

        private readonly Dictionary<Vector2Int, GameObject> occupants = new Dictionary<Vector2Int, GameObject>();

        private readonly HashSet<Vector2Int> blocked = new HashSet<Vector2Int>();
        private readonly Dictionary<Vector2Int, GameObject> sites = new Dictionary<Vector2Int, GameObject>();
        private readonly HashSet<Vector2Int> reserved = new HashSet<Vector2Int>();

        /// <summary>칸의 상태가 바뀔 때마다 늘어난다. 길을 다시 찾아야 하는지 확인할 때 쓴다.</summary>
        public int Version { get; private set; }
        public int Width => width;
        public int Height => height;
        public float CellSize => cellSize;

        /// <summary>칸의 배치는 그대로여도 길을 다시 확인해야 할 때 알린다. (설치물의 체력 변화 등)</summary>
        public void MarkChanged()
        {
            Version++;
        }

        /// <summary>(0,0) 칸의 바깥쪽 모서리.</summary>
        public Vector3 Origin => transform.position - new Vector3(width * cellSize, 0f, height * cellSize) * 0.5f;

        public Vector2Int WorldToCell(Vector3 world)
        {
            Vector3 local = world - Origin;
            return new Vector2Int(Mathf.FloorToInt(local.x / cellSize), Mathf.FloorToInt(local.z / cellSize));
        }

        /// <summary>칸 중심의 월드 좌표.</summary>
        public Vector3 CellToWorld(Vector2Int cell)
        {
            return Origin + new Vector3((cell.x + 0.5f) * cellSize, 0f, (cell.y + 0.5f) * cellSize);
        }

        /// <summary>위치가 맵의 가장자리에서 margin 이상 안쪽인지 여부. 높이는 보지 않는다.</summary>
        public bool IsInside(Vector3 position, float margin)
        {
            Vector3 clamped = ClampInside(position, margin);
            return clamped.x == position.x && clamped.z == position.z;
        }

        /// <summary>위치를 맵의 가장자리에서 margin 안쪽으로 당긴다. 높이는 그대로다.</summary>
        public Vector3 ClampInside(Vector3 position, float margin)
        {
            Vector3 origin = Origin;
            position.x = Mathf.Clamp(position.x, origin.x + margin, origin.x + width * cellSize - margin);
            position.z = Mathf.Clamp(position.z, origin.z + margin, origin.z + height * cellSize - margin);
            return position;
        }

        public bool Contains(Vector2Int cell)
        {
            return cell.x >= 0 && cell.y >= 0 && cell.x < width && cell.y < height;
        }

        /// <summary>칸의 네모에서 그 위치까지의 수평 거리. 칸 안이면 0.</summary>
        public float DistanceToCell(Vector2Int cell, Vector3 position)
        {
            Vector3 offset = position - CellToWorld(cell);
            float half = cellSize * 0.5f;
            float x = Mathf.Max(Mathf.Abs(offset.x) - half, 0f);
            float z = Mathf.Max(Mathf.Abs(offset.z) - half, 0f);
            return Mathf.Sqrt(x * x + z * z);
        }

        public bool IsFree(Vector2Int cell)
        {
            return Contains(cell) && !occupants.ContainsKey(cell) && !blocked.Contains(cell)
                   && !sites.ContainsKey(cell) && !reserved.Contains(cell);
        }

        /// <summary>
        /// 설치물과 관계없이 적이 지나갈 수 없는 칸인지 확인한다. 막힌 칸과, 아무것도 짓지 않은 부지가 그렇다.
        /// </summary>
        public bool IsImpassable(Vector2Int cell)
        {
            return !Contains(cell) || blocked.Contains(cell)
                   || (sites.ContainsKey(cell) && !occupants.ContainsKey(cell));
        }

        /// <summary>빈 칸을 지나갈 수도 지을 수도 없는 칸으로 만든다.</summary>
        public bool Block(Vector2Int cell)
        {
            if (!IsFree(cell) || !blocked.Add(cell)) return false;

            Version++;
            return true;
        }

        /// <summary>막은 칸을 다시 빈 칸으로 만든다.</summary>
        public bool Unblock(Vector2Int cell)
        {
            if (!blocked.Remove(cell)) return false;

            Version++;
            return true;
        }

        /// <summary>빈 칸을 지나갈 수만 있고 지을 수는 없는 칸으로 만든다.</summary>
        public bool Reserve(Vector2Int cell)
        {
            if (!IsFree(cell) || !reserved.Add(cell)) return false;

            Version++;
            return true;
        }

        /// <summary>빈 칸을 부지로 만든다.</summary>
        public bool AddSite(Vector2Int cell, GameObject site)
        {
            if (site == null || !IsFree(cell)) return false;

            sites.Add(cell, site);
            Version++;
            return true;
        }

        /// <summary>아직 아무것도 설치하지 않은 부지를 찾는다.</summary>
        public bool TryGetVacantSite(Vector2Int cell, out GameObject site)
        {
            return sites.TryGetValue(cell, out site) && !occupants.ContainsKey(cell);
        }

        /// <summary>빈 칸이나 빈 부지를 점유한다. 그 칸에 놓아도 되는지는 부르는 쪽이 확인한다.</summary>
        public bool TryOccupy(Vector2Int cell, GameObject occupant)
        {
            if (occupant == null || (!IsFree(cell) && !TryGetVacantSite(cell, out _))) return false;

            occupants.Add(cell, occupant);
            Version++;
            return true;
        }

        public bool TryGetOccupant(Vector2Int cell, out GameObject occupant)
        {
            return occupants.TryGetValue(cell, out occupant);
        }

        public bool Release(Vector2Int cell)
        {
            if (!occupants.Remove(cell)) return false;

            Version++;
            return true;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 1f, 1f, 0.35f);
            Vector3 origin = Origin;
            for (int x = 0; x <= width; x++)
            {
                Vector3 start = origin + new Vector3(x * cellSize, 0f, 0f);
                Gizmos.DrawLine(start, start + new Vector3(0f, 0f, height * cellSize));
            }
            for (int z = 0; z <= height; z++)
            {
                Vector3 start = origin + new Vector3(0f, 0f, z * cellSize);
                Gizmos.DrawLine(start, start + new Vector3(width * cellSize, 0f, 0f));
            }
        }
    }
}
