using System;
using System.Collections.Generic;
using M = System.Math;

namespace Sanmon.Utility.ProceduralGeneration.Map
{
    // 以整块为最小地理单元. 海陆面积按格数累计, 同一地块不混合两类地表.
    internal sealed class WorldGeography
    {
        private readonly HexWorldSettings _settings;
        private readonly int _seed;
        private readonly HexCoord[][] _cells;
        private readonly Region[] _regions;
        private readonly int[] _indices;
        private readonly int _total;

        internal WorldGeography(HexWorldSettings settings, int seed, HexCoord[][] cells)
        {
            _settings = settings;
            _seed = seed;
            _cells = cells;
            _regions = new Region[cells.Length];
            _indices = new int[cells.Length];
            _total = settings.Width * settings.Height;
        }

        internal HexMap Build()
        {
            var owners = new int[_total];
            for (var i = 0; i < _regions.Length; i++)
            {
                _indices[i] = i;
                _regions[i] = Measure(_cells[i]);
                foreach (var cell in _cells[i])
                {
                    owners[cell.R * _settings.Width + cell.Column] = i;
                }
            }

            Connect(owners);
            FormLand();
            ClassifyTerrain();
            SelectLandforms();
            IdentifyLandmasses();
            return CreateMap();
        }

        private double Random(int key)
        {
            var hash = HexMapGenerator.Mix(unchecked((uint)(_seed + key)));
            return hash / 4294967296.0;
        }

        // 经度方向对采样格点取模, 让高度, 雨量和山脉跨接缝连续.
        private double Noise(double x, double y, int frequency, int channel)
        {
            x *= frequency;
            y *= frequency * 0.5;
            var column = (int)x;
            var row = (int)y;
            var u = x - column;
            var v = y - row;
            u = u * u * (3 - 2 * u);
            v = v * v * (3 - 2 * v);
            var left = column % frequency + row * 257 + channel;
            var right = (column + 1) % frequency + row * 257 + channel;
            var a = (1 - u) * Random(left) + u * Random(right);
            var b = (1 - u) * Random(left + 257) + u * Random(right + 257);
            return a * (1 - v) + b * v;
        }

        private Region Measure(HexCoord[] cells)
        {
            double x = 0;
            double y = 0;
            var polar = false;
            var anchor = cells[0].Column;
            foreach (var cell in cells)
            {
                var dx = cell.Column - anchor;
                dx -= (int)M.Round((double)dx / _settings.Width) * _settings.Width;
                x += anchor + dx + (cell.R & 1) * 0.5;
                y += cell.R + 0.5;
                polar |= cell.R == 0 || cell.R == _settings.Height - 1;
            }

            x /= cells.Length * (double)_settings.Width;
            x -= M.Floor(x);
            y /= cells.Length * (double)_settings.Height;
            var region = new Region();
            region.latitude = M.Abs(2 * y - 1);
            region.ice = polar || region.latitude > 0.92 + 0.06 * Noise(x, y, 18, 20000);
            region.height = Elevation(x, y);
            region.ridge = 1 - M.Abs(2 * Noise(x, y, 9, 30000) - 1);
            region.moisture = Noise(x, y, 10, 40000) * 0.7 + Noise(x, y, 23, 50000) * 0.3;
            return region;
        }

        private double Elevation(double x, double y)
        {
            var cores = _settings.ContinentCores;
            var distance = double.MaxValue;
            var longitude = x + (Noise(x, y, 6, 60000) - 0.5) * 0.14;
            var latitude = y + (Noise(x, y, 7, 70000) - 0.5) * 0.25;
            for (var i = 0; i < cores; i++)
            {
                var dx = longitude - Random(11) - (i + Random(i + 31) * 0.3) / cores;
                dx = (dx - M.Round(dx)) * cores * 2.2;
                var dy = (latitude - 0.25 - Random(i + 61) * 0.5) * 2.5;
                distance = M.Min(distance, M.Sqrt(dx * dx + dy * dy));
            }

            return 1 - distance + 0.53 * (Noise(x, y, 12, 80000) - 0.5) + 0.32 * (Noise(x, y, 31, 90000) - 0.5);
        }

