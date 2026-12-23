using System;
using System.Collections.Generic;

namespace Sanmon.Utility.ProceduralGeneration.Map
{
    public enum TerrainType
    {
        Plain = 0,
        Hills = 1,
        Mountain = 2
    }

    public enum Landform
    {
        Grassland = 0,
        Forest = 1,
        Desert = 2,
        Rock = 3,
        Snow = 4
    }

    /// <summary> 轴向坐标, 第三轴为 -Q-R. </summary>
    public readonly struct HexCoord : IEquatable<HexCoord>
    {
        private static readonly HexCoord[] _steps =
        {
            new(1, 0), new(0, 1), new(-1, 1), new(-1, 0), new(0, -1), new(1, -1)
        };

        public int Q { get; }

        public int R { get; }

        public HexCoord(int q, int r)
        {
            Q = q;
            R = r;
        }

        /// <summary> 从正 Q 轴向正 R 轴依次编号 0 到 5. </summary>
        public HexCoord Neighbor(int direction)
        {
            var step = _steps[direction];
            return new HexCoord(Q + step.Q, R + step.R);
        }

        public override int GetHashCode() => unchecked(Q * 73856093 ^ R * 19349663);

        public override bool Equals(object obj) => obj is HexCoord other && Equals(other);

        public bool Equals(HexCoord other) => Q == other.Q && R == other.R;
    }

    /// <summary> 同一地块的所有六边形共享地形和地貌. </summary>
    public sealed class HexPlot
    {
        /// <summary> 从 1 开始, 与地图中的生成顺序一致. </summary>
        public int Id { get; }

        public TerrainType Terrain { get; }

        public Landform Landform { get; }

        public IReadOnlyList<HexCoord> Cells { get; }

        internal HexPlot(int id, TerrainType terrain, Landform landform, HexCoord[] cells)
        {
            Id = id;
            Terrain = terrain;
            Landform = landform;
            Cells = Array.AsReadOnly(cells);
        }
    }

    public sealed class HexMap
    {
        public int Seed { get; }

        public IReadOnlyList<HexPlot> Plots { get; }

        public int CellCount => _owners.Count;

        private readonly Dictionary<HexCoord, HexPlot> _owners;

        internal HexMap(int seed, HexPlot[] plots, Dictionary<HexCoord, HexPlot> owners)
        {
            Seed = seed;
            Plots = Array.AsReadOnly(plots);
            _owners = owners;
        }

        public bool TryGetPlot(HexCoord cell, out HexPlot plot) => _owners.TryGetValue(cell, out plot);
    }
}
