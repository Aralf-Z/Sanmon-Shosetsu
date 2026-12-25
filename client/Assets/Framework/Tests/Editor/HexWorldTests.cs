using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;
using Sanmon.Utility.ProceduralGeneration.Map;

namespace Sanmon.Tests
{
    public sealed class HexWorldTests
    {
        [TestCase(240, 120, 2400, 1, 32)]
        [TestCase(400, 250, 1000, 100, 100)]
        [TestCase(33, 17, 61, 9, 10)]
        [TestCase(32, 19, 608, 1, 1)]
        [TestCase(17, 20, 34, 1, 100)]
        public void CoversCylinderExactly(int width, int height, int count, int min, int max)
        {
            var settings = new HexWorldSettings
            {
                Width = width,
                Height = height,
                PlotCount = count,
                MinCells = min,
                MaxCells = max
            };
            var timer = Stopwatch.StartNew();
            var map = HexMapGenerator.GenerateWorld(238, settings);
            timer.Stop();
            TestContext.WriteLine($"{width} x {height}, {count} plots, {timer.Elapsed.TotalMilliseconds:F2} ms");
            Assert.AreEqual(count, map.Plots.Count);
            Assert.AreEqual(width * height, map.CellCount);
            foreach (var plot in map.Plots)
            {
                Assert.That(plot.Cells.Count, Is.InRange(min, max));
                Assert.AreSame(plot, map.Plots[plot.Id - 1]);
                CheckPlot(map, plot);
            }
        }

        private static void CheckPlot(HexMap map, HexPlot plot)
        {
            var remaining = new HashSet<HexCoord>(plot.Cells);
            var queue = new Queue<HexCoord>();
            queue.Enqueue(plot.Cells[0]);
            remaining.Remove(plot.Cells[0]);
            var coast = false;
            while (queue.Count > 0)
            {
                var cell = queue.Dequeue();
                if (cell.Column < 0 || cell.Column >= map.Width || cell.R < 0 || cell.R >= map.Height ||
                    !map.TryGetPlot(cell, out var owner) || owner != plot)
                {
                    Assert.Fail($"Invalid ownership in plot {plot.Id}");
                }

                if (cell.R == 0 || cell.R == map.Height - 1)
                {
                    Assert.AreEqual("sea_ice", plot.Landform.Id);
                }

                for (var i = 0; i < 6; i++)
                {
                    if (!map.TryGetNeighbor(cell, i, out var next)) continue;

                    if (remaining.Remove(next))
                    {
                        queue.Enqueue(next);
                    }

                    map.TryGetPlot(next, out var other);
                    coast |= other.Terrain != TerrainType.Ocean;
                    if (plot.LandmassId != 0 && other.LandmassId != 0 && other.LandmassId != plot.LandmassId)
                    {
                        Assert.Fail("Adjacent land plots must share their landmass.");
                    }
                }
            }

            Assert.IsEmpty(remaining);
            if (plot.Terrain == TerrainType.Ocean && plot.Landform.Id != "sea_ice")
            {
                Assert.AreEqual(coast, plot.Landform.Id == "shallow_sea", $"Plot {plot.Id}, coast={coast}, landform={plot.Landform.Id}");
            }
        }

        [Test]
        public void EastWestWrapIsReversibleAndPolesAreClosed()
        {
            var map = HexMapGenerator.GenerateWorld(238, new HexWorldSettings());
            for (var row = 0; row < map.Height; row++)
            {
                var cell = HexCoord.FromOffset(0, row);
                Assert.IsTrue(map.TryGetNeighbor(cell, 3, out var west));
                Assert.AreEqual(map.Width - 1, west.Column);
                Assert.IsTrue(map.TryGetPlot(cell, out var plot));
                Assert.IsTrue(map.TryGetPlot(HexCoord.FromOffset(-2 * map.Width, row), out var wrapped));
                Assert.AreSame(plot, wrapped);
                for (var direction = 0; direction < 6; direction++)
                {
                    var valid = map.TryGetNeighbor(cell, direction, out var next);
                    Assert.AreEqual(cell.Neighbor(direction).R >= 0 && cell.Neighbor(direction).R < map.Height, valid);
                    if (!valid) continue;

                    Assert.IsTrue(map.TryGetNeighbor(next, (direction + 3) % 6, out var back));
                    Assert.AreEqual(cell, back);
                }
            }

            Assert.IsFalse(map.TryGetPlot(new HexCoord(0, -1), out _));
            Assert.IsFalse(map.TryGetPlot(new HexCoord(0, map.Height), out _));
        }

