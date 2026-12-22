using System;
using System.Collections.Generic;

namespace Technomancer.Core
{
    /// <summary>
    /// Outlines of the road for drawing. Where the road crosses itself, the later section passes over the
    /// earlier one, so the earlier section's outline is interrupted there.
    /// </summary>
    public static class RoadOutline
    {
        /// <summary>The road's corners moved sideways by <paramref name="offset"/> (positive = left), with exact corners.</summary>
        public static List<Vec2> Offset(IList<Vec2> pts, float offset)
        {
            var result = new List<Vec2>(pts.Count);
            for (int i = 0; i < pts.Count; i++)
            {
                Vec2 a = i > 0 ? (pts[i] - pts[i - 1]).Normalized : (pts[1] - pts[0]).Normalized;
                Vec2 b = i < pts.Count - 1 ? (pts[i + 1] - pts[i]).Normalized : a;
                Vec2 miter = (a.Perp + b.Perp).Normalized;
                result.Add(pts[i] + miter * (offset / Vec2.Dot(miter, a.Perp)));
            }
            return result;
        }

        /// <summary>
        /// The outline at <paramref name="offset"/> as one or more pieces. Pieces end where another section
        /// covers the line: only sections above it, or with <paramref name="merge"/> every crossing section.
        /// </summary>
        public static List<List<Vec2>> Pieces(IList<Vec2> pts, float offset, bool merge = false)
        {
            float half = Math.Abs(offset);
            var line = Offset(pts, offset);
            var pieces = new List<List<Vec2>>();
            var current = new List<Vec2> { line[0] };
            var gaps = new List<Vec2>(); // x = start, y = end, as fractions of the leg
            for (int i = 0; i < line.Count - 1; i++)
            {
                Vec2 from = line[i], to = line[i + 1];
                gaps.Clear();
                for (int j = merge ? 0 : i + 2; j < pts.Count - 1; j++)
                {
                    if (Math.Abs(j - i) < 2 || !MathUtil.SegmentsIntersect(pts[i], pts[i + 1], pts[j], pts[j + 1])) continue;
                    Vec2 normal = (pts[j + 1] - pts[j]).Normalized.Perp;
                    float start = Vec2.Dot(from - pts[j], normal), change = Vec2.Dot(to - from, normal);
                    float t0 = (-half - start) / change, t1 = (half - start) / change;
                    gaps.Add(new Vec2(MathUtil.Clamp01(Math.Min(t0, t1)), MathUtil.Clamp01(Math.Max(t0, t1))));
                }
                gaps.Sort((p, q) => p.x.CompareTo(q.x));
                float reached = 0f;
                foreach (Vec2 gap in gaps)
                {
                    if (gap.x > reached)
                    {
                        current.Add(Vec2.Lerp(from, to, gap.x));
                        pieces.Add(current);
                        current = new List<Vec2> { Vec2.Lerp(from, to, gap.y) };
                    }
                    else if (gap.y > reached) current[current.Count - 1] = Vec2.Lerp(from, to, gap.y);
                    reached = Math.Max(reached, gap.y);
                }
                current.Add(to);
            }
            pieces.Add(current);
            return pieces;
        }

        /// <summary>Distances along the road at which it passes under a later section of itself.</summary>
        public static List<float> Underpasses(IList<Vec2> pts)
        {
            var result = new List<float>();
            float walked = 0f;
            for (int i = 0; i < pts.Count - 1; i++)
            {
                Vec2 leg = pts[i + 1] - pts[i];
                for (int j = i + 2; j < pts.Count - 1; j++)
                {
                    if (!MathUtil.SegmentsIntersect(pts[i], pts[i + 1], pts[j], pts[j + 1])) continue;
                    Vec2 other = pts[j + 1] - pts[j];
                    result.Add(walked + leg.Magnitude * Vec2.Cross(pts[j] - pts[i], other) / Vec2.Cross(leg, other));
                }
                walked += leg.Magnitude;
            }
            return result;
        }
    }
}
