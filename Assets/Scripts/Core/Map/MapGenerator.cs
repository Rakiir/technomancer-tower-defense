using System;
using System.Collections.Generic;

namespace Technomancer.Core
{
    /// <summary>
    /// Hybrid procedural battlefield generator.
    ///  1. Select a predefined road pattern.
    ///  2. Randomise its orientation and proportions.
    ///  3. Apply controlled procedural modifications (waypoint jitter, corner smoothing).
    ///  4. Validate road continuity.
    ///  5. Validate buildable space.
    ///  6. Assign entrance and exit.
    ///  7. Finalise the map.
    /// Generation is deterministic for a given seed.
    /// </summary>
    public sealed class MapGenerator
    {
        public const float SampleSpacing = 0.1f;
        public const float OffscreenDistance = 0.9f;

        private readonly MapSettings _settings;

        public MapGenerator(MapSettings settings)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }

        public Rect2 Field => new Rect2(0f, 0f, _settings.fieldWidth, _settings.fieldHeight);

        public MapData Generate(int seed)
        {
            var seedRng = new Rng(seed);
            int firstPattern = seedRng.Range(0, RoadPatterns.Names.Length);
            MapValidationResult lastResult = null;

            for (int attempt = 0; attempt < _settings.maxGenerationAttempts; attempt++)
            {
                // Stay on the seed's pattern for most attempts so every pattern stays common.
                int pattern = (firstPattern + attempt / 10) % RoadPatterns.Names.Length;
                var rng = Rng.Derive(seed, attempt + 1);
                var candidate = BuildCandidate(pattern, rng, seed, attempt);
                if (candidate == null) continue;
                lastResult = MapValidator.Validate(candidate, _settings);
                if (lastResult.IsValid) return candidate;
            }

            // Guaranteed-valid layout so a run can always start. Still validated.
            var fallback = BuildCandidate(0, new Rng(1234), seed, -1, useCanonical: true);
            var fallbackResult = MapValidator.Validate(fallback, _settings);
            if (!fallbackResult.IsValid)
                throw new InvalidOperationException("Fallback map failed validation: " + fallbackResult);
            fallback.UsedFallback = true;
            return fallback;
        }

        /// <summary>Builds a single candidate (not yet validated). Public for tests and tools.</summary>
        public MapData BuildCandidate(int patternIndex, Rng rng, int seed, int attempt, bool useCanonical = false)
        {
            PatternResult pattern = useCanonical ? CanonicalSerpentine() : RoadPatterns.Create(patternIndex, rng);
            List<Vec2> unit = new List<Vec2>(pattern.waypoints);

            // --- Step 2: orientation and proportions.
            if (!useCanonical)
            {
                bool mirrorX = rng.Chance(0.5f);
                bool mirrorY = rng.Chance(0.5f);
                bool transpose = pattern.allowTranspose && rng.Chance(0.25f);
                float sx = rng.Range(0.9f, 1f), sy = rng.Range(0.9f, 1f);
                for (int i = 0; i < unit.Count; i++)
                {
                    Vec2 u = unit[i];
                    if (transpose) u = new Vec2(u.y, u.x);
                    if (mirrorX) u.x = 1f - u.x;
                    if (mirrorY) u.y = 1f - u.y;
                    if (IsInside01(u)) u = new Vec2(0.5f + (u.x - 0.5f) * sx, 0.5f + (u.y - 0.5f) * sy);
                    unit[i] = u;
                }

                // --- Step 3: controlled procedural modification (jitter interior waypoints).
                float j = _settings.waypointJitter;
                for (int i = 1; i < unit.Count - 1; i++)
                {
                    Vec2 u = unit[i];
                    if (!IsInside01(u)) continue;
                    u.x = MathUtil.Clamp(u.x + rng.Range(-j, j), 0f, 1f);
                    u.y = MathUtil.Clamp(u.y + rng.Range(-j, j), 0f, 1f);
                    unit[i] = u;
                }
            }

            // Map unit coordinates to world coordinates.
            Rect2 field = Field;
            Rect2 inner = field.Inset(_settings.edgeMargin);
            var world = new List<Vec2>(unit.Count);
            for (int i = 0; i < unit.Count; i++) world.Add(ToWorld(unit[i], field, inner));
            RemoveDuplicates(world);
            if (world.Count < 2) return null;

            List<Vec2> smooth = pattern.cornerStyle == CornerStyle.Spline
                ? CatmullRom(world, 14)
                : Fillet(world, _settings.cornerRadius);
            List<Vec2> dense = RoadPath.Resample(smooth, SampleSpacing);
            if (dense.Count < 4) return null;

            var road = new RoadPath(dense);
            var map = new MapData
            {
                Seed = seed,
                Attempt = attempt,
                PatternName = pattern.name,
                Field = field,
                Road = road,
                RoadWidth = _settings.roadWidth,
                Waypoints = world,
                ExitIsInterior = pattern.exitIsInterior,
                TurnCount = CountTurns(world, 25f),
            };
            map.RoadIndex = new RoadSpatialIndex(road, field, 1f);

            // --- Step 6: entrance and exit (where the road crosses the field border).
            AssignPortals(map);
            return map;
        }