        private void Connect(int[] owners)
        {
            var width = _settings.Width;
            for (var i = 0; i < _cells.Length; i++)
            {
                foreach (var cell in _cells[i])
                {
                    // 每条无向边只看一次.
                    for (var direction = 0; direction < 3; direction++)
                    {
                        var next = HexMap.Wrap(cell.Neighbor(direction), width);
                        if (next.R >= _settings.Height)
                        {
                            continue;
                        }

                        var other = owners[next.R * width + next.Column];
                        if (other != i && !_regions[i].neighbors.Contains(other))
                        {
                            _regions[i].neighbors.Add(other);
                            _regions[other].neighbors.Add(i);
                        }
                    }
                }
            }
        }

        private void FormLand()
        {
            Array.Sort(_indices, CompareHeight);
            var target = (int)((long)_total * (100 - _settings.OceanPercent) / 100);
            var islands = (int)((long)target * _settings.IslandPercent / 100);
            var remaining = target - islands;
            foreach (var index in _indices)
            {
                if (remaining <= 0) break;

                if (!_regions[index].ice)
                {
                    _regions[index].land = true;
                    remaining -= _cells[index].Length;
                }
            }

            remaining = GrowIslands(remaining + islands);
            if (remaining <= 0) return;

            // 海面过窄时优先保证海陆比例, 无法独立成岛的面积并回陆地.
            foreach (var index in _indices)
            {
                var region = _regions[index];
                if (!region.land && !region.ice)
                {
                    region.land = true;
                    remaining -= _cells[index].Length;
                    if (remaining <= 0) break;
                }
            }
        }

        // 从外海高点向相邻地块扩展岛屿. 预先划出海峡, 防止扩展时接入大陆.
        private int GrowIslands(int remaining)
        {
            if (remaining <= 0) return remaining;

            var offshore = new bool[_regions.Length];
            foreach (var index in _indices)
            {
                var region = _regions[index];
                offshore[index] = !region.ice && !region.land && !TouchesLand(region);
            }

            var queue = new Queue<int>();
            var island = new List<int>(9);
            foreach (var index in _indices)
            {
                if (remaining <= 0) break;

                if (!offshore[index])
                {
                    continue;
                }

                queue.Clear();
                island.Clear();
                queue.Enqueue(index);
                var count = 1 + (int)(Random(index + 100000) * 9);
                while (queue.Count > 0 && count > 0 && remaining > 0)
                {
                    var current = queue.Dequeue();
                    if (!offshore[current]) continue;

                    offshore[current] = false;
                    island.Add(current);
                    _regions[current].land = true;
                    remaining -= _cells[current].Length;
                    count--;
                    foreach (var next in _regions[current].neighbors)
                    {
                        if (offshore[next])
                        {
                            queue.Enqueue(next);
                        }
                    }
                }

                foreach (var part in island)
                {
                    foreach (var next in _regions[part].neighbors)
                    {
                        offshore[next] = false;
                    }
                }
            }

            return remaining;
        }

        private int CompareHeight(int left, int right)
        {
            var order = _regions[right].height.CompareTo(_regions[left].height);
            return order == 0
                ? left.CompareTo(right)
                : order;
        }

        private bool TouchesLand(Region region)
        {
            foreach (var other in region.neighbors)
            {
                if (_regions[other].land) return true;
            }

            return false;
        }

        // 按实际连通性编号, 跨日界线的陆地仍属于同一片. 以陆地总面积的 5% 区分大陆和岛屿.
        private void IdentifyLandmasses()
        {
            var area = 0;
            foreach (var i in _indices)
            {
                if (_regions[i].land)
                {
                    area += _cells[i].Length;
                }
            }

            var id = 0;
            var group = new List<int>();
            foreach (var i in _indices)
            {
                if (!_regions[i].land || _regions[i].landmassId != 0)
                {
                    continue;
                }

                id++;
                group.Clear();
                var size = Flood(i, id, group);
                foreach (var index in group)
                {
                    _regions[index].landmass = size * 20L >= area
                        ? LandmassType.Continent
                        : LandmassType.Island;
                }
            }
        }

