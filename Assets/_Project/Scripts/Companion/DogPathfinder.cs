using System.Collections.Generic;
using UnityEngine;
using ApiDiBawahTanah.Grid;

namespace ApiDiBawahTanah.Companion
{
    public class DogPathfinder : MonoBehaviour
    {
        private FireGrid _grid;
        private float _cellSize = 2.0f;

        public void Initialize(FireGrid grid, float cellSize)
        {
            _grid = grid;
            _cellSize = cellSize;
        }

        /// <summary>
        /// Breadth-First Search (BFS) pathfinding on grid avoiding burning cells and canals (except bridges)
        /// as specified in GDD Section 10.6.
        /// </summary>
        public List<Vector3> FindPath(GridCoord start, GridCoord target)
        {
            if (_grid == null || !_grid.IsValidCoord(start) || !_grid.IsValidCoord(target))
                return null;

            if (start == target)
                return new List<Vector3> { CoordToWorld(target) };

            Queue<GridCoord> queue = new Queue<GridCoord>();
            Dictionary<GridCoord, GridCoord> cameFrom = new Dictionary<GridCoord, GridCoord>();
            HashSet<GridCoord> visited = new HashSet<GridCoord>();

            queue.Enqueue(start);
            visited.Add(start);

            bool found = false;

            // 4-way orthogonal directions (Up, Down, Right, Left)
            int[] dx = { 0, 0, 1, -1 };
            int[] dz = { 1, -1, 0, 0 };

            while (queue.Count > 0)
            {
                GridCoord current = queue.Dequeue();

                if (current == target)
                {
                    found = true;
                    break;
                }

                for (int i = 0; i < 4; i++)
                {
                    GridCoord next = new GridCoord(current.x + dx[i], current.z + dz[i]);

                    if (!_grid.IsValidCoord(next) || visited.Contains(next))
                        continue;

                    // Navigation rules (GDD 10.6):
                    // - Canals are impassable EXCEPT at bridges (CellType.Bridge)
                    // - Obstacles (Batu) are impassable
                    // - Burning cells (heat >= 0.70) are avoided
                    CellType type = _grid.GetCellType(next);
                    if (type == CellType.Canal)
                        continue;
                    if (type == CellType.Obstacle)
                        continue;

                    float heat = _grid.GetHeat(next);
                    if (heat >= 0.70f) // Avoid flaming open fire
                        continue;

                    visited.Add(next);
                    cameFrom[next] = current;
                    queue.Enqueue(next);
                }
            }

            if (!found)
            {
                // Fallback: If exact target cell is unreachable, find closest visited point
                float closestDist = float.MaxValue;
                GridCoord bestCoord = start;
                foreach (var v in visited)
                {
                    float d = Mathf.Abs(v.x - target.x) + Mathf.Abs(v.z - target.z);
                    if (d < closestDist)
                    {
                        closestDist = d;
                        bestCoord = v;
                    }
                }

                if (bestCoord == start) return null;
                target = bestCoord;
            }

            // Reconstruct path backwards from target to start
            List<Vector3> path = new List<Vector3>();
            GridCoord step = target;
            while (step != start)
            {
                path.Add(CoordToWorld(step));
                if (cameFrom.ContainsKey(step))
                {
                    step = cameFrom[step];
                }
                else
                {
                    break;
                }
            }
            path.Reverse();
            return path;
        }

        private Vector3 CoordToWorld(GridCoord coord)
        {
            return new Vector3(coord.x * _cellSize, 0.05f, coord.z * _cellSize);
        }
    }
}
