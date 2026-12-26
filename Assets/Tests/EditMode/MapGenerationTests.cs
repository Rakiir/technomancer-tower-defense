using System;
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
            CollectionAssert.IsSupersetOf(patterns, RoadShapes.Names, "Every road shape should be produced");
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
                if (map.ExitIsInterior) Assert.IsTrue(map.Field.Contains(road.End));
                else Assert.IsFalse(map.Field.Contains(road.End));
                Assert.Less(map.EntranceDistance, map.ExitDistance);
            }
        }

        [Test]
        public void EveryTurnOnAPatternMapUsesTheSameAllowedAngle()
        {
            var cfg = Cfg;
            Assert.AreEqual(8, cfg.map.minTurns);
            Assert.AreEqual(16, cfg.map.maxTurns);
            var gen = new MapGenerator(cfg.map);
            var angles = new HashSet<int>();
            var counts = new HashSet<int>();
            for (int seed = 1; seed <= 500; seed++)
            {
                var map = gen.Generate(seed);
                if (map.IsShape) continue;
                Assert.That(map.TurnCount, Is.InRange(8, 16), "seed " + seed);
                counts.Add(map.TurnCount);
                // Measure the turns on the road that enemies follow, not only on the stored corners.
                var road = map.Road;
                int turns = 0;
                for (int i = 1; i < road.PointCount - 1; i++)
                {
                    float turn = Math.Abs(MathUtil.DeltaAngle(
                        (road.Point(i) - road.Point(i - 1)).AngleDegrees, (road.Point(i + 1) - road.Point(i)).AngleDegrees));
                    if (turn < 1f) continue;
                    Assert.AreEqual(map.TurnAngle, turn, 0.5f, "seed " + seed);
                    turns++;
                }
                Assert.AreEqual(map.TurnCount, turns, "seed " + seed);
                angles.Add(map.TurnAngle);
            }
            CollectionAssert.AreEquivalent(new[] { 30, 60, 75, 90 }, angles);
            Assert.AreEqual(9, counts.Count, "every turn count from 8 to 16 should occur");
        }

        [Test]
        public void MostMapsHaveALongRoadAndAStandoutTowerSpot()
        {
            var settings = Cfg.map;
            var gen = new MapGenerator(settings);
            int good = 0, sharp = 0, crossing = 0;
            for (int seed = 1; seed <= 300; seed++)
            {
                var map = gen.Generate(seed);
                if (map.OnFieldLength >= settings.goodRoadLength && map.BestSpotCoverage >= settings.goodSpotCoverage) good++;
                if (map.TurnAngle >= 75) sharp++;
                if (map.CrossingCount > 0) crossing++;
            }
            Assert.Greater(good, 200);
            Assert.Less(good, 300, "some plain maps are kept for variety");
            Assert.Greater(sharp, 130);
            Assert.Greater(crossing, 120);
        }

        [Test]
        public void BestSpotCoverageMeasuresTheRoadInRange()
        {
            var settings = Cfg.map;
            var map = new MapGenerator(settings).BuildCandidate(0, 90, new Rng(1), 1, 0, useCanonical: true);
            float near = MapValidator.ComputeBestSpotCoverage(map, settings, 1f);
            float far = MapValidator.ComputeBestSpotCoverage(map, settings, 2.7f);
            Assert.Greater(near, 0f);
            Assert.Greater(far, near);
            Assert.AreEqual(map.OnFieldLength, MapValidator.ComputeBestSpotCoverage(map, settings, 50f), 0.2f);
        }

        [TestCase(4, 8)]
        [TestCase(10, 12)]
        [TestCase(14, 20)]
        public void TurnRangeIsConfigurable(int min, int max)
        {
            var settings = Cfg.map;
            settings.minTurns = min;
            settings.maxTurns = max;
            var gen = new MapGenerator(settings);
            for (int seed = 1; seed <= 60; seed++)
            {
                var map = gen.Generate(seed);
                Assert.IsFalse(map.UsedFallback, "seed " + seed);
                if (!map.IsShape) Assert.That(map.TurnCount, Is.InRange(min, max), "seed " + seed);
            }
        }

        [Test]
        public void ShapesAreAMinorityAndValid()
        {
            var settings = Cfg.map;
            var gen = new MapGenerator(settings);
            int shapes = 0;
            for (int seed = 1; seed <= 400; seed++) if (gen.Generate(seed).IsShape) shapes++;
            Assert.That(shapes, Is.InRange(70, 150));
            for (int shape = 0; shape < RoadShapes.Names.Length; shape++)
            {
                int valid = 0;
                for (int i = 0; i < 60; i++)
                {
                    var map = gen.BuildCandidate(shape, 0, Rng.Derive(i, 7), i, 0);
                    if (map == null || !MapValidator.Validate(map, settings).IsValid) continue;
                    valid++;
                    Assert.AreEqual(RoadShapes.Names[shape], map.PatternName);
                    if (map.PatternName == "Loops") Assert.That(map.CrossingCount, Is.InRange(4, 5));
                }
                Assert.Greater(valid, 3, RoadShapes.Names[shape]);
            }
        }

        [TestCase("Arch")]
        [TestCase("Heart")]
        public void MirroredShapesAreSymmetrical(string name)
        {
            var settings = Cfg.map;
            var gen = new MapGenerator(settings);
            for (int i = 0; i < 40; i++)
            {
                var map = gen.BuildCandidate(Array.IndexOf(RoadShapes.Names, name), 0, Rng.Derive(i, 7), i, 0);
                var pts = map.Waypoints;
                for (int k = 0; k < pts.Count; k++)
                {
                    Vec2 other = pts[pts.Count - 1 - k];
                    Assert.AreEqual(settings.fieldWidth, pts[k].x + other.x, 1e-3f);
                    Assert.AreEqual(pts[k].y, other.y, 1e-3f);
                }
            }
        }

        [Test]
        public void ShapeRoadsThatDoubleBackAreRejected()
        {
            var back = new List<Vec2> { new Vec2(0f, 0f), new Vec2(8f, 0f), new Vec2(0f, 1.5f) };
            Assert.IsFalse(RoadShaper.ShapeSectionsClear(back, Cfg.map));
        }

        [Test]
        public void ThirtyDegreeRoadsDoNotCrossThemselves()
        {
            var gen = new MapGenerator(Cfg.map);
            int found = 0;
            for (int seed = 1; seed <= 400; seed++)
            {
                var map = gen.Generate(seed);
                if (map.TurnAngle != 30) continue;
                found++;
                Assert.AreEqual(0, map.CrossingCount, "seed " + seed);
            }
            Assert.Greater(found, 5);
        }

        [Test]
        public void ShapeRoadsThatRunTooCloseAreRejected()
        {
            var settings = Cfg.map;
            var apart = new List<Vec2> { new Vec2(0f, 0f), new Vec2(8f, 0f), new Vec2(8f, 2f), new Vec2(0f, 2f) };
            Assert.IsTrue(RoadShaper.ShapeSectionsClear(apart, settings));
            var close = new List<Vec2> { new Vec2(0f, 0f), new Vec2(8f, 0f), new Vec2(8f, 2f), new Vec2(0f, 0.6f) };
            Assert.IsFalse(RoadShaper.ShapeSectionsClear(close, settings));
        }

        [Test]
        public void EnemiesGoStraightOnWhereTheRoadCrossesItself()
        {
            var gen = new MapGenerator(Cfg.map);
            int crossings = 0;
            for (int seed = 1; seed <= 200; seed++)
            {
                var map = gen.Generate(seed);
                foreach (float at in map.Underpasses)
                {
                    crossings++;
                    int hint = 0;
                    Vec2 p = map.Road.Sample(at, ref hint, out var before);
                    // Another section really passes here (or two, where a shape has three lines through one point)...
                    int sections = 0;
                    for (int i = 0; i < map.Waypoints.Count - 1; i++)
                        if (MathUtil.DistancePointSegment(p, map.Waypoints[i], map.Waypoints[i + 1]) < 0.01f) sections++;
                    Assert.That(sections, map.IsShape ? Is.InRange(2, 3) : Is.EqualTo(2), "seed " + seed);
                    // ...and an enemy keeps its direction through it.
                    map.Road.Sample(at + 0.4f, ref hint, out var after);
                    // Curved shapes may bend a little along the way.
                    Assert.AreEqual(1f, Vec2.Dot(before, after), map.IsShape ? 0.03f : 1e-4f, "seed " + seed);
                }
            }
            Assert.Greater(crossings, 20);
        }

        [Test]
        public void OutlineOfTheLowerSectionIsInterruptedAtACrossing()
        {
            // Runs down, loops round and crosses its own first leg at (0, 0).
            var pts = new List<Vec2> { new Vec2(0f, 5f), new Vec2(0f, -3f), new Vec2(4f, -3f), new Vec2(4f, 0f), new Vec2(-5f, 0f) };
            CollectionAssert.AreEqual(new[] { 5f }, RoadOutline.Underpasses(pts));
            var pieces = RoadOutline.Pieces(pts, 0.5f);
            Assert.AreEqual(2, pieces.Count);
            Assert.AreEqual(0.5f, pieces[0][pieces[0].Count - 1].y, 1e-4f);
            Assert.AreEqual(-0.5f, pieces[1][0].y, 1e-4f);
            Assert.AreEqual(3, RoadOutline.Pieces(pts, 0.5f, merge: true).Count);
        }

        [Test]
        public void ValidatorRejectsMixedAndForbiddenTurnAngles()
        {
            var cfg = Cfg;
            var map = PatternMap(cfg);
            map.TurnAngle = 50;
            StringAssert.Contains("Turn angle not allowed", MapValidator.Validate(map, cfg.map).ToString());
            // An allowed angle, but not the one the corners have.
            map = PatternMap(cfg);
            map.TurnAngle = map.TurnAngle == 45 ? 60 : 45;
            StringAssert.Contains("Turn differs from the map angle", MapValidator.Validate(map, cfg.map).ToString());
        }

        private static MapData PatternMap(GameConfig cfg)
        {
            var gen = new MapGenerator(cfg.map);
            for (int seed = 1; ; seed++)
            {
                var map = gen.Generate(seed);
                if (!map.IsShape) return map;
            }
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
            var candidate = new MapGenerator(settings).Generate(3);
            settings.minBuildableFraction = 0.95f;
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
                    // A step round a corner cuts it; the sharpest corners turn by about 145 degrees.
                    Assert.Greater(moved, step * 0.29f, "stall at seed " + seed);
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
            var map = gen.BuildCandidate(0, 90, new Rng(1), src.Seed, 0, useCanonical: true);
            var road = new RoadPath(pts);
            typeof(MapData).GetProperty("Road").SetValue(map, road);
            typeof(MapData).GetProperty("RoadIndex").SetValue(map, new RoadSpatialIndex(road, map.Field));
            return map;
        }
    }
}
