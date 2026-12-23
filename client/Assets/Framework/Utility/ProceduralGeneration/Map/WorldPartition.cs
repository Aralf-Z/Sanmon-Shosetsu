using System.Collections.Generic;

namespace Sanmon.Utility.ProceduralGeneration.Map
{
    // 先沿覆盖全图的连续路径分段, 再交换边界格. 每一步都保持地块连通且格数合法.
    internal sealed class WorldPartition
    {
        private readonly HexWorldSettings _settings;
        private readonly int[] _owner;
        private readonly int[] _sizes;
        private readonly int[] _ring = new int[6];
        private uint _state;

        internal WorldPartition(HexWorldSettings settings, int seed)
        {
            _settings = settings;
            _owner = new int[settings.Width * settings.Height];
            _sizes = new int[settings.PlotCount];
            _state = unchecked((uint)seed);
        }

        internal HexCoord[][] Build()
        {
            AllocateSizes();
            var id = 0;
            var remaining = _sizes[0];
            foreach (var index in Walk())
            {
                if (remaining == 0)
                {
                    id++;
                    remaining = _sizes[id];
                }

                _owner[index] = id;
                remaining--;
            }

            if (_settings.MinCells != _settings.MaxCells)
            {
                SmoothEdges();
            }

            return Collect();
        }

        private int Next(int limit)
        {
            _state = unchecked(_state + 0x9e3779b9);
            return (int)(HexMapGenerator.Mix(_state) % (uint)limit);
        }

        // 每次划分都为剩余地块保留足够的格子和容量.
        private void AllocateSizes()
        {
            var left = _owner.Length;
            for (var i = 0; i < _sizes.Length; i++)
            {
                var count = _sizes.Length - i;
                // 按余数概率向上取整, 避免把大地块集中到最后几行.
                var mean = left / count;
                if (Next(count) < left % count)
                {
                    mean++;
                }
                var spread = System.Math.Min(mean - _settings.MinCells, _settings.MaxCells - mean);
                var size = mean + Next(spread * 2 + 1) - spread;
                var low = System.Math.Max(_settings.MinCells, left - (long)(count - 1) * _settings.MaxCells);
                var high = System.Math.Min(_settings.MaxCells, left - (count - 1) * _settings.MinCells);
                _sizes[i] = System.Math.Max((int)low, System.Math.Min(size, high));
                left -= _sizes[i];
            }
        }

        // 按平均地块直径分带, 在带内逐列折返. 偶数列时最后两列逐行折返, 保证终点接上下一带.
        private IEnumerable<int> Walk()
        {
            var width = _settings.Width;
            var span = (int)System.Math.Sqrt(_owner.Length / _sizes.Length);
            var offset = Next(width);
            for (var bottom = 0; bottom < _settings.Height; bottom += span)
            {
                var rows = System.Math.Min(span, _settings.Height - bottom);
                var columns = width % 2 == 0 ? width - 2 : width;
                for (var x = 0; x < columns; x++)
                {
                    for (var i = 0; i < rows; i++)
                    {
                        var row = x % 2 == 0 ? i : rows - i - 1;
                        yield return (bottom + row) * width + (x + offset) % width;
                    }
                }

                for (var y = 0; y < rows && columns < width; y++)
                {
                    yield return (bottom + y) * width + (columns + y % 2 + offset) % width;
                    yield return (bottom + y) * width + (columns + 1 - y % 2 + offset) % width;
                }

                offset = (offset + width - 1 - (width % 2 == 0 && rows % 2 == 0 ? 1 : 0)) % width;
            }
        }

        private void SmoothEdges()
        {
            for (var pass = 0; pass < 4; pass++)
            {
                for (var i = 0; i < _owner.Length; i++)
                {
                    var index = Next(_owner.Length);
                    var source = _owner[index];
                    if (_sizes[source] <= _settings.MinCells)
                    {
                        continue;
                    }

                    ReadRing(index);
                    var target = _ring[Next(6)];
                    if (target < 0 || source == target || _sizes[target] >= _settings.MaxCells)
                    {
                        continue;
                    }

                    if (CanTransfer(source, target))
                    {
                        _owner[index] = target;
                        _sizes[source]--;
                        _sizes[target]++;
                    }
                }
            }
        }

        private void ReadRing(int index)
        {
            var width = _settings.Width;
            var cell = HexCoord.FromOffset(index % width, index / width);
            for (var i = 0; i < 6; i++)
            {
                var next = HexMap.Wrap(cell.Neighbor(i), width);
                _ring[i] = next.R < 0 || next.R >= _settings.Height
                    ? -1
                    : _owner[next.R * width + next.Column];
            }
        }

        // 原地块在六邻环上只能占一段, 避免移走桥接格. 优先缩短边界.
        private bool CanTransfer(int source, int target)
        {
            var runs = 0;
            var balance = 0;
            for (var i = 0; i < 6; i++)
            {
                if (_ring[i] == source)
                {
                    balance--;
                    if (_ring[(i + 1) % 6] != source)
                    {
                        runs++;
                    }
                }
                else if (_ring[i] == target)
                {
                    balance++;
                }
            }

            return runs == 1 && (balance >= 0 || balance == -1 && Next(5) == 0);
        }

        private HexCoord[][] Collect()
        {
            var cells = new HexCoord[_sizes.Length][];
            for (var i = 0; i < cells.Length; i++)
            {
                cells[i] = new HexCoord[_sizes[i]];
            }

            for (var i = 0; i < _owner.Length; i++)
            {
                var id = _owner[i];
                _sizes[id]--;
                cells[id][_sizes[id]] = HexCoord.FromOffset(i % _settings.Width, i / _settings.Width);
            }

            return cells;
        }
    }
}
