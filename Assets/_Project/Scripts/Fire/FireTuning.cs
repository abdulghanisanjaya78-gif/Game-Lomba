using UnityEngine;

namespace ApiDiBawahTanah.Fire
{
    [CreateAssetMenu(fileName = "FireTuning", menuName = "Api di Bawah Tanah/Fire Tuning")]
    public class FireTuning : ScriptableObject
    {
        [Header("1. Grid & Session Timing (GDD 10.1 & 15)")]
        public int gridWidth = 32;
        public int gridHeight = 32;
        public float cellSize = 2.0f;
        public float sessionDuration = 480f;     // 8 menit sampai hujan (detik 480)
        public float rainWarningTime = 450f;     // Awan mendung & peringatan hujan (detik 450)
        public float rainDuration = 10f;         // Hujan turun selama 10 detik (480-490)
        public float resultDelay = 10f;          // Layar hasil muncul di detik 490

        [Header("2. Simulation Timing & Rates (GDD 10.3)")]
        [Tooltip("Interval waktu pembaruan per tick simulasi (default: 0.5 detik)")]
        public float tickInterval = 0.5f;
        [Tooltip("Laju kenaikan panas mandiri pada sel aktif: S.heat += selfGrowth * (1 - S.moisture) * dt")]
        public float selfGrowth = 0.015f;
        [Tooltip("Laju rambatan panas ke 4 tetangga: N.heat += spreadRate * (1 - N.moisture) * S.heat * dt")]
        public float spreadRate = 0.025f;

        [Header("3. Dryness Curve (GDD 10.5)")]
        [Tooltip("Laju pengeringan dasar awal sesi: dryRate0")]
        public float dryRate0 = 0.003f;
        [Tooltip("Faktor peningkatan laju pengeringan seiring waktu: dryRate(t) = dryRate0 * (1 + dryGrowth * t / 480)")]
        public float dryGrowth = 0.8f;
        [Tooltip("Batas minimum kelembapan tanah agar tidak minus")]
        public float minMoisture = 0.05f;

        [Header("4. Heat Status Thresholds (GDD 10.2)")]
        public float smolderingThreshold = 0.20f; // Membara di bawah tanah
        public float burningThreshold = 0.70f;    // Api muncul ke permukaan (Terbakar)
        public float scorchedThreshold = 1.00f;   // Hangus permanen (Burnt)

        [Header("5. Ignition Director (GDD 10.4)")]
        public float ignitionIntervalStart = 40f; // Interval awal kemunculan bara baru (detik)
        public float ignitionIntervalEnd = 15f;   // Interval akhir kemunculan bara baru (detik)
        public float ignitionHeat = 0.30f;        // Suhu bara baru yang muncul
        public int ignitionMinDistancePlayer = 8; // Jarak minimal dari pemain (sel)
        public int ignitionMinDistanceEmber = 6;  // Jarak minimal dari bara lain (sel)
        public float villageProtectTime = 120f;   // Waktu proteksi desa dari bara baru (detik)

        [Header("6. Player Movement & Tools (GDD 10.6)")]
        public float playerSpeed = 4.0f;
        [Tooltip("Jangkauan alat dalam satuan sel dari pemain")]
        public int toolRange = 3;

        [Header("Tool 1 - Tusuk / Probe")]
        public float probeCastTime = 1.0f;        // Waktu diam untuk menusuk
        public float probeRevealDuration = 8.0f;  // Durasi tingkat panas terlihat di UI/HUD

        [Header("Tool 2 - Siram / Water")]
        public float waterCostPerDouse = 15f;
        public float douseCooldown = 0.30f;
        public float centerDouseHeat = 0.50f;
        public float centerAddMoisture = 0.40f;
        public float neighborDouseHeat = 0.25f;
        public float neighborAddMoisture = 0.20f;

        [Header("Tool 3 - Gali Parit / Trench")]
        public float trenchDigTime = 2.0f;        // Waktu diam untuk menggali
        public int trenchStartCharges = 3;        // Muatan parit awal
        public int trenchMaxCharges = 5;          // Muatan maksimal parit
        public float trenchRegenTime = 25f;       // Waktu pemulihan 1 muatan (detik)

        [Header("7. Water Tank Capacity (GDD 10.7)")]
        public float maxWaterCapacity = 100f;
        public float waterRefillRate = 30f;       // Kecepatan isi ulang per detik saat dekat kanal

        [Header("8. Village & Forest Protection (GDD 10.10 & 10.13)")]
        public float villageDamagePerCell = 4.0f; // Pengurangan integritas per detik per sel terbakar
        public float villageWarnThreshold = 0.45f;
        public float habitatLossLimit = 0.60f;    // Kalah jika >= 60% hutan hangus

        [Header("9. Rain Effect (GDD 10.11)")]
        public float rainHeatDrop = 0.08f;        // Penurunan heat per detik saat hujan
        public float rainMoistureGain = 0.08f;    // Kenaikan moisture per detik saat hujan

        [Header("10. Dog Companion (GDD 10.6 & GDD 3)")]
        [Tooltip("Kecepatan lari anjing saat merespons panggilan (m/s)")]
        public float dogSpeed = 5.0f;
        [Tooltip("Jarak anjing mengikuti pemain saat pasif (meter, ~2.5 sel)")]
        public float dogFollowDistance = 4.5f;
        [Tooltip("Radius deteksi pasif anjing mencium bara (meter, 6 sel)")]
        public float dogSenseRadius = 12.0f;
        [Tooltip("Cooldown panggilan anjing normal (detik)")]
        public float dogCallCooldown = 20.0f;
        [Tooltip("Cooldown panggilan anjing jika tidak ada bara tersembunyi (detik)")]
        public float dogEmptyCooldown = 10.0f;
        [Tooltip("Radius area sorot anjing dalam satuan sel (default 2 = 5x5 sel)")]
        public int dogAreaRadius = 2;
        [Tooltip("Durasi area sorot lingkaran berdenyut di tanah (detik)")]
        public float dogHighlightDuration = 10.0f;
        [Tooltip("Durasi anjing menggonggong di lokasi bara sebelum kembali (detik)")]
        public float dogBarkDuration = 3.5f;

        // Helper calculation for dynamic drying rate at time t
        public float GetDynamicDryRate(float sessionTime)
        {
            float normTime = Mathf.Clamp01(sessionTime / Mathf.Max(1f, sessionDuration));
            return dryRate0 * (1.0f + dryGrowth * normTime);
        }
    }
}
