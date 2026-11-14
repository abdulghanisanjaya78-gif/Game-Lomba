namespace ApiDiBawahTanah.Grid
{
    public enum CellType : byte
    {
        Ground = 0,
        Trench = 1,
        Canal = 2,
        Village = 3,
        Forest = 4,
        Obstacle = 5
    }

    public enum CellHeatStatus : byte
    {
        Normal = 0,     // heat < 0.2 (Dingin/Aman)
        Smoldering = 1, // 0.2 <= heat < 0.7 (Membara di bawah tanah, hanya asap tipis)
        Burning = 2,    // 0.7 <= heat < 1.0 (Terbakar di permukaan)
        Scorched = 3    // heat >= 1.0 (Hangus permanen)
    }

    public enum ProbeHeatTier : byte
    {
        Cold = 0, // Dingin (< 0.2)
        Warm = 1, // Hangat (0.2 - 0.7)
        Hot = 2   // Panas (>= 0.7)
    }
}
