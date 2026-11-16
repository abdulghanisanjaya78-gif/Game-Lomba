using System.Collections.Generic;
using UnityEngine;

namespace ApiDiBawahTanah.Grid
{
    public static class MapLayoutData
    {
        public const int GridWidth = 32;
        public const int GridHeight = 32;
        public const float CellSize = 2.0f;

        // Player spawn point on dirt road near river meander (sel 15, 14)
        public static readonly GridCoord PlayerSpawnCoord = new GridCoord(15, 14);
        public static readonly Vector3 PlayerSpawnWorldPos = new Vector3(15f * CellSize, 0.05f, 14f * CellSize);

        // Serpentine River / Canal coordinates (2 to 3 cells wide organic flow)
        public static readonly HashSet<GridCoord> RiverCoords = new HashSet<GridCoord>()
        {
            // North segment
            new GridCoord(13, 31), new GridCoord(14, 31), new GridCoord(15, 31),
            new GridCoord(13, 30), new GridCoord(14, 30), new GridCoord(15, 30),
            new GridCoord(12, 29), new GridCoord(13, 29), new GridCoord(14, 29),
            new GridCoord(12, 28), new GridCoord(13, 28), new GridCoord(14, 28),
            new GridCoord(11, 27), new GridCoord(12, 27), new GridCoord(13, 27),
            new GridCoord(11, 26), new GridCoord(12, 26), new GridCoord(13, 26),
            new GridCoord(11, 25), new GridCoord(12, 25),
            
            // North Bridge Crossing (z = 24)
            new GridCoord(10, 24), new GridCoord(11, 24), new GridCoord(12, 24),
            new GridCoord(10, 23), new GridCoord(11, 23), new GridCoord(12, 23),
            
            // Mid-North curve & bulge (z = 16..22)
            new GridCoord(9, 22), new GridCoord(10, 22), new GridCoord(11, 22),
            new GridCoord(8, 21), new GridCoord(9, 21), new GridCoord(10, 21),
            new GridCoord(7, 20), new GridCoord(8, 20), new GridCoord(9, 20),
            new GridCoord(6, 19), new GridCoord(7, 19), new GridCoord(8, 19),
            new GridCoord(5, 18), new GridCoord(6, 18), new GridCoord(7, 18),
            new GridCoord(4, 17), new GridCoord(5, 17), new GridCoord(6, 17),
            new GridCoord(3, 16), new GridCoord(4, 16), new GridCoord(5, 16),
            
            // West Bridge Crossing (z = 15)
            new GridCoord(3, 15), new GridCoord(4, 15), new GridCoord(5, 15),
            new GridCoord(3, 14), new GridCoord(4, 14), new GridCoord(5, 14),

            // South-West loop & meander (z = 0..13)
            new GridCoord(3, 13), new GridCoord(4, 13), new GridCoord(5, 13),
            new GridCoord(4, 12), new GridCoord(5, 12), new GridCoord(6, 12),
            new GridCoord(5, 11), new GridCoord(6, 11), new GridCoord(7, 11),
            new GridCoord(6, 10), new GridCoord(7, 10), new GridCoord(8, 10),
            new GridCoord(7, 9), new GridCoord(8, 9), new GridCoord(9, 9),
            new GridCoord(8, 8), new GridCoord(9, 8), new GridCoord(10, 8),
            new GridCoord(9, 7), new GridCoord(10, 7), new GridCoord(11, 7),
            new GridCoord(10, 6), new GridCoord(11, 6), new GridCoord(12, 6),
            new GridCoord(11, 5), new GridCoord(12, 5), new GridCoord(13, 5),
            new GridCoord(11, 4), new GridCoord(12, 4), new GridCoord(13, 4),
            new GridCoord(11, 3), new GridCoord(12, 3), new GridCoord(13, 3),
            new GridCoord(11, 2), new GridCoord(12, 2), new GridCoord(13, 2),
            new GridCoord(11, 1), new GridCoord(12, 1), new GridCoord(13, 1),
            new GridCoord(11, 0), new GridCoord(12, 0), new GridCoord(13, 0)
        };

