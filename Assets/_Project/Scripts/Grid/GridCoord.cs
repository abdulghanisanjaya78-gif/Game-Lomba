using System;
using UnityEngine;

namespace ApiDiBawahTanah.Grid
{
    [System.Serializable]
    public struct GridCoord : IEquatable<GridCoord>
    {
        public int x;
        public int z;

        public GridCoord(int x, int z)
        {
            this.x = x;
            this.z = z;
        }

        public static readonly GridCoord Up = new GridCoord(0, 1);
        public static readonly GridCoord Down = new GridCoord(0, -1);
        public static readonly GridCoord Left = new GridCoord(-1, 0);
        public static readonly GridCoord Right = new GridCoord(1, 0);

        public static readonly GridCoord[] Cardinals = new GridCoord[]
        {
            Up, Down, Left, Right
        };

        public static readonly GridCoord[] Neighbors8 = new GridCoord[]
        {
            Up, Down, Left, Right,
            new GridCoord(-1, 1), new GridCoord(1, 1),
            new GridCoord(-1, -1), new GridCoord(1, -1)
        };

        public static GridCoord operator +(GridCoord a, GridCoord b) => new GridCoord(a.x + b.x, a.z + b.z);
        public static GridCoord operator -(GridCoord a, GridCoord b) => new GridCoord(a.x - b.x, a.z - b.z);
        public static bool operator ==(GridCoord a, GridCoord b) => a.x == b.x && a.z == b.z;
        public static bool operator !=(GridCoord a, GridCoord b) => !(a == b);

        public bool Equals(GridCoord other) => x == other.x && z == other.z;
        public override bool Equals(object obj) => obj is GridCoord other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(x, z);
        public override string ToString() => $"({x}, {z})";

        public float DistanceTo(GridCoord other)
        {
            int dx = x - other.x;
            int dz = z - other.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}