        private static bool IsInside01(Vec2 u) => u.x >= 0f && u.x <= 1f && u.y >= 0f && u.y <= 1f;

        private static Vec2 ToWorld(Vec2 u, Rect2 field, Rect2 inner)
        {
            float x = u.x < 0f ? field.xMin - OffscreenDistance
                : u.x > 1f ? field.xMax + OffscreenDistance
                : inner.xMin + u.x * inner.Width;
            float y = u.y < 0f ? field.yMin - OffscreenDistance
                : u.y > 1f ? field.yMax + OffscreenDistance
                : inner.yMin + u.y * inner.Height;
            return new Vec2(x, y);
        }

        private static void RemoveDuplicates(List<Vec2> pts)
        {
            for (int i = pts.Count - 1; i > 0; i--)
                if (Vec2.Distance(pts[i], pts[i - 1]) < 0.05f) pts.RemoveAt(i);
        }

        private static PatternResult CanonicalSerpentine()
        {
            var p = new PatternResult { name = "Serpentine" };
            p.waypoints.Add(new Vec2(0.05f, RoadPatterns.Outside));
            p.waypoints.Add(new Vec2(0.05f, 0.88f));
            p.waypoints.Add(new Vec2(0.95f, 0.88f));
            p.waypoints.Add(new Vec2(0.95f, 0.5f));
            p.waypoints.Add(new Vec2(0.05f, 0.5f));
            p.waypoints.Add(new Vec2(0.05f, 0.12f));
            p.waypoints.Add(new Vec2(0.95f, 0.12f));
            p.waypoints.Add(new Vec2(0.95f, RoadPatterns.OutsideLow));
            return p;
        }

        public static int CountTurns(IList<Vec2> pts, float minAngleDegrees)
        {
            int turns = 0;
            for (int i = 1; i < pts.Count - 1; i++)
            {
                Vec2 a = (pts[i] - pts[i - 1]).Normalized;
                Vec2 b = (pts[i + 1] - pts[i]).Normalized;
                float angle = (float)(Math.Acos(MathUtil.Clamp(Vec2.Dot(a, b), -1f, 1f)) * MathUtil.Rad2Deg);
                if (angle >= minAngleDegrees) turns++;
            }
            return turns;
        }

        /// <summary>Rounds each corner with a quadratic Bezier fillet.</summary>
        public static List<Vec2> Fillet(IList<Vec2> pts, float radius)
        {
            var result = new List<Vec2>();
            result.Add(pts[0]);
            for (int i = 1; i < pts.Count - 1; i++)
            {
                Vec2 prev = pts[i - 1], cur = pts[i], next = pts[i + 1];
                Vec2 a = (cur - prev).Normalized, b = (next - cur).Normalized;
                float dot = MathUtil.Clamp(Vec2.Dot(a, b), -1f, 1f);
                float angle = (float)Math.Acos(dot);
                if (angle < 0.05f) { result.Add(cur); continue; }
                float tangent = radius * (float)Math.Tan(angle * 0.5f);
                float limit = 0.48f * Math.Min(Vec2.Distance(prev, cur), Vec2.Distance(cur, next));
                if (tangent > limit) tangent = limit;
                Vec2 p0 = cur - a * tangent, p2 = cur + b * tangent;
                const int steps = 10;
                for (int s = 0; s <= steps; s++)
                {
                    float t = s / (float)steps;
                    float u = 1f - t;
                    result.Add(p0 * (u * u) + cur * (2f * u * t) + p2 * (t * t));
                }
            }
            result.Add(pts[pts.Count - 1]);
            return result;
        }

        /// <summary>Catmull-Rom spline through all points (end points duplicated).</summary>
        public static List<Vec2> CatmullRom(IList<Vec2> pts, int samplesPerSegment)
        {
            var result = new List<Vec2>();
            for (int i = 0; i < pts.Count - 1; i++)
            {
                Vec2 p0 = pts[Math.Max(i - 1, 0)], p1 = pts[i], p2 = pts[i + 1], p3 = pts[Math.Min(i + 2, pts.Count - 1)];
                for (int s = 0; s < samplesPerSegment; s++)
                {
                    float t = s / (float)samplesPerSegment;
                    float t2 = t * t, t3 = t2 * t;
                    Vec2 v = 0.5f * ((2f * p1) + (-1f * p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-1f * p0 + 3f * p1 - 3f * p2 + p3) * t3);
                    result.Add(v);
                }
            }
            result.Add(pts[pts.Count - 1]);
            return result;
        }

        private void AssignPortals(MapData map)
        {
            RoadPath road = map.Road;
            Rect2 field = map.Field;
            int first = -1, last = -1;
            for (int i = 0; i < road.PointCount; i++)
            {
                if (field.Contains(road.Point(i)))
                {
                    if (first < 0) first = i;
                    last = i;
                }
            }
            if (first < 0) { first = 0; last = road.PointCount - 1; }
            map.EntranceDistance = road.DistanceAt(first);
            map.Entrance = road.Point(first);
            if (map.ExitIsInterior)
            {
                map.ExitDistance = road.Length;
                map.Exit = road.End;
            }
            else
            {
                map.ExitDistance = road.DistanceAt(last);
                map.Exit = road.Point(last);
            }
        }
    }
}
