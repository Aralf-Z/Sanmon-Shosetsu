using System;
using System.Collections.Generic;

namespace Sanmon.Utility.ProceduralGeneration.Map
{
    public enum TerrainType
    {
        Plain = 0,
        Hills = 1,
        Mountain = 2,
        Ocean = 3
    }

    public enum Landform
    {
        Grassland = 0,
        Forest = 1,
        Desert = 2,
        Rock = 3,
        Snow = 4,
        ShallowSea = 5,
        DeepSea = 6,
        SeaIce = 7,
        Tundra = 8,
        Rainforest = 9
    }

    public enum LandmassType
    {
        None = 0,
        Continent = 1,
        Island = 2
    }

    /// <summary> 轴向坐标, 第三轴为 -Q-R. </summary>
    public readonly struct HexCoord : IEquatable<HexCoord>
    {
        private static readonly HexCoord[] _steps =
        {
            new(1, 0), new(0, 1), new(-1, 1), new(-1, 0), new(0, -1), new(1, -1)
        };

        /// <summary> 奇数行向右偏半格. 行号 R 从南往北递增. </summary>
        public static HexCoord FromOffset(int column, int row) => new(column - (row >> 1), row);

        public int Column => Q + (R >> 1);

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

        public LandformDefinition Landform { get; }

        public IReadOnlyList<HexCoord> Cells { get; }

        /// <summary> 世界地图中同一片连通陆地共享编号, 海洋或未划分时为 0. </summary>
        public int LandmassId { get; }

        public LandmassType Landmass { get; }

        internal HexPlot(int id, TerrainType terrain, LandformDefinition landform, HexCoord[] cells, int landmassId = 0, LandmassType landmass = LandmassType.None)
        {
            Id = id;
            Terrain = terrain;
            Landform = landform;
            Cells = Array.AsReadOnly(cells);
            LandmassId = landmassId;
            Landmass = landmass;
        }
    }

    public sealed class HexMap
    {
        internal static HexCoord Wrap(HexCoord cell, int width)
        {
            var column = (cell.Q % width + (cell.R >> 1)) % width;
            if (column < 0)
            {
                column += width;
            }

            return HexCoord.FromOffset(column, cell.R);
        }

        /// <summary> 按六边形列数与行数计. 自由扩展图均为 0. </summary>
        public int Width { get; }

        public int Height { get; }

        public bool WrapsEastWest => Width > 0;

        public int Seed { get; }

        public IReadOnlyList<HexPlot> Plots { get; }

        public int CellCount => _owners.Count;

        private readonly Dictionary<HexCoord, HexPlot> _owners;

        internal HexMap(int seed, HexPlot[] plots, Dictionary<HexCoord, HexPlot> owners, int width = 0, int height = 0)
        {
            Width = width;
            Height = height;
            Seed = seed;
            Plots = Array.AsReadOnly(plots);
            _owners = owners;
        }

        /// <summary> 世界地图允许跨任意圈经度查询. </summary>
        public bool TryGetPlot(HexCoord cell, out HexPlot plot)
        {
            if (WrapsEastWest)
            {
                cell = Wrap(cell, Width);
            }

            return _owners.TryGetValue(cell, out plot);
        }

        /// <summary> 返回地图内的规范坐标. 越过南北极或自由图边界时返回 false. </summary>
        public bool TryGetNeighbor(HexCoord cell, int direction, out HexCoord neighbor)
        {
            neighbor = default;
            if (!TryGetPlot(cell, out _)) return false;

            if (WrapsEastWest)
            {
                cell = Wrap(cell, Width);
            }

            var next = cell.Neighbor(direction);
            neighbor = WrapsEastWest
                ? Wrap(next, Width)
                : next;
            return _owners.ContainsKey(neighbor);
        }
    }
}
