using System;
using System.Collections.Generic;

namespace Technomancer.Core
{
    /// <summary>
    /// The road centre line as a densely sampled polyline with cumulative arc length.
    /// Enemies store a scalar distance along the road; this class converts it to a position.
    /// </summary>
    public sealed class RoadPath
    {
        private readonly Vec2[] _points;
        private readonly float[] _cumulative;

        public int PointCount => _points.Length;
        public float Length { get; }
        public IReadOnlyList<Vec2> Points => _points;
        public Vec2 Start => _points[0];
        public Vec2 End => _points[_points.Length - 1];

        public RoadPath(IList<Vec2> points)
        {
            if (points == null || points.Count < 2) throw new ArgumentException("A road needs at least two points.");
            _points = new Vec2[points.Count];
            _cumulative = new float[points.Count];
            float acc = 0f;
            for (int i = 0; i < points.Count; i++)
            {
                _points[i] = points[i];
                if (i > 0) acc += Vec2.Distance(points[i - 1], points[i]);
                _cumulative[i] = acc;
            }
            Length = acc;
        }

        public Vec2 Point(int i) => _points[i];
        public float DistanceAt(int i) => _cumulative[i];

        /// <summary>Position at a distance along the road (clamped to the ends).</summary>
        public Vec2 Sample(float distance)
        {
            int hint = 0;
            return Sample(distance, ref hint, out _);
        }

        /// <summary>
        /// Position and travel direction at a distance. <paramref name="segmentHint"/> caches the
        /// last segment so that monotonic movement costs O(1) per frame.
        /// </summary>
        public Vec2 Sample(float distance, ref int segmentHint, out Vec2 direction)
        {
            int last = _points.Length - 1;
            if (distance <= 0f)
            {
                segmentHint = 0;
                direction = (_points[1] - _points[0]).Normalized;
                return _points[0] + direction * distance; // allows small negative (off-screen) offsets
            }
            if (distance >= Length)
            {
                segmentHint = last - 1;
                direction = (_points[last] - _points[last - 1]).Normalized;
                return _points[last];
            }

            int i = segmentHint;
            if (i < 0 || i >= last) i = 0;
            if (_cumulative[i] > distance || _cumulative[i + 1] < distance)
            {
                // Try a short forward walk first (common case), then fall back to binary search.
                int walked = 0;
                while (i < last - 1 && _cumulative[i + 1] < distance && walked < 4) { i++; walked++; }
                if (_cumulative[i] > distance || _cumulative[i + 1] < distance) i = FindSegment(distance);
            }
            segmentHint = i;
            float segLen = _cumulative[i + 1] - _cumulative[i];
            float t = segLen > 1e-6f ? (distance - _cumulative[i]) / segLen : 0f;
            Vec2 a = _points[i], b = _points[i + 1];
            direction = (b - a).Normalized;
            return Vec2.Lerp(a, b, t);
        }

        private int FindSegment(float distance)
        {
            int lo = 0, hi = _points.Length - 2;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) >> 1;
                if (_cumulative[mid] <= distance) lo = mid; else hi = mid - 1;
            }
            return lo;
        }

        /// <summary>Minimum distance from a point to the road centre line (exact, O(n)).</summary>
        public float DistanceToCenterLine(Vec2 p)
        {
            float best = float.MaxValue;
            for (int i = 0; i < _points.Length - 1; i++)
            {
                float d = MathUtil.DistancePointSegment(p, _points[i], _points[i + 1]);
                if (d < best) best = d;
            }
            return best;
        }

        /// <summary>Resamples a polyline at (approximately) uniform spacing.</summary>
        public static List<Vec2> Resample(IList<Vec2> poly, float spacing)
        {
            var result = new List<Vec2>();
            if (poly.Count == 0) return result;
            result.Add(poly[0]);
            float carry = 0f;
            for (int i = 0; i < poly.Count - 1; i++)
            {
                Vec2 a = poly[i], b = poly[i + 1];
                float len = Vec2.Distance(a, b);
                if (len < 1e-6f) continue;
                float d = spacing - carry;
                while (d <= len)
                {
                    result.Add(Vec2.Lerp(a, b, d / len));
                    d += spacing;
                }
                carry = len - (d - spacing);
            }
            Vec2 end = poly[poly.Count - 1];
            if (Vec2.Distance(result[result.Count - 1], end) > spacing * 0.25f) result.Add(end);
            else result[result.Count - 1] = end;
            return result;
        }
    }
}
