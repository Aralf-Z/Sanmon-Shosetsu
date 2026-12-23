namespace Sanmon.Utility.ProceduralGeneration.Map
{
    /// <summary> 世界地图按奇行偏移网格计量. 地块数包含海洋和冰盖. </summary>
    public sealed class HexWorldSettings
    {
        public int Width { get; set; } = 240;

        public int Height { get; set; } = 120;

        public int PlotCount { get; set; } = 2400;

        public int MinCells { get; set; } = 1;

        public int MaxCells { get; set; } = 32;

        /// <summary> 以格数计算的海洋目标百分比, 包含海冰. </summary>
        public int OceanPercent { get; set; } = 64;

        /// <summary> 大陆隆起区数量. 相邻隆起区可能相连. </summary>
        public int ContinentCores { get; set; } = 3;

        /// <summary> 从陆地预算中预留给外海岛屿的百分比. </summary>
        public int IslandPercent { get; set; } = 8;

        public int Rainfall { get; set; } = 50;

        public int Temperature { get; set; } = 50;

        /// <summary> 返回首个约束冲突, 参数可用时返回 null. </summary>
        public string Validate()
        {
            if (Width < 3 || Height < 3 || (long)Width * Height > int.MaxValue) return "宽高至少为 3 格，总格数不能超过 Int32 上限。";

            if (MinCells < 1 || MaxCells > HexMapGenerator.MAX_CELLS_PER_PLOT || MinCells > MaxCells) return "每块 1–100 格，最少格数不能超过最多格数。";

            var total = Width * Height;
            var minPlots = (total - 1) / MaxCells + 1;
            var maxPlots = total / MinCells;
            if (minPlots > maxPlots) return "当前格数范围无法填满地图，请调整宽高或放宽限制。";

            if (PlotCount < minPlots || PlotCount > maxPlots) return $"共 {total:N0} 格，可分为 {minPlots:N0}–{maxPlots:N0} 块。";

            if (ContinentCores < 1 || ContinentCores > 8) return "大陆核心数须在 1–8 之间。";

            if (OceanPercent < 20 || OceanPercent > 90 || IslandPercent < 0 || IslandPercent > 40) return "海洋目标为 20–90%，海岛预算为陆地的 0–40%。";

            if (Rainfall < 0 || Rainfall > 100 || Temperature < 0 || Temperature > 100) return "降水和气温须在 0–100 之间。";

            return null;
        }
    }
}
