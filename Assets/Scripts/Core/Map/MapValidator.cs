using System;
using System.Collections.Generic;
using System.Text;

namespace Technomancer.Core
{
    public sealed class MapValidationResult
    {
        public readonly List<string> Errors = new List<string>();
        public bool IsValid => Errors.Count == 0;
        public float BuildableFraction;
        public int UsefulBuildSpots;

        public override string ToString()
        {
            if (IsValid) return "valid";
            var sb = new StringBuilder();
            foreach (var e in Errors) sb.Append(e).Append("; ");
            return sb.ToString();
        }
    }

    /// <summary>Validates every structural and gameplay constraint of a generated map.</summary>
    public static class MapValidator
    {
        public static MapValidationResult Validate(MapData map, MapSettings s)
        {
            var result = new MapValidationResult();
            RoadPath road = map.Road;
            Rect2 field = map.Field;
            float half = s.roadWidth * 0.5f;

            // Continuity: no gaps between consecutive samples.
            for (int i = 1; i < road.PointCount; i++)
            {
                if (Vec2.Distance(road.Point(i - 1), road.Point(i)) > MapGenerator.SampleSpacing * 1.6f)
                {
                    result.Errors.Add("Discontinuity at sample " + i);
                    break;
                }
            }

            // Exactly one entrance and one exit: the road may cross the field border only once each way.
            int crossings = 0;
            bool prevInside = field.Contains(road.Point(0));
            if (prevInside) result.Errors.Add("Road starts inside the field (no off-screen entrance)");
            for (int i = 1; i < road.PointCount; i++)
            {
                bool inside = field.Contains(road.Point(i));
                if (inside != prevInside) crossings++;
                prevInside = inside;
            }
            int expectedCrossings = map.ExitIsInterior ? 1 : 2;
            if (crossings != expectedCrossings)
                result.Errors.Add("Road crosses the field border " + crossings + " times (expected " + expectedCrossings + ")");
            if (map.ExitIsInterior && !field.Inset(s.portalRadius).Contains(road.End))
                result.Errors.Add("Interior exit too close to the border");
            if (!map.ExitIsInterior && field.Contains(road.End))
                result.Errors.Add("Edge exit ends inside the field");

            // Screen bounds: while on the field the whole road width must be visible.
            Rect2 visible = field.Inset(half);
            for (int i = 0; i < road.PointCount; i++)
            {
                float d = road.DistanceAt(i);
                if (d < map.EntranceDistance + s.roadWidth || d > map.ExitDistance - s.roadWidth) continue;
                if (!visible.Contains(road.Point(i)))
                {
                    result.Errors.Add("Road leaves the visible area at " + road.Point(i));
                    break;
                }
            }

            // Length and turns.
            float length = map.OnFieldLength;
            if (length < s.minRoadLength) result.Errors.Add("Road too short: " + length.ToString("0.0"));
            if (length > s.maxRoadLength) result.Errors.Add("Road too long: " + length.ToString("0.0"));
            if (map.TurnCount < s.minTurns) result.Errors.Add("Too few turns: " + map.TurnCount);
            if (map.TurnCount > s.maxTurns) result.Errors.Add("Too many turns: " + map.TurnCount);

            // No self-intersections / overlapping sections: samples far apart along the road
            // must be at least minSectionSeparation apart in space.
            float alongThreshold = Math.Max(3.2f, s.minSectionSeparation * 2.2f);
            float minSep2 = s.minSectionSeparation * s.minSectionSeparation;
            bool overlap = false;
            for (int i = 0; i < road.PointCount && !overlap; i++)
            {
                Vec2 pi = road.Point(i);
                float si = road.DistanceAt(i);
                for (int j = i + 1; j < road.PointCount; j++)
                {
                    if (road.DistanceAt(j) - si < alongThreshold) continue;
                    if (Vec2.SqrDistance(pi, road.Point(j)) < minSep2)
                    {
                        result.Errors.Add("Road sections overlap near " + pi);
                        overlap = true;
                        break;
                    }
                }
            }
            // Explicit segment intersection check (catches crossings regardless of sampling).
            if (!overlap && HasSelfIntersection(road)) result.Errors.Add("Road self-intersects");

            // Buildable space.
            ComputeBuildableSpace(map, s, out float fraction, out int spots);
            result.BuildableFraction = fraction;
            result.UsefulBuildSpots = spots;
            map.BuildableFraction = fraction;
            map.UsefulBuildSpots = spots;
            if (fraction < s.minBuildableFraction) result.Errors.Add("Insufficient buildable space: " + fraction.ToString("0.00"));
            if (spots < s.minUsefulBuildSpots) result.Errors.Add("Too few build spots near the road: " + spots);

            return result;
        }

        public static bool HasSelfIntersection(RoadPath road)
        {
            int n = road.PointCount;
            for (int i = 0; i < n - 1; i++)
            {
                Vec2 a = road.Point(i), b = road.Point(i + 1);
                for (int j = i + 2; j < n - 1; j++)
                {
                    Vec2 c = road.Point(j), d = road.Point(j + 1);
                    // Quick reject by bounding boxes.
                    if (Math.Max(a.x, b.x) < Math.Min(c.x, d.x) || Math.Max(c.x, d.x) < Math.Min(a.x, b.x)) continue;
                    if (Math.Max(a.y, b.y) < Math.Min(c.y, d.y) || Math.Max(c.y, d.y) < Math.Min(a.y, b.y)) continue;
                    if (MathUtil.SegmentsIntersect(a, b, c, d)) return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Rasterises the field and measures (a) the fraction of positions where a tower may stand and
        /// (b) how many non-overlapping towers fit within striking distance of the road.
        /// </summary>
        public static void ComputeBuildableSpace(MapData map, MapSettings s, out float fraction, out int usefulSpots)
        {
            const float step = 0.25f;
            var placement = new PlacementRules(map, s);
            Rect2 field = map.Field;
            int cols = (int)(field.Width / step), rows = (int)(field.Height / step);
            int total = 0, valid = 0;
            float usefulReach = placement.MinRoadDistance + 1.6f;
            var useful = new List<Vec2>();
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    var p = new Vec2(field.xMin + (c + 0.5f) * step, field.yMin + (r + 0.5f) * step);
                    total++;
                    if (!placement.IsTerrainBuildable(p)) continue;
                    valid++;
                    if (map.RoadIndex.DistanceToRoad(p, usefulReach + 0.01f) <= usefulReach) useful.Add(p);
                }
            fraction = total > 0 ? valid / (float)total : 0f;

            // Greedy packing of tower footprints among useful cells.
            float minDist2 = (2f * s.towerRadius) * (2f * s.towerRadius);
            var placed = new List<Vec2>();
            foreach (var p in useful)
            {
                bool ok = true;
                for (int k = 0; k < placed.Count; k++)
                    if (Vec2.SqrDistance(p, placed[k]) < minDist2) { ok = false; break; }
                if (ok) placed.Add(p);
            }
            usefulSpots = placed.Count;
        }
    }
}