        [Test]
        public void ExampleHasContinentsIslandsAndClimateZones()
        {
            var map = HexMapGenerator.GenerateWorld(238, new HexWorldSettings());
            var continents = map.Plots.Where(p => p.Landmass == LandmassType.Continent).Select(p => p.LandmassId).Distinct();
            Assert.GreaterOrEqual(continents.Count(), 2);
            Assert.IsTrue(map.Plots.Any(p => p.Landmass == LandmassType.Island));
            var forms = map.Plots.Select(p => p.Landform.Id).Distinct();
            Assert.GreaterOrEqual(forms.Count(), 5);
            Assert.IsTrue(forms.Contains("shallow_sea"));
            Assert.IsTrue(forms.Contains("deep_sea"));
            var ocean = map.Plots.Where(p => p.Terrain == TerrainType.Ocean).Sum(p => p.Cells.Count);
            Assert.That(100.0 * ocean / map.CellCount, Is.InRange(63.8, 64.2));
        }

        [Test]
        public void ReplayAndIndependentClimateControls()
        {
            var settings = new HexWorldSettings();
            var first = HexMapGenerator.GenerateWorld(int.MinValue, settings);
            var second = HexMapGenerator.GenerateWorld(int.MinValue, settings);
            var other = HexMapGenerator.GenerateWorld(0, settings);
            Assert.IsFalse(first.Plots.Select(p => p.Landform.Id).SequenceEqual(other.Plots.Select(p => p.Landform.Id)));
            settings.Rainfall = 0;
            var dry = HexMapGenerator.GenerateWorld(int.MinValue, settings);
            for (var i = 0; i < first.Plots.Count; i++)
            {
                var a = first.Plots[i];
                var b = second.Plots[i];
                CollectionAssert.AreEqual(a.Cells, b.Cells);
                Assert.AreEqual(a.Terrain, b.Terrain);
                Assert.AreEqual(a.Landform.Id, b.Landform.Id);
                Assert.AreEqual(a.LandmassId, b.LandmassId);
                Assert.AreEqual(a.LandmassId, dry.Plots[i].LandmassId);
            }

            var firstDesert = first.Plots.Count(p => p.Landform.Id == "desert");
            var dryDesert = dry.Plots.Count(p => p.Landform.Id == "desert");
            TestContext.WriteLine($"Desert first={firstDesert}, dry={dryDesert}");
            Assert.Greater(dryDesert, firstDesert);
        }

        [TestCase(20, 40)]
        [TestCase(90, 0)]
        public void OceanTargetTakesPriorityOverIslandBudget(int ocean, int islands)
        {
            var settings = new HexWorldSettings { OceanPercent = ocean, IslandPercent = islands };
            var map = HexMapGenerator.GenerateWorld(238, settings);
            var actual = map.Plots.Where(p => p.Terrain == TerrainType.Ocean).Sum(p => p.Cells.Count);
            var expected = map.CellCount * ocean / 100;
            Assert.AreEqual(expected, actual, settings.MaxCells);
        }

        [Test]
        public void InvalidClimateIsRejected()
        {
            Assert.Throws<ArgumentException>(() => HexMapGenerator.GenerateWorld(238, new HexWorldSettings { Rainfall = 101 }));
            Assert.Throws<ArgumentException>(() => HexMapGenerator.GenerateWorld(238, new HexWorldSettings { Temperature = -1 }));
            Assert.Throws<ArgumentException>(() => HexMapGenerator.GenerateWorld(238, new HexWorldSettings { ContinentCores = 0 }));
        }

        [Test]
        public void CustomLandformDefinitionsDriveGeneration()
        {
            var settings = new HexWorldSettings { Width = 40, Height = 20, PlotCount = 80, MinCells = 10, MaxCells = 10 };
            settings.Landforms.Clear();
            var custom = LandformDefinition.Create("bog", "Bog", 0x223344);
            custom.MaxLatitude = 1;
            custom.MaxMoisture = 1;
            foreach (var terrain in TerrainCatalog.Items)
            {
                custom.TerrainFactors.Add(new TerrainFactor(terrain.Type, 1));
            }

            settings.Landforms.Add(custom);
            var map = HexMapGenerator.GenerateWorld(238, settings);
            Assert.IsTrue(map.Plots.All(plot => plot.Landform.Id == "bog"));
            Assert.AreEqual(0x223344u, map.Plots[0].Landform.Color);
        }

        [Test]
        public void LandformFactorsMustBeNormalized()
        {
            var settings = new HexWorldSettings();
            settings.Landforms[0].LatitudeFactor = 1.1f;
            Assert.Throws<ArgumentException>(() => HexMapGenerator.GenerateWorld(238, settings));
        }

        [TestCase(200, 100, 10, 1, 100)]
        [TestCase(200, 100, 1000, 21, 100)]
        [TestCase(200, 100, 1000, 1, 101)]
        [TestCase(5, 5, 4, 7, 7)]
        [TestCase(int.MaxValue, 100, 1000, 1, 100)]
        public void RejectsImpossibleDimensions(int width, int height, int count, int min, int max)
        {
            var settings = new HexWorldSettings { Width = width, Height = height, PlotCount = count, MinCells = min, MaxCells = max };
            Assert.Throws<ArgumentException>(() => HexMapGenerator.GenerateWorld(238, settings));
        }
    }
}
