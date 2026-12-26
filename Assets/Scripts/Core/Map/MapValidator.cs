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

            // Length, corners and crossings.
            float length = map.OnFieldLength;
            if (length < s.minRoadLength) result.Errors.Add("Road too short: " + length.ToString("0.0"));
            if (length > s.maxRoadLength) result.Errors.Add("Road too long: " + length.ToString("0.0"));
            if (!map.IsShape) CheckCorners(map, s, result);
            else if (!RoadShaper.ShapeSectionsClear(map.Waypoints, s)) result.Errors.Add("Road sections too close together");
            var pts = map.Waypoints;

            // The portals need clear ground: only the first or last leg may touch them, or on a curved shape the
            // stretch of road that leads to them.
            float portalClearance = s.portalRadius + half, approach = 1.5f * portalClearance, walked = 0f;
            for (int i = 0; i < pts.Count - 1; i++)
            {
                float legStart = walked;
                walked += Vec2.Distance(pts[i], pts[i + 1]);
                bool blocksEntrance = i > 0 && !(map.IsShape && legStart < map.EntranceDistance + approach)
                    && MathUtil.DistancePointSegment(map.Entrance, pts[i], pts[i + 1]) < portalClearance;
                bool blocksExit = i < pts.Count - 2 && !(map.IsShape && walked > map.ExitDistance - approach)
                    && MathUtil.DistancePointSegment(map.Exit, pts[i], pts[i + 1]) < portalClearance;
                if (!blocksEntrance && !blocksExit) continue;
                result.Errors.Add("Road runs through a portal");
                break;
            }

            // The space check is by far the slowest, so skip it for roads that already failed.
            if (!result.IsValid) return result;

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

        /// <summary>The rules for roads whose corners share one turn angle.</summary>
        private static void CheckCorners(MapData map, MapSettings s, MapValidationResult result)
        {
            var pts = map.Waypoints;
            if (map.TurnCount < s.minTurns) result.Errors.Add("Too few turns: " + map.TurnCount);
            if (map.TurnCount > s.maxTurns) result.Errors.Add("Too many turns: " + map.TurnCount);

            // Corners: all of them turn by the map's own angle.
            if (Array.IndexOf(RoadShaper.TurnAngles, map.TurnAngle) < 0) result.Errors.Add("Turn angle not allowed: " + map.TurnAngle);
            for (int i = 1; i < pts.Count - 1; i++)
            {
                float turn = RoadShaper.TurnAt(pts, i);
                if (RoadShaper.IsTurnOf(turn, map.TurnAngle)) continue;
                result.Errors.Add("Turn differs from the map angle: " + turn.ToString("0.0"));
                break;
            }
            float minLeg = RoadShaper.MinLeg(map.TurnAngle, s);
            for (int i = 0; i < pts.Count - 1; i++)
            {
                if (Vec2.Distance(pts[i], pts[i + 1]) >= minLeg - 1e-3f) continue;
                result.Errors.Add("Leg too short near " + pts[i]);
                break;
            }

            // Sections may cross, but only at a clear angle; otherwise they must stay apart.
            if (map.CrossingCount > s.maxCrossings) result.Errors.Add("Too many crossings: " + map.CrossingCount);
            bool clash = false;
            for (int i = 0; i < pts.Count - 1 && !clash; i++)
                for (int j = i + RoadShaper.SeparateFrom(map.TurnAngle); j < pts.Count - 1 && !clash; j++)
                    clash = !RoadShaper.LegsCompatible(pts[i], pts[i + 1], pts[j], pts[j + 1], s, out _);
            if (clash) result.Errors.Add("Road sections too close together");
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

        /// <summary>The most on-field road that a single legal tower position has within the given range.</summary>
        public static float ComputeBestSpotCoverage(MapData map, MapSettings s, float range)
        {
            const float step = 0.5f;
            var placement = new PlacementRules(map, s);
            Rect2 field = map.Field;
            RoadPath road = map.Road;
            float best = 0f, range2 = range * range;
            for (float y = field.yMin + 0.5f * step; y < field.yMax; y += step)
                for (float x = field.xMin + 0.5f * step; x < field.xMax; x += step)
                {
                    var p = new Vec2(x, y);
                    if (!placement.IsTerrainBuildable(p)) continue;
                    float covered = 0f;
                    for (int i = 1; i < road.PointCount; i++)
                    {
                        float at = road.DistanceAt(i);
                        if (at <= map.EntranceDistance || at > map.ExitDistance) continue;
                        if (Vec2.SqrDistance(p, road.Point(i)) <= range2) covered += at - road.DistanceAt(i - 1);
                    }
                    best = Math.Max(best, covered);
                }
            return best;
        }
    }
}