        // Bridges (spanning cells across river)
        public static readonly GridCoord NorthBridgeCoord = new GridCoord(11, 24);
        public static readonly GridCoord WestBridgeCoord = new GridCoord(4, 15);

        public static readonly HashSet<GridCoord> BridgeCoords = new HashSet<GridCoord>()
        {
            new GridCoord(10, 24), new GridCoord(11, 24), new GridCoord(12, 24), // North Bridge
            new GridCoord(3, 15), new GridCoord(4, 15), new GridCoord(5, 15)     // West Bridge
        };

        // Dirt Road / Path coordinates
        public static readonly HashSet<GridCoord> DirtRoadCoords = new HashSet<GridCoord>()
        {
            // From Village Gate (18, 9) to Central Junction (15, 14)
            new GridCoord(18, 9), new GridCoord(17, 9), new GridCoord(17, 10), 
            new GridCoord(16, 11), new GridCoord(16, 12), new GridCoord(15, 13), new GridCoord(15, 14),

            // North branch towards North Bridge & Jungle
            new GridCoord(15, 15), new GridCoord(15, 16), new GridCoord(14, 17),
            new GridCoord(14, 18), new GridCoord(14, 19), new GridCoord(13, 20),
            new GridCoord(13, 21), new GridCoord(13, 22), new GridCoord(13, 23),
            new GridCoord(12, 24), new GridCoord(11, 24), new GridCoord(10, 24), // Across North Bridge
            new GridCoord(9, 24), new GridCoord(8, 25), new GridCoord(7, 25),
            new GridCoord(6, 26), new GridCoord(5, 26), new GridCoord(4, 27),

            // West branch towards West Bridge
            new GridCoord(14, 14), new GridCoord(13, 14), new GridCoord(12, 14),
            new GridCoord(11, 14), new GridCoord(10, 14), new GridCoord(9, 14),
            new GridCoord(8, 15), new GridCoord(7, 15), new GridCoord(6, 15),
            new GridCoord(5, 15), new GridCoord(4, 15), new GridCoord(3, 15), // Across West Bridge
            new GridCoord(2, 15), new GridCoord(1, 15),

            // Northeast branch towards Burnt Zone
            new GridCoord(16, 15), new GridCoord(17, 16), new GridCoord(18, 17),
            new GridCoord(19, 18), new GridCoord(20, 19), new GridCoord(21, 20)
        };

        // Village bounds (Southeast)
        public const int VillageMinX = 18;
        public const int VillageMaxX = 30;
        public const int VillageMinZ = 1;
        public const int VillageMaxZ = 13;

        // Wildlife Sanctuary bounds (Northwest)
        public const int ForestMinX = 1;
        public const int ForestMaxX = 11;
        public const int ForestMinZ = 19;
        public const int ForestMaxZ = 31;

        // Northeast Smoldering / Burnt Peat Zone
        public static bool IsNortheastBurntZone(int x, int z)
        {
            return (x >= 19 && x <= 28 && z >= 19 && z <= 29);
        }

        // Southwest Smoldering / Burnt Peat Zone
        public static bool IsSouthwestBurntZone(int x, int z)
        {
            return (x >= 2 && x <= 9 && z >= 2 && z <= 9);
        }

        public static bool IsVillage(int x, int z)
        {
            return (x >= VillageMinX && x <= VillageMaxX && z >= VillageMinZ && z <= VillageMaxZ);
        }

        public static bool IsForest(int x, int z)
        {
            return (x >= ForestMinX && x <= ForestMaxX && z >= ForestMinZ && z <= ForestMaxZ);
        }

        public static bool IsCanal(int x, int z)
        {
            return RiverCoords.Contains(new GridCoord(x, z));
        }

        public static bool IsBridge(int x, int z)
        {
            return BridgeCoords.Contains(new GridCoord(x, z));
        }

        public static bool IsDirtRoad(int x, int z)
        {
            return DirtRoadCoords.Contains(new GridCoord(x, z));
        }
    }
}
