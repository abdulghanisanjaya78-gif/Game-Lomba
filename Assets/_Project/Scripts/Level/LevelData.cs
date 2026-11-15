using UnityEngine;
using ApiDiBawahTanah.Grid;

namespace ApiDiBawahTanah.Level
{
    [CreateAssetMenu(fileName = "LevelData_01", menuName = "Api di Bawah Tanah/Level Data")]
    public class LevelData : ScriptableObject
    {
        [Header("Level Identity")]
        public int levelIndex = 1;
        public string levelName = "Level 1: Latihan Deteksi Dini";
        [TextArea(2, 3)]
        public string levelDescription = "Temukan 1 titik bara api bawah tanah dan padamkan dengan air kanal.";

        [Header("Mechanic Flags")]
        public bool hasVillage = false;
        public bool allowTrench = false;

        [Header("Grid Setup")]
        public int gridWidth = 24;
        public int gridHeight = 24;
        public float cellSize = 2.0f;
        public int seed = 1337;

        [Header("Moisture Parameters (GDD 7.2)")]
        [Range(0f, 1f)] public float minInitialMoisture = 0.25f;
        [Range(0f, 1f)] public float maxInitialMoisture = 0.55f;

        [Header("Initial Fire Points (Bawah Tanah)")]
        public GridCoord[] initialFireCoords;

        [Header("Canal Position (Kolom Kanal)")]
        public int canalStartCol = 0;
        public int canalEndCol = 1;

        [Header("Village Area (Protected Cells)")]
        public int villageMinX = 16;
        public int villageMaxX = 23;
        public int villageMinZ = 0;
        public int villageMaxZ = 8;

        [Header("Forest Area")]
        public int forestMinX = 10;
        public int forestMaxX = 23;
        public int forestMinZ = 16;
        public int forestMaxZ = 23;

        [Header("Obstacles")]
        public GridCoord[] obstacleCoords;

        [Header("Gameplay Constraints")]
        public float timeLimit = 180f; // 3 menit
        public int maxTrenches = 6;

        [Header("Star Thresholds (GDD 7.6)")]
        public float twoStarLandSaved = 0.70f;
        public float threeStarLandSaved = 0.90f;
        public float twoStarWildlifeSaved = 0.70f;
        public float threeStarWildlifeSaved = 0.90f;
        public float threeStarTimeRemainingPercent = 0.20f;
    }
}
