using System;
using System.Collections.Generic;
using System.Diagnostics;
using NUnit.Framework;
using Sanmon.Utility.ProceduralGeneration.Map;

namespace Sanmon.Tests
{
    public class HexMapTests
    {
        [Test]
        public void SampleStartsWithSevenGrasslandCells()
        {
            var map = HexMapGenerator.Generate(238);
            var first = map.Plots[0];
            Assert.AreEqual(1000, map.Plots.Count);
            Assert.AreEqual(TerrainType.Plain, first.Terrain);
            Assert.AreEqual("Grassland", first.Landform.Id);
            Assert.AreEqual(7, first.Cells.Count);
            for (var i = 0; i < 6; i++)
            {
                Assert.IsTrue(map.TryGetPlot(new HexCoord(0, 0).Neighbor(i), out var plot));
                Assert.AreSame(first, plot);
            }

            Assert.IsFalse(map.TryGetPlot(new HexCoord(100000, 0), out _));
        }

        [Test]
        public void SeedReplaysGeometryAndAttributes()
        {
            var map = HexMapGenerator.Generate(-238);
            var other = HexMapGenerator.Generate(238);
            var replay = HexMapGenerator.Generate(-238);
            Assert.AreNotEqual(other.CellCount, map.CellCount);
            Assert.AreEqual(map.CellCount, replay.CellCount);
            for (var i = 0; i < map.Plots.Count; i++)
            {
                var plot = map.Plots[i];
                var copy = replay.Plots[i];
                Assert.AreEqual(plot.Terrain, copy.Terrain);
                Assert.AreEqual(plot.Landform.Id, copy.Landform.Id);
                CollectionAssert.AreEqual(plot.Cells, copy.Cells);
            }
        }

        [TestCase(0, 1, 1)]
        [TestCase(238, 1, 50)]
        [TestCase(int.MinValue, 1, 50)]
        [TestCase(int.MaxValue, 50, 50)]
        [TestCase(-1, 7, 13)]
        public void ThousandPlotsStayConnectedAndDisjoint(int seed, int min, int max)
        {
            var timer = Stopwatch.StartNew();
            var map = HexMapGenerator.Generate(seed, 1000, min, max);
            timer.Stop();
            TestContext.WriteLine($"Seed {seed}, {map.CellCount} cells, {timer.Elapsed.TotalMilliseconds:F2} ms");
            Assert.AreEqual(1000, map.Plots.Count);
            var all = new HashSet<HexCoord>();
            for (var i = 0; i < map.Plots.Count; i++)
            {
                var plot = map.Plots[i];
                Assert.AreEqual(i + 1, plot.Id);
                Assert.That(plot.Cells.Count, Is.InRange(min, max));
                CheckConnected(new HashSet<HexCoord>(plot.Cells), plot.Cells[0]);
                foreach (var cell in plot.Cells)
                {
                    if (!all.Add(cell) || !map.TryGetPlot(cell, out var owner) || owner != plot)
                    {
                        Assert.Fail($"Invalid ownership in plot {plot.Id}");
                    }
                }
            }

            Assert.AreEqual(all.Count, map.CellCount);
            CheckConnected(all, default);
        }

        [TestCase(0, 1, 50)]
        [TestCase(1, 0, 50)]
        [TestCase(1, 1, 101)]
        [TestCase(1, 8, 7)]
        public void RejectsInvalidBounds(int count, int min, int max)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => HexMapGenerator.Generate(1, count, min, max));
        }

        private static void CheckConnected(HashSet<HexCoord> remaining, HexCoord start)
        {
            var queue = new Queue<HexCoord>();
            Assert.IsTrue(remaining.Remove(start));
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                var cell = queue.Dequeue();
                for (var i = 0; i < 6; i++)
                {
                    var next = cell.Neighbor(i);
                    if (remaining.Remove(next))
                    {
                        queue.Enqueue(next);
                    }
                }
            }

            Assert.AreEqual(0, remaining.Count);
        }
    }
}
