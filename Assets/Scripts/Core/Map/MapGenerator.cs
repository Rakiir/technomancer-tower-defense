using System;
using System.Collections.Generic;

namespace Technomancer.Core
{
    /// <summary>
    /// Hybrid procedural battlefield generator.
    ///  1. Select a road pattern and randomise its proportions.
    ///  2. Randomise its orientation (mirror, transpose).
    ///  3. Split corners sharper than 90 degrees and cut more corners to vary the number of turns.
    ///  4. Validate continuity, corner angles, crossings, length and turns.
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

        /// <summary>
        /// Builds a single candidate (not yet validated), or null when the pattern does not fit the field.
        /// Public for tests and tools.
        /// </summary>
        public MapData BuildCandidate(int patternIndex, Rng rng, int seed, int attempt, bool useCanonical = false)
        {
            Rect2 field = Field;
            Rect2 inner = field.Inset(_settings.edgeMargin);
            var canvas = new PatternCanvas(inner.Width, inner.Height, _settings.edgeMargin + OffscreenDistance);

            // --- Step 1: pattern and proportions. Step 2: orientation.
            bool mirrorX = !useCanonical && rng.Chance(0.5f);
            bool mirrorY = !useCanonical && rng.Chance(0.5f);
            bool transpose = !useCanonical && rng.Chance(0.25f);
            PatternResult pattern;
            if (useCanonical) pattern = CanonicalSerpentine(canvas);
            else
            {
                pattern = RoadPatterns.Create(patternIndex, rng, transpose ? canvas.Transposed : canvas, _settings);
                if (pattern == null) return null;
                if (transpose && !pattern.allowTranspose)
                {
                    transpose = false;
                    pattern = RoadPatterns.Create(patternIndex, rng, canvas, _settings);
                    if (pattern == null) return null;
                }
            }

            var world = new List<Vec2>(pattern.waypoints.Count + 8);
            foreach (Vec2 q in pattern.waypoints)
            {
                Vec2 u = transpose ? new Vec2(q.y, q.x) : q;
                if (mirrorX) u.x = canvas.w - u.x;
                if (mirrorY) u.y = canvas.h - u.y;
                world.Add(new Vec2(inner.xMin + u.x, inner.yMin + u.y));
            }

            // --- Step 3: corners.
            if (!RoadShaper.SplitSharpCorners(world, rng, _settings)) return null;
            int turns = world.Count - 2;
            if (turns > _settings.maxTurns) return null;
            int target = useCanonical ? _settings.minTurns : rng.Range(Math.Max(turns, _settings.minTurns), _settings.maxTurns + 1);
            RoadShaper.AddTurns(world, target, rng, _settings);

            var road = new RoadPath(RoadPath.Subdivide(world, SampleSpacing));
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
                TurnCount = world.Count - 2,
                Underpasses = RoadOutline.Underpasses(world),
            };
            map.RoadIndex = new RoadSpatialIndex(road, field, 1f);

            // --- Step 6: entrance and exit (where the road crosses the field border).
            AssignPortals(map);
            return map;
        }

        private static PatternResult CanonicalSerpentine(PatternCanvas c)
        {
            const int rows = 5;
            var p = new PatternResult { name = "Serpentine" };
            float left = 0.05f * c.w, right = 0.95f * c.w;
            p.Start(left, c.h + c.outside);
            for (int r = 0; r < rows; r++)
            {
                p.ToY(-90f, MathUtil.Lerp(0.94f, 0.06f, r / (float)(rows - 1)) * c.h);
                if (r % 2 == 0) p.ToX(0f, right); else p.ToX(180f, left);
            }
            return p.ToY(-90f, -c.outside);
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
