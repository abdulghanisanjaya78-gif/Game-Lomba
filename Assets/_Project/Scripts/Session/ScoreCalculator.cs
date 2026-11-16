using UnityEngine;
using ApiDiBawahTanah.Grid;
using ApiDiBawahTanah.Village;
using ApiDiBawahTanah.Wildlife;

namespace ApiDiBawahTanah.Session
{
    public struct SessionScoreResult
    {
        public bool isWon;
        public string endReason;
        public float landSavedPercent;
        public float wildlifeSavedPercent;
        public float villageSavedPercent;
        public int extinguishedCount;
        public int totalScore;
        public int stars;
        public int savedCells;
        public int totalFlammableCells;
        public int aliveWildlife;
        public int totalWildlife;
    }

    public static class ScoreCalculator
    {
        public static SessionScoreResult CalculateScore(
            FireGrid grid, 
            VillageIntegrity village, 
            WildlifeManager wildlife, 
            int extinguishedByPlayer, 
            bool won, 
            string reason)
        {
            SessionScoreResult res = new SessionScoreResult();
            res.isWon = won;
            res.endReason = reason;

            // 1. Land Saved calculation (GDD 10.12)
            int totalFlammable = 0;
            int scorched = 0;

            if (grid != null)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    for (int z = 0; z < grid.Height; z++)
                    {
                        if (grid.IsFlammable(x, z))
                        {
                            totalFlammable++;
                            if (grid.GetHeat(x, z) >= 1.0f)
                            {
                                scorched++;
                            }
                        }
                    }
                }
            }

            res.totalFlammableCells = totalFlammable;
            res.savedCells = totalFlammable - scorched;
            res.landSavedPercent = totalFlammable > 0 ? (float)res.savedCells / totalFlammable : 1.0f;

            // 2. Wildlife Saved (GDD 10.12: 8 animals total)
            res.totalWildlife = wildlife != null ? wildlife.TotalCount : 8;
            res.aliveWildlife = wildlife != null ? wildlife.AliveCount : 8;
            res.wildlifeSavedPercent = res.totalWildlife > 0 ? (float)res.aliveWildlife / res.totalWildlife : 1.0f;

            // 3. Village Saved (0 to 1)
            float vInt = village != null ? village.CurrentIntegrity : 100f;
            res.villageSavedPercent = Mathf.Clamp01(vInt / 100f);

            // 4. Extinguished count (capped at 50)
            res.extinguishedCount = Mathf.Clamp(extinguishedByPlayer, 0, 50);

            // 5. Total Score calculation (GDD 10.12)
            // score = round( 1000 * landSaved + 600 * wildlifeSaved + 400 * villageSaved + 10 * extinguished )
            float rawScore = (1000f * res.landSavedPercent) + 
                             (600f * res.wildlifeSavedPercent) + 
                             (400f * res.villageSavedPercent) + 
                             (10f * res.extinguishedCount);
            res.totalScore = Mathf.RoundToInt(rawScore);

            // 6. Star Rating
            if (won)
            {
                res.stars = 1; // 1 star for winning (survived until rain)
                if (res.landSavedPercent >= 0.60f && res.wildlifeSavedPercent >= 0.60f && res.villageSavedPercent >= 0.70f)
                {
                    res.stars = 2;
                }
                if (res.landSavedPercent >= 0.85f && res.wildlifeSavedPercent >= 0.85f && res.villageSavedPercent >= 0.90f)
                {
                    res.stars = 3;
                }
            }
            else
            {
                res.stars = 0; // No stars on defeat
            }

            return res;
        }
    }
}
