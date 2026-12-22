using System;
using System.Collections.Generic;

namespace Technomancer.Core
{
    /// <summary>
    /// Geometry rules shared by the pattern library, the generator and the validator. A road is a chain
    /// of straight legs. Each map uses one turn angle for all its corners: 15, 30, 45, 60, 75 or 90 degrees.
    /// </summary>
    public static class RoadShaper
    {
        /// <summary>The angles a map can use, in degrees.</summary>
        public static readonly int[] TurnAngles = { 15, 30, 45, 60, 75, 90 };
        private const int ShallowAngle = 30;
        /// <summary>Allowed floating point error when a corner is compared with the map's angle.</summary>
        public const float AngleTolerance = 0.25f;

        /// <summary>Signed change of direction at an interior waypoint, in degrees (positive = left).</summary>
        public static float TurnAt(IList<Vec2> pts, int i)
        {
            Vec2 a = pts[i] - pts[i - 1], b = pts[i + 1] - pts[i];
            return (float)(Math.Atan2(Vec2.Cross(a, b), Vec2.Dot(a, b)) * MathUtil.Rad2Deg);
        }

        /// <summary>True when a signed turn has the given size in either direction.</summary>
        public static bool IsTurnOf(float degrees, int angle) => Math.Abs(Math.Abs(degrees) - angle) <= AngleTolerance;

        public static float MinLeg(int angle, MapSettings s) => angle <= ShallowAngle ? s.minShallowLegLength : s.minLegLength;

        /// <summary>
        /// Distance in legs from which two legs count as separate sections. On shallow bends a leg and the next
        /// but one are still part of the same curve.
        /// </summary>
        public static int SeparateFrom(int angle) => angle <= ShallowAngle ? 3 : 2;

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

        private static float AcuteAngle(Vec2 u, Vec2 v)
        {
            double cos = Math.Abs(Vec2.Dot(u, v)) / Math.Max(1e-9, u.Magnitude * v.Magnitude);
            return (float)(Math.Acos(Math.Min(1.0, cos)) * MathUtil.Rad2Deg);
        }
    }
}
