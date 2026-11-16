namespace ApiDiBawahTanah.Grid
{
    public enum CellType : byte
    {
        Ground = 0,    // Tanah gambut biasa
        Trench = 1,    // Parit sekat buatan pemain
        Canal = 2,     // Kanal air utama
        Village = 3,   // Pemukiman warga (Desa)
        Forest = 4,    // Hutan habitat satwa
        Obstacle = 5,  // Rintangan alami (batu/pohon tumbang)
        Bridge = 6     // Jembatan kayu penyeberangan kanal
    }

    public enum CellHeatStatus : byte
    {
        Normal = 0,     // heat < 0.2 (Dingin/Aman)
        Smoldering = 1, // 0.2 <= heat < 0.7 (Membara di bawah tanah, hanya asap tipis)
        Burning = 2,    // 0.7 <= heat < 1.0 (Terbakar di permukaan)
        Scorched = 3    // heat >= 1.0 (Hangus permanen, tidak menularkan panas)
    }

    public enum ProbeHeatTier : byte
    {
        Cold = 0,    // Dingin (< 0.20) -> Biru
        Warm = 1,    // Hangat (0.20 - 0.45) -> Kuning
        Hot = 2,     // Panas (0.45 - 0.70) -> Oranye
        VeryHot = 3  // Sangat Panas (>= 0.70) -> Merah
    }
}
