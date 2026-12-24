using System;
using System.Collections.Generic;

namespace Sanmon.Utility.ProceduralGeneration.Map
{
    /// <summary> 从原点向外拼接地块. 相同种子和参数可在内存中重建地图. </summary>
    public static class HexMapGenerator
    {
        public const int MAX_CELLS_PER_PLOT = 100;

        public static HexMap GenerateWorld(int seed) => GenerateWorld(seed, new HexWorldSettings());

        /// <summary> 生成无空洞的圆柱世界. 不可满足的尺寸与格数约束会抛出参数异常. </summary>
        public static HexMap GenerateWorld(int seed, HexWorldSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            var error = settings.Validate();
            if (error != null)
            {
                throw new ArgumentException(error, nameof(settings));
            }

            var cells = new WorldPartition(settings, seed).Build();
            return new WorldGeography(settings, seed, cells).Build();
        }

        /// <summary> 每块格数在闭区间内取值. 上下限相等时固定大小. </summary>
        public static HexMap Generate(int seed, int plotCount = 1000, int minCells = 1, int maxCells = 50)
        {
            if (plotCount < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(plotCount));
            }

            if (minCells < 1 || minCells > MAX_CELLS_PER_PLOT)
            {
                throw new ArgumentOutOfRangeException(nameof(minCells));
            }

            if (maxCells < minCells || maxCells > MAX_CELLS_PER_PLOT)
            {
                throw new ArgumentOutOfRangeException(nameof(maxCells));
            }

            return new Builder(seed).Build(plotCount, minCells, maxCells);
        }

        // 固定整数混合函数, 随机序列不依赖平台的 Random 实现或容器遍历顺序.
        internal static uint Mix(uint value)
        {
            unchecked
            {
                value = (value ^ (value >> 16)) * 0x7feb352d;
                value = (value ^ (value >> 15)) * 0x846ca68b;
                return value ^ (value >> 16);
            }
        }

        // 在间隔 16 格的采样点之间双线性插值. 算术右移保证负坐标向下取整.
        private static int Sample(HexCoord cell, uint seed)
        {
            int Corner(int q, int r)
            {
                var key = unchecked((uint)q * 0x9e3779b9 + (uint)r * 0x85ebca6b + seed);
                return (int)(Mix(key) >> 24);
            }

            var x = cell.Q >> 4;
            var y = cell.R >> 4;
            var u = cell.Q & 15;
            var v = cell.R & 15;
            var a = Corner(x, y) * (16 - u) + Corner(x + 1, y) * u;
            var b = Corner(x, y + 1) * (16 - u) + Corner(x + 1, y + 1) * u;
            return (a * (16 - v) + b * v) >> 8;
        }

        private static HexPlot CreatePlot(int id, HexCoord[] cells, uint seed)
        {
            var height = Sample(cells[0], seed);
            var moisture = Sample(cells[0], seed ^ 0x51ed270b);
            var terrain = height switch
            {
                < 135 => TerrainType.Plain,
                < 180 => TerrainType.Hills,
                _ => TerrainType.Mountain
            };
            var landform = (terrain, moisture) switch
            {
                (TerrainType.Mountain, > 145) => Landform.Snow,
                (TerrainType.Mountain, _) => Landform.Rock,
                (_, < 75) => Landform.Desert,
                (_, > 145) => Landform.Forest,
                _ => Landform.Grassland
            };
            return new HexPlot(id, terrain, CreateLegacyLandform(landform), cells);
        }

        private static LandformDefinition CreateLegacyLandform(Landform landform)
        {
            var names = new[] { "草原", "森林", "荒漠", "岩地", "雪地", "浅海", "深海", "海冰", "苔原", "雨林" };
            var colors = new uint[] { 0x9BC661, 0x358964, 0xEDBF6E, 0x887061, 0xF9F7E9, 0x39A2B7, 0x1A4879, 0xB3DDF1, 0xA5A17E, 0x0F5E4E };
            var index = (int)landform;
            return LandformDefinition.Create(landform.ToString(), names[index], colors[index]);
        }

        private sealed class Builder
        {
            private readonly int _seed;
            private readonly Dictionary<HexCoord, HexPlot> _owners = new();
            private readonly Queue<HexCoord> _frontier = new();
            private readonly HashSet<HexCoord> _visited = new();
            private readonly HexCoord[] _pending = new HexCoord[MAX_CELLS_PER_PLOT];

            internal Builder(int seed)
            {
                _seed = seed;
                _frontier.Enqueue(default);
            }

            internal HexMap Build(int plotCount, int minCells, int maxCells)
            {
                var plots = new HexPlot[plotCount];
                var seed = unchecked((uint)_seed);
                for (var i = 0; i < plotCount; i++)
                {
                    var random = Mix(unchecked(seed + (uint)(i + 1) * 0x9e3779b9));
                    var size = minCells + (int)(random % (uint)(maxCells - minCells + 1));
                    var direction = (int)((random >> 16) % 6);
                    var cells = Grow(minCells, size, direction);
                    var plot = CreatePlot(i + 1, cells, seed);
                    plots[i] = plot;
                    Commit(plot, direction);
                }

                return new HexMap(_seed, plots, _owners);
            }

            // 只从已拼接区域的邻格开始. 封闭空隙能容纳最小地块时填满它, 否则换起点.
            private HexCoord[] Grow(int minCells, int size, int direction)
            {
                while (true)
                {
                    var start = _frontier.Dequeue();
                    if (_owners.ContainsKey(start))
                    {
                        continue;
                    }

                    _visited.Clear();
                    _visited.Add(start);
                    _pending[0] = start;
                    for (var i = 0; i < _visited.Count && _visited.Count < size; i++)
                    {
                        Expand(_pending[i], direction, size);
                    }

                    if (_visited.Count >= minCells)
                    {
                        var cells = new HexCoord[_visited.Count];
                        Array.Copy(_pending, cells, cells.Length);
                        return cells;
                    }
                }
            }

            private void Expand(HexCoord cell, int direction, int size)
            {
                for (var i = 0; i < 6 && _visited.Count < size; i++)
                {
                    var next = cell.Neighbor((direction + i) % 6);
                    if (!_owners.ContainsKey(next) && _visited.Add(next))
                    {
                        _pending[_visited.Count - 1] = next;
                    }
                }
            }

            private void Commit(HexPlot plot, int direction)
            {
                foreach (var cell in plot.Cells)
                {
                    _owners.Add(cell, plot);
                }

                foreach (var cell in plot.Cells)
                {
                    for (var i = 0; i < 6; i++)
                    {
                        var next = cell.Neighbor((direction + i) % 6);
                        if (!_owners.ContainsKey(next))
                        {
                            _frontier.Enqueue(next);
                        }
                    }
                }
            }
        }
    }
}