        private int Flood(int start, int id, List<int> group)
        {
            var area = 0;
            _regions[start].landmassId = id;
            group.Add(start);
            for (var i = 0; i < group.Count; i++)
            {
                var index = group[i];
                area += _cells[index].Length;
                foreach (var other in _regions[index].neighbors)
                {
                    var region = _regions[other];
                    if (region.land && region.landmassId == 0)
                    {
                        region.landmassId = id;
                        group.Add(other);
                    }
                }
            }

            return area;
        }

        private HexMap CreateMap()
        {
            var plots = new HexPlot[_regions.Length];
            var owners = new Dictionary<HexCoord, HexPlot>(_total);
            for (var i = 0; i < plots.Length; i++)
            {
                var region = _regions[i];
                var plot = new HexPlot(i + 1, region.terrain, region.landform, _cells[i], region.landmassId, region.landmass);
                plots[i] = plot;
                foreach (var cell in _cells[i])
                {
                    owners.Add(cell, plot);
                }
            }

            return new HexMap(_seed, plots, owners, _settings.Width, _settings.Height);
        }

        private void ClassifyTerrain()
        {
            foreach (var region in _regions)
            {
                if (region.ice || !region.land)
                {
                    region.terrain = TerrainType.Ocean;
                    continue;
                }

                var relief = region.height * 0.42 + region.ridge * 0.58;
                region.terrain = relief > 0.75
                    ? TerrainType.Mountain
                    : relief > 0.58 ? TerrainType.Hills : TerrainType.Plain;
            }
        }

        private void SelectLandforms()
        {
            foreach (var region in _regions)
            {
                if (region.land) region.landform = FindLandform(region, new List<LandformDefinition>());
            }

            foreach (var region in _regions)
            {
                if (!region.land) region.landform = FindLandform(region, GetLandformNeighbors(region));
            }

            for (var pass = 0; pass < 3; pass++)
            {
                foreach (var region in _regions)
                {
                    region.landform = FindLandform(region, GetLandformNeighbors(region));
                }
            }

            foreach (var region in _regions)
            {
                if (region.terrain != TerrainType.Ocean) continue;
                var requiredId = region.ice ? "sea_ice" : TouchesLand(region) ? "shallow_sea" : "deep_sea";
                foreach (var definition in _settings.Landforms)
                {
                    if (definition.Id == requiredId)
                    {
                        region.landform = definition;
                        break;
                    }
                }
            }

        }

        private List<LandformDefinition> GetLandformNeighbors(Region region)
        {
            var result = new List<LandformDefinition>(region.neighbors.Count);
            foreach (var index in region.neighbors)
            {
                if (_regions[index].landform != null) result.Add(_regions[index].landform);
            }

            return result;
        }

        private LandformDefinition FindLandform(Region region, IReadOnlyList<LandformDefinition> neighbors)
        {
            var best = _settings.Landforms[0];
            var bestScore = -1f;
            var heat = 1 - region.latitude - (region.height * 0.42 + region.ridge * 0.58) * 0.24 + (_settings.Temperature - 50) * 0.008;
            var moisture = region.moisture + (_settings.Rainfall - 50) * 0.008;
            moisture += M.Max(0, 0.22 - region.latitude);
            moisture -= M.Max(0, 0.19 - M.Abs(region.latitude - 0.33));
            moisture = M.Max(0, M.Min(1, moisture));
            var latitude = region.ice ? 1 : region.latitude;
            foreach (var definition in _settings.Landforms)
            {
                var score = definition.Score(region.terrain, latitude, moisture, neighbors);
                score *= 0.75f + (float)M.Max(0, M.Min(1, heat));
                if (score > bestScore)
                {
                    best = definition;
                    bestScore = score;
                }
            }

            return best;
        }

        private sealed class Region
        {
            internal readonly List<int> neighbors = new(6);
            internal double latitude;
            internal double height;
            internal double moisture;
            internal double ridge;
            internal bool ice;
            internal bool land;
            internal int landmassId;
            internal LandmassType landmass;
            internal TerrainType terrain;
            internal LandformDefinition landform;
        }
    }
}
