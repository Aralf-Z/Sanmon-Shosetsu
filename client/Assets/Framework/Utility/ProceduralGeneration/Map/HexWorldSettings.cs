using System.Collections.Generic;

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

        public List<LandformDefinition> Landforms { get; } = CreateDefaultLandforms();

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

            if (Landforms == null || Landforms.Count == 0) return "At least one landform is required.";
            var ids = new HashSet<string>();
            foreach (var landform in Landforms)
            {
                if (landform == null || string.IsNullOrWhiteSpace(landform.Id) || !ids.Add(landform.Id)) return "Landform IDs must be present and unique.";
                if (!IsFactorRange(landform.MinLatitude) || !IsFactorRange(landform.MaxLatitude) || landform.MinLatitude > landform.MaxLatitude ||
                    !IsFactorRange(landform.LatitudeFactor) || !IsFactorRange(landform.MinMoisture) || !IsFactorRange(landform.MaxMoisture) ||
                    landform.MinMoisture > landform.MaxMoisture || !IsFactorRange(landform.MoistureFactor)) return "Latitude, moisture, and landform factors must be between 0 and 1.";

                foreach (var factor in landform.TerrainFactors)
                {
                    if (factor == null || !IsFactorRange(factor.Value)) return "Terrain factors must be between 0 and 1.";
                }

                foreach (var factor in landform.NeighborFactors)
                {
                    if (factor == null || !IsFactorRange(factor.Value)) return "Neighbor factors must be between 0 and 1.";
                }
            }

            foreach (var landform in Landforms)
            {
                foreach (var factor in landform.NeighborFactors)
                {
                    if (!ids.Contains(factor.LandformId)) return "Neighbor factor landform IDs must exist.";
                }
            }

            return null;
        }

        private static bool IsFactorRange(float value) => value >= 0 && value <= 1;

        public HexWorldSettings Clone()
        {
            var result = new HexWorldSettings
            {
                Width = Width,
                Height = Height,
                PlotCount = PlotCount,
                MinCells = MinCells,
                MaxCells = MaxCells,
                OceanPercent = OceanPercent,
                ContinentCores = ContinentCores,
                IslandPercent = IslandPercent,
                Rainfall = Rainfall,
                Temperature = Temperature
            };
            result.Landforms.Clear();
            foreach (var landform in Landforms)
            {
                result.Landforms.Add(landform.Clone());
            }

            return result;
        }

        private static List<LandformDefinition> CreateDefaultLandforms()
        {
            var result = new List<LandformDefinition>();
            Add(result, "grassland", "草原", 0x9BC661, 0.05f, 0.9f, 0.8f, 0.2f, 0.85f, 0.8f,
                (TerrainType.Plain, 1f), (TerrainType.Hills, 0.5f), (TerrainType.Mountain, 0.05f));
            Add(result, "forest", "森林", 0x358964, 0.08f, 0.78f, 0.8f, 0.3f, 0.95f, 0.9f,
                (TerrainType.Plain, 0.8f), (TerrainType.Hills, 0.7f), (TerrainType.Mountain, 0.2f));
            Add(result, "desert", "荒漠", 0xEDBF6E, 0.15f, 0.8f, 0.8f, 0f, 0.38f, 0.9f,
                (TerrainType.Plain, 0.9f), (TerrainType.Hills, 0.35f));
            Add(result, "rock", "岩地", 0x887061, 0f, 1f, 0.8f, 0f, 1f, 0.8f,
                (TerrainType.Mountain, 1f), (TerrainType.Hills, 0.55f));
            Add(result, "snow", "雪地", 0xF9F7E9, 0.75f, 1f, 1f, 0f, 1f, 0.7f,
                (TerrainType.Mountain, 0.95f), (TerrainType.Hills, 0.2f));
            Add(result, "shallow_sea", "浅海", 0x39A2B7, 0f, 1f, 1f, 0f, 1f, 1f,
                (TerrainType.Ocean, 1f));
            Add(result, "deep_sea", "深海", 0x1A4879, 0f, 1f, 0.9f, 0f, 1f, 0.8f,
                (TerrainType.Ocean, 1f));
            Add(result, "sea_ice", "海冰", 0xB3DDF1, 0.85f, 1f, 1f, 0f, 1f, 0.8f,
                (TerrainType.Ocean, 1f));
            Add(result, "tundra", "苔原", 0xA5A17E, 0.62f, 0.92f, 0.9f, 0.1f, 0.65f, 0.8f,
                (TerrainType.Plain, 0.8f), (TerrainType.Hills, 0.6f));
            Add(result, "rainforest", "雨林", 0x0F5E4E, 0f, 0.42f, 0.8f, 0.55f, 1f, 0.9f,
                (TerrainType.Plain, 0.9f), (TerrainType.Hills, 0.55f));
            var shallow = result[5];
            var deep = result[6];
            foreach (var landform in result)
            {
                var landformIsOcean = landform == shallow || landform == deep || landform == result[7];
                shallow.NeighborFactors.Add(new NeighborFactor(landform.Id, landformIsOcean ? 0.6f : 1f));
                deep.NeighborFactors.Add(new NeighborFactor(landform.Id, landformIsOcean ? 1f : 0f));
            }

            return result;
        }

        private static void Add(List<LandformDefinition> target, string id, string name, uint color,
            float minLatitude, float maxLatitude, float latitudeFactor, float minMoisture, float maxMoisture,
            float moistureFactor, params (TerrainType terrain, float value)[] terrainFactors)
        {
            var item = LandformDefinition.Create(id, name, color);
            item.MinLatitude = minLatitude;
            item.MaxLatitude = maxLatitude;
            item.LatitudeFactor = latitudeFactor;
            item.MinMoisture = minMoisture;
            item.MaxMoisture = maxMoisture;
            item.MoistureFactor = moistureFactor;
            foreach (var factor in terrainFactors)
            {
                item.TerrainFactors.Add(new TerrainFactor(factor.terrain, factor.value));
            }

            target.Add(item);
        }
    }
}
