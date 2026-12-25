using System;
using System.Collections.Generic;

namespace Sanmon.Utility.ProceduralGeneration.Map
{
    /// <summary> 地貌的可编辑规则. 各影响因子均限制在 0 到 1. </summary>
    public sealed class LandformDefinition
    {
        public string Id { get; set; }

        public string Name { get; set; }

        public uint Color { get; set; }

        public float MinLatitude { get; set; }

        public float MaxLatitude { get; set; } = 1;

        public float LatitudeFactor { get; set; } = 1;

        public float MinMoisture { get; set; }

        public float MaxMoisture { get; set; } = 1;

        public float MoistureFactor { get; set; } = 1;

        public List<TerrainFactor> TerrainFactors { get; } = new();

        public List<NeighborFactor> NeighborFactors { get; } = new();

        public float GetTerrainFactor(TerrainType terrain)
        {
            foreach (var factor in TerrainFactors)
            {
                if (factor.Terrain == terrain) return factor.Value;
            }

            return 0;
        }

        public float GetNeighborFactor(string landformId)
        {
            foreach (var factor in NeighborFactors)
            {
                if (factor.LandformId == landformId) return factor.Value;
            }

            return 1;
        }

        public float Score(TerrainType terrain, double latitude, double moisture, IReadOnlyList<LandformDefinition> neighbors)
        {
            var terrainFactor = GetTerrainFactor(terrain);
            var latitudeFactor = latitude >= MinLatitude && latitude <= MaxLatitude ? LatitudeFactor : 0;
            var moistureFactor = moisture >= MinMoisture && moisture <= MaxMoisture ? MoistureFactor : 0;
            var neighborFactor = 1f;
            if (neighbors.Count > 0)
            {
                neighborFactor = 0;
                foreach (var neighbor in neighbors)
                {
                    neighborFactor += GetNeighborFactor(neighbor.Id);
                }

                neighborFactor /= neighbors.Count;
                neighborFactor = System.Math.Max(neighborFactor, 0.01f);
            }

            return terrainFactor * latitudeFactor * moistureFactor * neighborFactor;
        }

        public LandformDefinition Clone()
        {
            var result = new LandformDefinition
            {
                Id = Id,
                Name = Name,
                Color = Color,
                MinLatitude = MinLatitude,
                MaxLatitude = MaxLatitude,
                LatitudeFactor = LatitudeFactor,
                MinMoisture = MinMoisture,
                MaxMoisture = MaxMoisture,
                MoistureFactor = MoistureFactor
            };
            foreach (var factor in TerrainFactors)
            {
                result.TerrainFactors.Add(new TerrainFactor(factor.Terrain, factor.Value));
            }

            foreach (var factor in NeighborFactors)
            {
                result.NeighborFactors.Add(new NeighborFactor(factor.LandformId, factor.Value));
            }

            return result;
        }

        public static LandformDefinition Create(string id, string name, uint color)
        {
            return new LandformDefinition { Id = id, Name = name, Color = color };
        }
    }

    public sealed class TerrainFactor
    {
        public TerrainType Terrain { get; }

        public float Value { get; set; }

        public TerrainFactor(TerrainType terrain, float value)
        {
            Terrain = terrain;
            Value = value;
        }
    }

    public sealed class NeighborFactor
    {
        public string LandformId { get; }

        public float Value { get; set; }

        public NeighborFactor(string landformId, float value)
        {
            LandformId = landformId;
            Value = value;
        }
    }
}
