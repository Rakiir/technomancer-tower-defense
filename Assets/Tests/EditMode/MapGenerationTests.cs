using System.Collections.Generic;
using NUnit.Framework;
using Technomancer.Core;

namespace Technomancer.Tests
{
    public class MapGenerationTests
    {
        private static GameConfig Cfg => DefaultGameConfig.Create();

        [Test]
        public void ThousandsOfSeedsProduceValidMaps()
        {
            var cfg = Cfg;
            var gen = new MapGenerator(cfg.map);
            var patterns = new HashSet<string>();
            int fallbacks = 0;
            for (int seed = 1; seed <= 1000; seed++)
            {
                var map = gen.Generate(seed);
                var result = MapValidator.Validate(map, cfg.map);
                Assert.IsTrue(result.IsValid, "seed " + seed + ": " + result);
                patterns.Add(map.PatternName);
                if (map.UsedFallback) fallbacks++;
            }
            Assert.AreEqual(0, fallbacks, "Fallback layout should never be needed for normal seeds");
            CollectionAssert.IsSupersetOf(patterns, RoadPatterns.Names, "Every road pattern should be produced");
        }

        [Test]
        public void GenerationIsDeterministicPerSeed()
        {
            var gen = new MapGenerator(Cfg.map);
            for (int seed = 100; seed < 130; seed++)
            {
                var a = gen.Generate(seed);
                var b = gen.Generate(seed);
                Assert.AreEqual(a.PatternName, b.PatternName);
                Assert.AreEqual(a.Road.PointCount, b.Road.PointCount);
                Assert.AreEqual(a.Road.Length, b.Road.Length, 1e-4f);
                for (int i = 0; i < a.Road.PointCount; i += 17)
                    Assert.AreEqual(a.Road.Point(i), b.Road.Point(i));
            }
        }

        [Test]
        public void DifferentSeedsProduceDifferentMaps()
        {
            var gen = new MapGenerator(Cfg.map);
            var lengths = new HashSet<int>();
            for (int seed = 1; seed <= 40; seed++) lengths.Add((int)(gen.Generate(seed).Road.Length * 100));
            Assert.Greater(lengths.Count, 35);
        }

        [Test]
        public void RoadIsContinuousWithSingleEntranceAndExit()
        {
            var cfg = Cfg;
            var gen = new MapGenerator(cfg.map);
            for (int seed = 1; seed <= 300; seed++)
            {
                var map = gen.Generate(seed);
                var road = map.Road;
                Assert.IsFalse(map.Field.Contains(road.Start), "entrance must start off-screen");
                for (int i = 1; i < road.PointCount; i++)
                    Assert.LessOrEqual(Vec2.Distance(road.Point(i - 1), road.Point(i)), MapGenerator.SampleSpacing * 1.6f);
                Assert.IsFalse(MapValidator.HasSelfIntersection(road), "seed " + seed);
                if (map.ExitIsInterior) Assert.IsTrue(map.Field.Contains(road.End));
                else Assert.IsFalse(map.Field.Contains(road.End));
                Assert.Less(map.EntranceDistance, map.ExitDistance);
            }
        }

        [Test]
        public void ValidatorRejectsSelfIntersectingRoad()
        {
            var cfg = Cfg;
            var gen = new MapGenerator(cfg.map);
            var map = gen.Generate(5);
            // Build a deliberately crossing road: an X shape.
            var pts = RoadPath.Resample(new List<Vec2>
            {
                new Vec2(-1f, 2f), new Vec2(9f, 12f), new Vec2(9f, 2f), new Vec2(1f, 12f), new Vec2(1f, 16f),
            }, MapGenerator.SampleSpacing);
            var bad = new RoadPath(pts);
            Assert.IsTrue(MapValidator.HasSelfIntersection(bad));
        }

        [Test]
        public void ValidatorRejectsDisconnectedRoad()
        {
            var cfg = Cfg;
            var gen = new MapGenerator(cfg.map);
            var good = gen.Generate(11);
            var pts = new List<Vec2>(good.Road.Points);
            // Introduce a gap.
            for (int i = pts.Count / 2; i < pts.Count; i++) pts[i] = pts[i] + new Vec2(0.6f, 0f);
            var broken = CloneWithRoad(good, cfg, pts);
            var result = MapValidator.Validate(broken, cfg.map);
            Assert.IsFalse(result.IsValid);
            StringAssert.Contains("Discontinuity", result.ToString());
        }

        [Test]
        public void ValidatorRejectsInsufficientBuildableSpace()
        {
            var cfg = Cfg;
            var settings = cfg.map;
            settings.minBuildableFraction = 0.95f;
            var gen = new MapGenerator(settings);
            var candidate = gen.BuildCandidate(0, new Rng(3), 3, 0);
            var result = MapValidator.Validate(candidate, settings);
            Assert.IsFalse(result.IsValid);
            StringAssert.Contains("buildable", result.ToString());
        }

