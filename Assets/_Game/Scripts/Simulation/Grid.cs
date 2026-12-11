using UnityEngine;

namespace FromNothing.Simulation
{
    /// <summary>1 m build grid helpers. Rotation r ∈ {0,1,2,3} = facing +Z, +X, -Z, -X.</summary>
    public static class BuildGrid
    {
        public static readonly Vector3Int[] Forward = { new Vector3Int(0, 0, 1), new Vector3Int(1, 0, 0), new Vector3Int(0, 0, -1), new Vector3Int(-1, 0, 0) };
        public static readonly Vector3Int[] Horizontal = Forward;
        public static readonly Vector3Int[] All6 =
        {
            new Vector3Int(0, 0, 1), new Vector3Int(1, 0, 0), new Vector3Int(0, 0, -1), new Vector3Int(-1, 0, 0), new Vector3Int(0, 1, 0), new Vector3Int(0, -1, 0),
        };

        public static int Normalize(int rot) => ((rot % 4) + 4) % 4;
        public static Vector3Int Dir(int rot) => Forward[Normalize(rot)];
        public static Vector3Int Right(int rot) => Forward[Normalize(rot + 1)];
        public static Vector3Int Left(int rot) => Forward[Normalize(rot + 3)];
        public static Vector3Int Back(int rot) => Forward[Normalize(rot + 2)];

        /// <summary>Footprint size after rotation (x/z swap for 90° and 270°).</summary>
        public static Vector3Int RotatedSize(Vector3Int size, int rot) => (Normalize(rot) & 1) == 1 ? new Vector3Int(size.z, size.y, size.x) : size;

        public static Vector3Int Cell(Vector3 world) => new Vector3Int(Mathf.FloorToInt(world.x), Mathf.FloorToInt(world.y), Mathf.FloorToInt(world.z));
    }
}
