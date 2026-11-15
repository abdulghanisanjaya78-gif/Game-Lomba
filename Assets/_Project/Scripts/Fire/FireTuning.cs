using UnityEngine;

namespace ApiDiBawahTanah.Fire
{
    [CreateAssetMenu(fileName = "FireTuning", menuName = "Api di Bawah Tanah/Fire Tuning")]
    public class FireTuning : ScriptableObject
    {
        [Header("Simulation Timing")]
        [Tooltip("Interval waktu pembaruan per tick simulasi (default: 0.5 detik)")]
        public float tickInterval = 0.5f;

        [Header("Fire Growth & Spread (GDD 7.2)")]
        [Tooltip("Laju kenaikan panas mandiri pada sel aktif: S.heat += selfGrowth * (1 - S.moisture) * dt")]
        public float selfGrowth = 0.010f;

        [Tooltip("Laju rambatan panas ke 4 tetangga: N.heat += spreadRate * (1 - N.moisture) * S.heat * dt")]
        public float spreadRate = 0.020f;

        [Tooltip("Laju pengeringan kelembapan tanah per detik: moisture -= dryRate * dt")]
        public float dryRate = 0.002f;

        [Tooltip("Batas minimum kelembapan tanah agar tidak minus")]
        public float minMoisture = 0.05f;

        [Header("Heat Status Thresholds")]
        public float smolderingThreshold = 0.2f; // Membara di bawah tanah
        public float burningThreshold = 0.7f;    // Api muncul ke permukaan (hilang jika protected cell)
        public float scorchedThreshold = 1.0f;   // Hangus permanen

        [Header("Player Tools Parameters (GDD 7.3)")]
        [Tooltip("Jangkauan alat dalam satuan sel dari pemain")]
        public int toolRange = 3;

        [Header("Tool 1 - Tusuk / Probe")]
        public float probeCastTime = 0.6f;       // Waktu diam untuk menusuk
        public float probeRevealDuration = 8.0f; // Durasi tingkat panas terlihat di UI/HUD

        [Header("Tool 2 - Siram / Water Douse")]
        public float waterCostPerDouse = 15f;
        public float douseCooldown = 0.25f;
        public float centerDouseHeat = 0.60f;
        public float centerAddMoisture = 0.50f;
        public float neighborDouseHeat = 0.30f;
        public float neighborAddMoisture = 0.25f;

        [Header("Tool 3 - Gali Parit / Trench")]
        public float trenchDigTime = 1.2f;       // Waktu diam untuk menggali
        public int defaultMaxTrenches = 6;       // Batas pembuatan parit per level

        [Header("Water Tank Capacity")]
        public float maxWaterCapacity = 100f;
        public float waterRefillRate = 40f;      // Kecepatan isi ulang per detik saat dekat kanal
    }
}