        [Test]
        public void EnemyTraversalCoversWholeRoadSmoothly()
        {
            var cfg = Cfg;
            var gen = new MapGenerator(cfg.map);
            for (int seed = 1; seed <= 50; seed++)
            {
                var map = gen.Generate(seed);
                var road = map.Road;
                int hint = 0;
                Vec2 prev = road.Sample(0f, ref hint, out _);
                float step = 0.05f; // ~2.5 units/s at 50 Hz
                for (float d = step; d <= road.Length; d += step)
                {
                    Vec2 p = road.Sample(d, ref hint, out var dir);
                    float moved = Vec2.Distance(prev, p);
                    Assert.LessOrEqual(moved, step + 1e-3f, "teleport at seed " + seed);
                    Assert.Greater(moved, step * 0.5f, "stall at seed " + seed);
                    Assert.AreEqual(1f, dir.Magnitude, 1e-3f);
                    prev = p;
                }
                Assert.AreEqual(road.End, road.Sample(road.Length + 1f));
            }
        }

        [Test]
        public void PlacementRulesRespectRoadTowersAndBounds()
        {
            var cfg = Cfg;
            var session = new GameSession(cfg, 42);
            var map = session.Map;
            // On the road.
            Vec2 onRoad = map.Road.Sample(map.EntranceDistance + 5f);
            Assert.AreNotEqual(PlacementResult.Valid, session.CheckPlacement(onRoad));
            // Outside the field.
            Assert.AreEqual(PlacementResult.OutOfBounds, session.CheckPlacement(new Vec2(-1f, 5f)));
            Assert.AreEqual(PlacementResult.OutOfBounds, session.CheckPlacement(new Vec2(0.1f, 5f)));
            // Find a valid spot, build, and verify overlap rejection.
            Vec2 spot = FindBuildable(session);
            Assert.AreEqual(PlacementResult.Valid, session.CheckPlacement(spot));
            Assert.AreEqual(BuildResult.Success, session.TryBuildTower(TowerType.MachineGun, spot, out _));
            int overlapChecks = 0;
            for (int a = 0; a < 12; a++)
            {
                Vec2 near = spot + Vec2.FromAngleDegrees(a * 30f) * 0.4f;
                if (!session.Placement.IsTerrainBuildable(near)) continue;
                Assert.AreEqual(PlacementResult.OverlapsTower, session.CheckPlacement(near));
                overlapChecks++;
            }
            Assert.Greater(overlapChecks, 0);
            // Boundary: every accepted position respects the road clearance, every rejected-by-road one violates it.
            float minDist = session.Placement.MinRoadDistance;
            var rng = new Rng(1);
            for (int i = 0; i < 2000; i++)
            {
                var p = new Vec2(rng.Range(0f, map.Field.Width), rng.Range(0f, map.Field.Height));
                var r = session.Placement.CheckTerrain(p);
                float brute = map.Road.DistanceToCenterLine(p);
                if (r == PlacementResult.Valid) Assert.GreaterOrEqual(brute, minDist - 1e-4f);
                if (brute < minDist - 1e-3f) Assert.AreNotEqual(PlacementResult.Valid, r);
            }
        }

        [Test]
        public void SpatialIndexMatchesBruteForceDistance()
        {
            var cfg = Cfg;
            var map = new MapGenerator(cfg.map).Generate(77);
            var rng = new Rng(9);
            for (int i = 0; i < 500; i++)
            {
                var p = new Vec2(rng.Range(0f, 10f), rng.Range(0f, 15f));
                float brute = map.Road.DistanceToCenterLine(p);
                float fast = map.RoadIndex.DistanceToRoad(p, 3f);
                if (brute < 3f) Assert.AreEqual(brute, fast, 1e-4f);
                else Assert.AreEqual(3f, fast, 1e-4f);
            }
        }

        public static Vec2 FindBuildable(GameSession session, float maxRoadDistance = 2.2f)
        {
            var map = session.Map;
            for (float d = map.EntranceDistance + 2f; d < map.ExitDistance; d += 0.5f)
            {
                Vec2 c = map.Road.Sample(d);
                for (int a = 0; a < 16; a++)
                {
                    Vec2 p = c + Vec2.FromAngleDegrees(a * 22.5f) * (session.Placement.MinRoadDistance + 0.15f);
                    if (session.CheckPlacement(p) == PlacementResult.Valid && map.RoadIndex.DistanceToRoad(p, 5f) <= maxRoadDistance) return p;
                }
            }
            Assert.Fail("no buildable spot found");
            return Vec2.Zero;
        }

        private static MapData CloneWithRoad(MapData src, GameConfig cfg, List<Vec2> pts)
        {
            var gen = new MapGenerator(cfg.map);
            var map = gen.BuildCandidate(0, new Rng(1), src.Seed, 0, useCanonical: true);
            var road = new RoadPath(pts);
            typeof(MapData).GetProperty("Road").SetValue(map, road);
            typeof(MapData).GetProperty("RoadIndex").SetValue(map, new RoadSpatialIndex(road, map.Field));
            return map;
        }
    }
}
