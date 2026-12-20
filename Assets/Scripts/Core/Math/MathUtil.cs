using System;

namespace Technomancer.Core
{
    public static class MathUtil
    {
        public const float Pi = (float)Math.PI;
        public const float Deg2Rad = Pi / 180f;
        public const float Rad2Deg = 180f / Pi;

        public static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);
        public static int Clamp(int v, int min, int max) => v < min ? min : (v > max ? max : v);
        public static float Clamp01(float v) => Clamp(v, 0f, 1f);
        public static float Lerp(float a, float b, float t) => a + (b - a) * t;
        public static float InverseLerp(float a, float b, float v) => Math.Abs(b - a) < 1e-9f ? 0f : (v - a) / (b - a);

        /// <summary>Shortest signed difference between two angles in degrees, in (-180, 180].</summary>
        public static float DeltaAngle(float current, float target)
        {
            float d = (target - current) % 360f;
            if (d > 180f) d -= 360f;
            if (d <= -180f) d += 360f;
            return d;
        }

        public static float MoveTowardsAngle(float current, float target, float maxDelta)
        {
            float d = DeltaAngle(current, target);
            if (Math.Abs(d) <= maxDelta) return target;
            return current + Math.Sign(d) * maxDelta;
        }

        /// <summary>Distance from point p to segment ab.</summary>
        public static float DistancePointSegment(Vec2 p, Vec2 a, Vec2 b)
        {
            Vec2 ab = b - a;
            float len2 = ab.SqrMagnitude;
            if (len2 < 1e-12f) return Vec2.Distance(p, a);
            float t = Clamp01(Vec2.Dot(p - a, ab) / len2);
            return Vec2.Distance(p, a + ab * t);
        }

        /// <summary>Squared distance between segments p1-p2 and q1-q2.</summary>
        public static float SegmentSegmentDistance(Vec2 p1, Vec2 p2, Vec2 q1, Vec2 q2)
        {
            if (SegmentsIntersect(p1, p2, q1, q2)) return 0f;
            float d1 = DistancePointSegment(p1, q1, q2);
            float d2 = DistancePointSegment(p2, q1, q2);
            float d3 = DistancePointSegment(q1, p1, p2);
            float d4 = DistancePointSegment(q2, p1, p2);
            return Math.Min(Math.Min(d1, d2), Math.Min(d3, d4));
        }

        public static bool SegmentsIntersect(Vec2 p1, Vec2 p2, Vec2 q1, Vec2 q2)
        {
            float d1 = Vec2.Cross(q2 - q1, p1 - q1);
            float d2 = Vec2.Cross(q2 - q1, p2 - q1);
            float d3 = Vec2.Cross(p2 - p1, q1 - p1);
            float d4 = Vec2.Cross(p2 - p1, q2 - p1);
            return ((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0)) && ((d3 > 0 && d4 < 0) || (d3 < 0 && d4 > 0));
        }

        /// <summary>
        /// Earliest parameter t in [0,1] at which a point moving from a to b comes within radius of center,
        /// or -1 when it never does. Used for swept projectile collision.
        /// </summary>
        public static float SegmentCircleHit(Vec2 a, Vec2 b, Vec2 center, float radius)
        {
            Vec2 d = b - a;
            Vec2 f = a - center;
            float r2 = radius * radius;
            if (f.SqrMagnitude <= r2) return 0f;
            float A = Vec2.Dot(d, d);
            if (A < 1e-12f) return -1f;
            float B = 2f * Vec2.Dot(f, d);
            float C = f.SqrMagnitude - r2;
            float disc = B * B - 4f * A * C;
            if (disc < 0f) return -1f;
            float t = (-B - (float)Math.Sqrt(disc)) / (2f * A);
            return t >= 0f && t <= 1f ? t : -1f;
        }

        public static float SmoothStep(float t)
        {
            t = Clamp01(t);
            return t * t * (3f - 2f * t);
        }
    }
}
