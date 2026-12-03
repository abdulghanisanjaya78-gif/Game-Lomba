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
        public float villageProtectTime = 180f;   // Waktu proteksi desa dari bara baru (default: 180 detik)

        [Header("6. Player Movement & Tools (GDD 10.6)")]
        public float playerSpeed = 4.0f;
        [Tooltip("Jangkauan alat dalam satuan sel dari pemain")]
        public int toolRange = 3;

        [Header("Tool 1 - Tusuk / Probe")]
        public float probeCastTime = 1.0f;        // Waktu diam untuk menusuk
        public float probeRevealDuration = 8.0f;  // Durasi tingkat panas terlihat di UI/HUD

        [Header("Tool 2 - Siram / Hose (GDD 10.6 & 15)")]
        [Tooltip("Jangkauan normal selang semprot dalam satuan sel (default: 4 sel)")]
        public float hoseRange = 4.0f;
        [Tooltip("Ambang batas air tangki di mana tekanan mulai drop (default: 25 L)")]
        public float lowPressureThreshold = 25.0f;
        [Tooltip("Jangkauan semprot saat tekanan rendah (default: 2.5 sel)")]
        public float lowPressureRange = 2.5f;
        [Tooltip("Konsumsi air per detik saat menyemprot kontinu (default: 8 L/dtk)")]
        public float hoseCostPerSecond = 8.0f;
        [Tooltip("Pengurangan heat per detik pada sel target (0.52 = padam dalam 1 s/d 1.5 detik, maks 1.8 detik)")]
        public float hoseHeatCenter = 0.52f;
        [Tooltip("Penambahan moisture per detik pada sel target (default: 0.40/dtk)")]
        public float hoseMoistureCenter = 0.40f;
        [Tooltip("Pengurangan heat per detik pada 4 tetangga (default: 0.26/dtk)")]
        public float hoseHeatNeighbor = 0.26f;
        [Tooltip("Penambahan moisture per detik pada 4 tetangga (default: 0.20/dtk)")]
        public float hoseMoistureNeighbor = 0.20f;
        [Tooltip("Faktor kecepatan gerak pemain saat menyemprot air (default: 0.6 = 60%)")]
        public float spraySpeedFactor = 0.60f;

        // Nilai cadangan untuk backward-compatibility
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

        [Header("11. Environmental Destruction & VFX (GDD 14)")]
        [Tooltip("Getaran trauma kamera saat api baru muncul di permukaan (GDD 14)")]
        public float surfaceIgniteTrauma = 0.24f;
        [Tooltip("Getaran trauma kamera saat pohon besar tumbang menghantam tanah")]
        public float treeCollapseTrauma = 0.45f;
        [Tooltip("Jarak maksimum (meter) redaman getaran kamera dan SFX lingkungan")]
        public float vfxShakeMaxDistance = 24.0f;
        [Tooltip("Sudut goyangan maksimum pohon saat mulai dilalap api terbuka (derajat)")]
        public float treeSwayAngle = 7.5f;
        [Tooltip("Durasi animasi tumbang gravitasi pohon hingga menghantam tanah (detik)")]
        public float treeFallDuration = 1.05f;
        [Tooltip("Batas kuota pohon yang boleh tumbang bersamaan agar seperti efek domino alami")]
        public int maxSimultaneousTreeFalls = 4;
        [Tooltip("Kedalaman amblesan ubin tanah gambut setelah hangus (meter)")]
        public float peatSubsidenceDepth = 0.042f;
        [Tooltip("Jumlah maksimum Point Light api dinamis di dalam object pool")]
        public int activeFireLightCount = 5;

        [Header("12. Outer World Atmosphere & Wildfire Reaction VFX")]
        [Tooltip("Sudut ayunan angin alami kanopi pohon luar pada kondisi aman (derajat)")]
        public float outerWindSwayDegrees = 2.8f;
        [Tooltip("Pengali kekuatan angin pohon luar saat mendung/hujan (detik 450+)")]
        public float outerStormSwayMultiplier = 1.65f;
        [Tooltip("Pengali guncangan angin panas pada pohon tepi saat api permukaan berkobar di dekatnya")]
        public float outerFireThermalSwayMultiplier = 2.0f;
        [Tooltip("Laju emisi daun gugur halus di hutan luar (partikel/detik)")]
        public float outerLeafEmissionRate = 4.5f;
        [Tooltip("Laju emisi kunang-kunang rawa halus di hutan luar (partikel/detik)")]
        public float outerFireflyEmissionRate = 2.5f;
        [Tooltip("Laju emisi kabut tipis cakrawala kemarau di zona hangus luar timur laut (partikel/detik)")]
        public float outerHorizonHazeRate = 2.5f;
        [Tooltip("Laju emisi asap latar luar saat hutan permukaan terbakar (partikel/detik)")]
        public float outerWildfireSmokeWallRate = 5.5f;
        [Tooltip("Kekuatan tarikan kabut hangat berasap di cakrawala jauh saat kebakaran hutan membesar (0..1)")]
        [Range(0f, 1f)]
        public float outerMaxFogWildfirePull = 0.38f;

        [Header("13. Water Ultimate - Bom Air Raksasa [Q]")]
        [Tooltip("Muatan maksimum ultimate (persen 0..100)")]
        public float waterUltimateMaxCharge = 100f;
        [Tooltip("Pengisian pasif otomatis per detik (~1.0%/detik = 100 detik murni)")]
        public float waterUltimatePassiveChargePerSec = 1.0f;
        [Tooltip("Bonus pengisian tiap 1 petak api/bara berhasil dipadamkan secara manual")]
        public float waterUltimateChargePerExtinguish = 3.5f;
        [Tooltip("Bonus pengisian tiap kali selesai menggali 1 parit sekat")]
        public float waterUltimateChargePerTrench = 2.5f;
        [Tooltip("Jarak lempar maksimal bom air dari posisi pemain (dalam satuan petak grid)")]
        public int waterUltimateRangeCells = 10;
        [Tooltip("Radius ledakan Chebyshev (2 = area 5x5 petak)")]
        public int waterUltimateRadiusCells = 2;
        [Tooltip("Penurunan panas instan di area pusat & ring dalam 3x3")]
        public float waterUltimateCenterHeatDrop = 1.25f;
        [Tooltip("Penurunan panas instan di ring luar 5x5")]
        public float waterUltimateEdgeHeatDrop = 0.90f;
        [Tooltip("Penambahan kelembapan tanah di ring luar 5x5 (pusat langsung 1.0)")]
        public float waterUltimateEdgeMoistureAdd = 0.75f;
        [Tooltip("Durasi terbang parabola proyektil bom air sebelum meledak (detik)")]
        public float waterUltimateFlightDuration = 0.36f;

        [Header("14. 3-Phase Late-Game Fire Escalation")]
        [Tooltip("Pengali tambahan laju tumbuh & rambatan api menjelang akhir sesi (0.48 = +48% pada detik 480)")]
        public float lateFireEscalationBonus = 0.48f;

        [Header("15. Special Explosive Fire (Api Letup Lompat Sungai/Parit)")]
        [Tooltip("Waktu minimum sesi sebelum api spesial boleh muncul (detik)")]
        public float explosiveFireFirstDelay = 115f;
        [Tooltip("Rentang interval kemunculan api letup (jarang: 75..105 detik)")]
        public float explosiveFireIntervalMin = 75f;
        public float explosiveFireIntervalMax = 105f;
        [Tooltip("Durasi peringatan sebelum meledak agar pemain sempat memadamkan (detik)")]
        public float explosiveFireFuseDuration = 5.5f;
        [Tooltip("Ambang suhu di mana api letup dianggap berhasil dijinakkan jika didinginkan")]
        public float explosiveFireDefuseHeat = 0.45f;
        [Tooltip("Durasi terbang parabola bola api menyeberangi sungai/parit (detik)")]
        public float explosiveFireFlightDuration = 1.15f;
        [Tooltip("Jarak minimal & maksimal lompatan bara api dalam sel")]
        public int explosiveFireMinJumpCells = 4;
        public int explosiveFireMaxJumpCells = 9;
        [Tooltip("Jumlah bola api lompat per ledakan (1..2)")]
        public int explosiveFireProjectileCount = 2;

        // Helper calculation for dynamic drying rate at time t
        public float GetDynamicDryRate(float sessionTime)
        {
            float normTime = Mathf.Clamp01(sessionTime / Mathf.Max(1f, sessionDuration));
            return dryRate0 * (1.0f + dryGrowth * normTime);
        }

        // Smooth 3-phase escalation multiplier (stays near 1.0 early, ramps sharply in minutes 3..8)
        public float GetFireEscalationMultiplier(float sessionTime)
        {
            float normTime = Mathf.Clamp01(sessionTime / Mathf.Max(1f, sessionDuration));
            float curve = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((normTime - 0.18f) / 0.82f));
            return 1.0f + Mathf.Max(0f, lateFireEscalationBonus) * curve;
        }
    }
}
