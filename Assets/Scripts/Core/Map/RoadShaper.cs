using System;
using System.Collections.Generic;

namespace Technomancer.Core
{
    /// <summary>
    /// Geometry rules shared by the pattern library, the generator and the validator. A road is a chain
    /// of straight legs, and every change of direction is a multiple of 15 degrees, from 15 to 90.
    /// </summary>
    public static class RoadShaper
    {
        public const int AngleStep = 15;
        public const int MaxTurnAngle = 90;
        /// <summary>Allowed floating point error when a corner is compared with the angle grid.</summary>
        public const float AngleTolerance = 0.25f;

        /// <summary>Signed change of direction at an interior waypoint, in degrees (positive = left).</summary>
        public static float TurnAt(IList<Vec2> pts, int i)
        {
            Vec2 a = pts[i] - pts[i - 1], b = pts[i + 1] - pts[i];
            return (float)(Math.Atan2(Vec2.Cross(a, b), Vec2.Dot(a, b)) * MathUtil.Rad2Deg);
        }

        /// <summary>True for a turn of 15, 30, 45, 60, 75 or 90 degrees in either direction.</summary>
        public static bool IsAllowedTurn(float degrees)
        {
            float abs = Math.Abs(degrees);
            int nearest = (int)Math.Round(abs / AngleStep) * AngleStep;
            return nearest >= AngleStep && nearest <= MaxTurnAngle && Math.Abs(abs - nearest) <= AngleTolerance;
        }

        /// <summary>
        /// Whether two legs that do not follow each other may coexist: they either cross cleanly at a wide
        /// enough angle or stay a full section apart.
        /// </summary>
        public static bool LegsCompatible(Vec2 a, Vec2 b, Vec2 c, Vec2 d, MapSettings s, out bool crosses)
        {
            crosses = MathUtil.SegmentsIntersect(a, b, c, d);
            if (crosses) return AcuteAngle(b - a, d - c) >= s.minCrossingAngle - AngleTolerance;
            return MathUtil.SegmentSegmentDistance(a, b, c, d) >= s.minSectionSeparation;
        }

        /// <summary>Splits every corner sharper than 90 degrees into two. False when a leg is too short for that.</summary>
        public static bool SplitSharpCorners(List<Vec2> pts, Rng rng, MapSettings s)
        {
            for (int i = 1; i < pts.Count - 1; i++)
            {
                if (Math.Abs(TurnAt(pts, i)) <= MaxTurnAngle + AngleTolerance) continue;
                if (!TryCutCorner(pts, i, rng, s)) return false;
                i++; // both halves are within the limit
            }
            return true;
        }

        /// <summary>Cuts random corners until the road has <paramref name="target"/> turns, or no corner can be cut.</summary>
        public static void AddTurns(List<Vec2> pts, int target, Rng rng, MapSettings s)
        {
            for (int tries = 0; tries < 60 && pts.Count - 2 < target; tries++)
                TryCutCorner(pts, rng.Range(1, pts.Count - 1), rng, s);
        }

        /// <summary>
        /// Replaces the corner at <paramref name="i"/> with a short straight leg. The original turn is shared
        /// between the two new corners, so the legs before and after keep their direction.
        /// </summary>
        private static bool TryCutCorner(List<Vec2> pts, int i, Rng rng, MapSettings s)
        {
            float turn = Math.Abs(TurnAt(pts, i));
            int steps = (int)Math.Round(turn / AngleStep), maxSteps = MaxTurnAngle / AngleStep;
            if (steps < 2) return false;
            int first = rng.Range(Math.Max(1, steps - maxSteps), Math.Min(maxSteps, steps - 1) + 1);

            Vec2 before = pts[i] - pts[i - 1], after = pts[i + 1] - pts[i];
            float cut = s.minLegLength * rng.Range(1f, 1.8f);
            // Law of sines in the triangle that is cut off.
            double sinTurn = Math.Sin(turn * MathUtil.Deg2Rad);
            float back = cut * (float)(Math.Sin((steps - first) * AngleStep * MathUtil.Deg2Rad) / sinTurn);
            float ahead = cut * (float)(Math.Sin(first * AngleStep * MathUtil.Deg2Rad) / sinTurn);
            // The first and last leg also have to clear the portal, which is off-screen distance plus its radius away.
            float endLeg = Math.Max(s.minLegLength, MapGenerator.OffscreenDistance + s.portalRadius + s.roadWidth * 0.5f + 0.05f);
            if (before.Magnitude - back < (i == 1 ? endLeg : s.minLegLength)) return false;
            if (after.Magnitude - ahead < (i == pts.Count - 2 ? endLeg : s.minLegLength)) return false;

            Vec2 corner = pts[i];
            pts[i] = corner - before.Normalized * back;
            pts.Insert(i + 1, corner + after.Normalized * ahead);
            return true;
        }

        private static float AcuteAngle(Vec2 u, Vec2 v)
        {
            double cos = Math.Abs(Vec2.Dot(u, v)) / Math.Max(1e-9, u.Magnitude * v.Magnitude);
            return (float)(Math.Acos(Math.Min(1.0, cos)) * MathUtil.Rad2Deg);
        }
    }
}
