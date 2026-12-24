using System;
using System.Collections.Generic;

namespace Technomancer.Core
{
    /// <summary>
    /// Hand-designed road shapes: symmetrical figures, knots and loop-de-loops. Unlike <see cref="RoadPatterns"/> they mix
    /// turn angles, may curve, and may have fewer or more corners than the turn limits. Proportions are random.
    /// </summary>
    public static class RoadShapes
    {
        public static readonly string[] Names =
        {
            "Loops", "Twist", "Hourglass", "Arch", "Switchback", "Triangles", "Diamonds", "Rune", "Lattice", "Heart",
        };
        /// <summary>How often each shape is used, on the same scale as the pattern weights.</summary>
        public static readonly int[] Weights = { 7, 6, 6, 4, 5, 3, 6, 3, 3, 3 };

        private const float CurveStep = 15f;
        /// <summary>How far short of its own first leg a road ends when it draws a closed figure.</summary>
        private const float ClosingGap = 1.3f;
        /// <summary>Half the space between two corners that face each other.</summary>
        private const float FacingGap = 0.55f;
        /// <summary>The same for corners that lie on one straight side, where the space is measured at a slant.</summary>
        private const float SideGap = 0.65f;

        /// <summary>Draws a shape, or returns null when no fitting one was found.</summary>
        public static PatternResult Create(int index, Rng rng, PatternCanvas c, MapSettings s)
        {
            for (int tries = 0; tries < 30; tries++)
            {
                PatternResult p = Draw(index, rng, c, s);
                if (p == null) continue;
                p.name = Names[index];
                bool inside = true;
                int last = p.waypoints.Count - (p.exitIsInterior ? 0 : 1);
                for (int i = 1; i < last && inside; i++) inside = c.Contains(p.waypoints[i]);
                if (inside && RoadShaper.ShapeSectionsClear(p.waypoints, s)) return p;
            }
            return null;
        }

        private static PatternResult Draw(int index, Rng rng, PatternCanvas c, MapSettings s)
        {
            switch (index)
            {
                case 0: return Loops(rng, c, s);
                case 1: return Twist(rng, c);
                case 2: return rng.Chance(0.4f) ? HourglassCrossed(rng, c) : rng.Chance(0.5f) ? HourglassLinked(rng, c) : HourglassWoven(rng, c);
                case 3: return Arch(rng, c);
                case 4: return Switchback(rng, c);
                case 5: return Triangles(rng, c);
                case 6:
                    bool stacked = rng.Chance(0.5f);
                    if (rng.Chance(0.5f)) return stacked ? DiamondsStacked(rng, c) : DiamondsSideBySide(rng, c);
                    return stacked ? DiamondsStackedWoven(rng, c) : DiamondsSideBySideWoven(rng, c);
                case 7: return Rune(rng, c);
                case 8: return Lattice(rng, c);
                default: return Heart(rng, c);
            }
        }

        private static PatternResult Shape(bool interior) => new PatternResult { exitIsInterior = interior };

        /// <summary>
        /// Zigzags down through one to three knots on the centre line and back up mirrored. Then it either runs
        /// down the centre line through the knots, to end inside the bottom diamond, or leaves on the other side.
        /// </summary>
        private static PatternResult Twist(Rng rng, PatternCanvas c)
        {
            bool spine = rng.Chance(0.7f);
            int knots = rng.Chance(0.65f) ? 2 : rng.Chance(0.5f) ? 1 : 3;
            float cx = 0.5f * c.w, top = c.h - rng.Range(0.1f, 0.8f), bottom = rng.Range(0f, 0.5f);
            float bottomCell = rng.Range(1.1f, 1.4f);
            float unit = (top - bottom) / (1f + 2f * (knots - 1) + 2f * bottomCell);
            // The same slope everywhere keeps the road straight through the knots.
            float slope = Math.Min((float)Math.Tan(rng.Range(47f, 58f) * MathUtil.Deg2Rad), cx / (unit * bottomCell));
            var p = Shape(spine).Start(-c.outside, top).To(cx - unit * slope, top);
            float side = 1f, y = top - unit;
            var corners = new List<Vec2>();
            for (int k = 1; k <= knots; k++, side = -side, y -= 2f * unit)
            {
                float reach = k < knots ? unit : unit * bottomCell;
                corners.Add(new Vec2(side * reach * slope, y - reach));
            }
            foreach (Vec2 q in corners) p.To(cx + q.x, q.y);
            p.To(cx, bottom);
            for (int i = corners.Count - 1; i >= 0; i--) p.To(cx - corners[i].x, corners[i].y);
            p.To(cx + unit * slope, top);
            if (!spine) return p.To(c.w + c.outside, top);
            float lastKnot = top - unit - 2f * unit * (knots - 1);
            return p.To(cx, top).To(cx, MathUtil.Lerp(lastKnot, bottom, rng.Range(0.5f, 0.6f)));
        }

        /// <summary>An hourglass drawn with two crossing diagonals. It ends inside the upper half.</summary>
        private static PatternResult HourglassCrossed(Rng rng, PatternCanvas c)
        {
            float x = rng.Range(0f, 0.9f), top = c.h - rng.Range(0.6f, 1.6f), bottom = rng.Range(0f, 0.8f);
            float middle = 0.5f * (top + bottom);
            return Shape(true).Start(x, c.h + c.outside).To(x, top).To(c.w - x, bottom).To(x, bottom).To(c.w - x, top)
                .To(0.5f * c.w, top).To(0.5f * c.w, middle + rng.Range(2.2f, 3f));
        }

        // Two closed figures that overlap cannot be drawn in one go. There are two ways to come close.
        // Linked: the road crosses itself on one side of the overlap and swaps figures on the other, where two corners
        // face each other. Woven: the figures meet in a small diamond of their own, so that one line can draw everything
        // and every crossing is real. Both kinds end just before they close.

        /// <summary>Two triangles whose tips overlap.</summary>
        private static PatternResult HourglassLinked(Rng rng, PatternCanvas c)
        {
            float cx = 0.5f * c.w, half = rng.Range(4f, 4.4f), height = rng.Range(11f, 12.6f), y = 0.5f * (c.h - height);
            float overlap = rng.Range(1.45f, 1.65f); // half the width of the small diamond in the middle
            float slope = height / (2f * half - 2f * overlap), mid = 0.5f * c.h, tip = slope * overlap;
            return Shape(true).Start(-c.outside, y).To(cx + half, y).To(cx, mid + tip).To(cx - overlap + FacingGap, mid)
                .To(cx, mid - tip).To(cx + half, y + height).To(cx - half, y + height).To(cx - overlap - FacingGap, mid)
                .EndShortOf(cx - half, y, ClosingGap * 1.2f);
        }

        /// <summary>Two triangles with a small diamond between their tips.</summary>
        private static PatternResult HourglassWoven(Rng rng, PatternCanvas c)
        {
            float cx = 0.5f * c.w, half = rng.Range(3.8f, 4.3f), small = rng.Range(1.5f, 2f), height = rng.Range(11.4f, 13f);
            float slope = height / (2f * (half + small)), mid = 0.5f * c.h, y = mid - 0.5f * height;
            float lead = cx - half + c.outside;
            return Shape(true).Start(-c.outside, y - slope * lead).To(cx + small, mid).To(cx - half, y + height)
                .To(cx + half, y + height).To(cx - small, mid).To(cx + half, y).EndShortOf(cx - half, y, ClosingGap * 1.2f);
        }

        /// <summary>Two triangles, one a little below the other.</summary>
        private static PatternResult Triangles(Rng rng, PatternCanvas c)
        {
            float cx = 0.5f * c.w, half = rng.Range(4f, 4.4f), height = rng.Range(7.2f, 8.6f), drop = rng.Range(4.2f, 5.2f);
            float y = rng.Range(0f, c.h - height - drop), slope = height / half, across = (height - drop) / slope;
            float left = cx - across, level = y + drop;
            return Shape(true).Start(c.w + c.outside, y).To(cx - half, y).To(left + SideGap, level).To(cx + half, level)
                .To(cx, level + height).To(cx - half, level).To(left - SideGap, level).To(cx, y + height)
                .EndShortOf(cx + half, y, ClosingGap * 1.2f);
        }

        /// <summary>Two overlapping diamonds, one above the other.</summary>
        private static PatternResult DiamondsStacked(Rng rng, PatternCanvas c)
        {
            float cx = 0.5f * c.w, half = rng.Range(3.2f, 4.2f), overlap = rng.Range(1.45f, 1.7f);
            float slope = Math.Min(rng.Range(1.1f, 1.4f), c.h / (4f * half - 2f * overlap));
            float mid = 0.5f * c.h, tip = slope * overlap, tall = slope * half, low = mid + tip - tall, high = mid - tip + tall;
            return Shape(true).Start(cx - (low - tall + c.outside) / slope, -c.outside).To(cx + half, low).To(cx, mid + tip)
                .To(cx - overlap + FacingGap, mid).To(cx, mid - tip).To(cx + half, high).To(cx, high + tall).To(cx - half, high)
                .To(cx - overlap - FacingGap, mid).To(cx - half, low).EndShortOf(cx, low - tall, ClosingGap);
        }

        /// <summary>Two overlapping tall diamonds, side by side.</summary>
        private static PatternResult DiamondsSideBySide(Rng rng, PatternCanvas c)
        {
            float overlap = rng.Range(1.3f, 1.6f), half = (c.w + 2f * overlap) / 4f, slope = rng.Range(1.4f, 2f);
            float tall = slope * half, y = 0.5f * c.h, cx = 0.5f * c.w, left = half, right = c.w - half, tip = slope * overlap;
            return Shape(true).Start(left + (y - tall + c.outside) / slope, -c.outside).To(0f, y).To(left, y + tall)
                .To(cx + overlap, y).To(cx, y - tip + FacingGap).To(cx - overlap, y).To(right, y + tall).To(c.w, y)
                .To(right, y - tall).To(cx, y - tip - FacingGap).EndShortOf(left, y - tall, ClosingGap * 1.2f);
        }

        /// <summary>A large, a small and another large diamond in a column, tip to tip.</summary>
        private static PatternResult DiamondsStackedWoven(Rng rng, PatternCanvas c)
        {
            float cx = 0.5f * c.w, half = rng.Range(2.9f, 3.6f), small = rng.Range(1.4f, 1.8f), mid = 0.5f * c.h;
            float slope = Math.Min(1.4f, c.h / (4f * half + 2f * small)), low = mid - slope * (small + half);
            float bottom = low - slope * half, high = 2f * mid - low;
            return Shape(true).Start(cx - (bottom + c.outside) / slope, -c.outside).To(cx + half, low).To(cx - small, mid)
                .To(cx + half, high).To(cx, 2f * mid - bottom).To(cx - half, high).To(cx + small, mid).To(cx - half, low)
                .EndShortOf(cx, bottom, ClosingGap);
        }

        /// <summary>A large, a small and another large diamond in a row, tip to tip.</summary>
        private static PatternResult DiamondsSideBySideWoven(Rng rng, PatternCanvas c)
        {
            float small = rng.Range(1.2f, 1.35f), half = 0.25f * c.w - 0.5f * small, slope = rng.Range(1.9f, 2.3f);
            float y = 0.5f * c.h, cx = 0.5f * c.w, tall = slope * half, tip = slope * small, right = c.w - half;
            return Shape(true).Start(half - (y - tall + c.outside) / slope, -c.outside).To(cx, y + tip).To(right, y - tall)
                .To(c.w, y).To(right, y + tall).To(cx, y - tip).To(half, y + tall).To(0f, y)
                .EndShortOf(half, y - tall, ClosingGap * 1.2f);
        }

        /// <summary>
        /// A rune: up through the knot, round the diamond above it, back through the knot, round the lower corner
        /// and up the centre line into the diamond.
        /// </summary>
        private static PatternResult Rune(Rng rng, PatternCanvas c)
        {
            float cx = 0.5f * c.w, slope = rng.Range(0.85f, 1f), half = rng.Range(3.6f, 4.4f);
            float rise = Math.Min(slope * half, 0.25f * c.h), bottom = 0.5f * (c.h - 4f * rise), knot = bottom + 2f * rise;
            half = rise / slope;
            return Shape(true).Start(-c.outside, knot - slope * (cx + c.outside)).To(cx + half, knot + rise).To(cx, knot + 2f * rise)
                .To(cx - half, knot + rise).To(cx + half, knot - rise).To(cx, bottom)
                .To(cx, knot + rise * rng.Range(0.8f, 1.05f));
        }

        /// <summary>One line that bounces between the sides of a rectangle until it has woven a lattice of diamonds.</summary>
        private static PatternResult Lattice(Rng rng, PatternCanvas c)
        {
            float w = rng.Range(0.92f, 1f) * c.w, h = rng.Range(0.88f, 1f) * c.h, x = 0.5f * (c.w - w), y = 0.5f * (c.h - h);
            float slope = h / w * 2f / 3f, lead = (y + c.outside) / slope;
            return Shape(true).Start(x + 0.25f * w - lead, -c.outside).To(x + w, y + 0.5f * h).To(x + 0.25f * w, y + h)
                .To(x, y + h * 5f / 6f).To(x + w, y + h / 6f).To(x + 0.75f * w, y).To(x, y + 0.5f * h)
                .To(x + 0.75f * w, y + h).To(x + w, y + h * 5f / 6f).To(x, y + h / 6f)
                .EndShortOf(x + 0.25f * w, y, ClosingGap);
        }

        /// <summary>A heart with a teardrop inside, drawn from the point at the bottom. Always upright.</summary>
        private static PatternResult Heart(Rng rng, PatternCanvas c)
        {
            float sx = rng.Range(0.94f, 1f), sy = rng.Range(1f, 1.15f), cx = 0.5f * c.w, y = 0.5f * (c.h - 11.4f * sy);
            var right = new[]
            {
                new Vec2(0f, 0.6f), new Vec2(2.3f, 3.1f), new Vec2(4f, 6.1f), new Vec2(4.35f, 8.4f), new Vec2(3.6f, 10.4f), new Vec2(2.3f, 11f),
                new Vec2(1.1f, 10.4f), new Vec2(0f, 8.8f), new Vec2(-1.2f, 6.9f), new Vec2(-1.1f, 5.4f), new Vec2(0f, 4.7f),
            };
            var knots = new List<Vec2> { new Vec2(cx - 2.4f, -c.outside) };
            foreach (Vec2 q in right) knots.Add(new Vec2(cx + q.x * sx, y + q.y * sy));
            List<Vec2> half = Smooth(knots, new Vec2(cx + 1.1f * sx, y + 5.4f * sy));
            // The halves must cross between corners, not in one, so only the last point may lie on the centre line.
            for (int i = half.Count - 2; i > 0; i--)
                if (Math.Abs(half[i].x - cx) < 0.01f) half.RemoveAt(i);
            var p = Mirrored(half, c, sharedMiddle: true);
            p.upright = true;
            return p;
        }

        /// <summary>A smooth curve through the given points (Catmull-Rom), with a straight first leg. It leaves the last point towards <paramref name="after"/>.</summary>
        private static List<Vec2> Smooth(List<Vec2> knots, Vec2 after)
        {
            const int steps = 7;
            var result = new List<Vec2> { knots[0], knots[1] };
            for (int i = 1; i < knots.Count - 1; i++)
            {
                Vec2 a = knots[i], b = knots[i + 1];
                Vec2 before = knots[i - 1], next = i < knots.Count - 2 ? knots[i + 2] : after;
                Vec2 da = (b - before) * 0.5f, db = (next - a) * 0.5f;
                for (int k = 1; k <= steps; k++)
                {
                    float t = k / (float)steps, t2 = t * t, t3 = t2 * t;
                    result.Add(a * (2f * t3 - 3f * t2 + 1f) + da * (t3 - 2f * t2 + t) + b * (3f * t2 - 2f * t3) + db * (t3 - t2));
                }
            }
            return result;
        }

        /// <summary>One tall arch or two side by side, with feet that spread outward. An exact mirror image.</summary>
        private static PatternResult Arch(Rng rng, PatternCanvas c)
        {
            float foot = rng.Range(0f, 0.12f) * c.h, knee = foot + rng.Range(1f, 2f), top = c.h - rng.Range(0f, 1.2f);
            var half = new List<Vec2>();
            if (rng.Chance(0.5f))
            {
                float x = rng.Range(1.8f, 2.8f);
                half.Add(new Vec2(-c.outside, foot)); half.Add(new Vec2(x, knee)); half.Add(new Vec2(x + rng.Range(-0.5f, 0.5f), top));
            }
            else
            {
                float x1 = rng.Range(1.2f, 1.5f), x2 = rng.Range(3.2f, 3.5f), drop = rng.Range(-0.5f, 0.5f);
                top = Math.Min(c.h - Math.Abs(drop), top);
                half.Add(new Vec2(-c.outside, foot)); half.Add(new Vec2(x1, knee)); half.Add(new Vec2(x1, top));
                half.Add(new Vec2(x2, top + drop)); half.Add(new Vec2(x2, knee + rng.Range(0f, 3f)));
            }
            return Mirrored(half, c);
        }

        /// <summary>
        /// A road from edge to edge whose second half mirrors the first. With <paramref name="sharedMiddle"/>, the
        /// last point lies on the centre line and belongs to both halves.
        /// </summary>
        private static PatternResult Mirrored(List<Vec2> half, PatternCanvas c, bool sharedMiddle = false)
        {
            var p = Shape(false);
            p.waypoints.AddRange(half);
            for (int i = half.Count - (sharedMiddle ? 2 : 1); i >= 0; i--) p.To(c.w - half[i].x, half[i].y);
            return p;
        }

        /// <summary>Parallel slanted runs from side to side.</summary>
        private static PatternResult Switchback(Rng rng, PatternCanvas c)
        {
            int runs = rng.Range(4, 7);
            float slope = (float)Math.Tan(rng.Range(12f, 26f) * MathUtil.Deg2Rad), y = c.h - rng.Range(0f, 0.5f);
            float finish = rng.Range(1.2f, 1.8f), gap = (y - slope * c.w - finish) / (runs - 1);
            var p = Shape(true).Start(-c.outside, y + slope * c.outside);
            for (int k = 0; k < runs; k++)
            {
                // Corners are a little irregular, but on the line of their run.
                float inset = rng.Range(0f, 0.9f), from = k == 0 ? -1f : rng.Range(0f, 0.9f);
                bool right = k % 2 == 0;
                if (k > 0)
                {
                    float start = right ? from : c.w - from;
                    p.To(start, y - slope * start);
                }
                float end = right ? c.w - inset : inset;
                p.To(end, y - slope * end);
                y -= gap;
            }
            Vec2 last = p.waypoints[p.waypoints.Count - 1];
            return p.To(last.x, Math.Max(0f, last.y - finish));
        }

        /// <summary>A curving road with four or five loop-de-loops.</summary>
        private static PatternResult Loops(Rng rng, PatternCanvas c, MapSettings s)
        {
            int loops = rng.Range(4, 6);
            var p = Shape(true).Start(rng.Range(0.1f, 0.9f) * c.w, c.h + c.outside);
            float heading = -90f;
            p.Forward(heading, c.outside + rng.Range(0.2f, 1f));
            for (int k = 0; k <= loops; k++)
            {
                bool placed = false;
                int count = p.waypoints.Count;
                float before = heading;
                for (int tries = 0; tries < 25 && !placed; tries++)
                {
                    p.waypoints.RemoveRange(count, p.waypoints.Count - count);
                    heading = before;
                    if (k > 0) Curve(p, ref heading, rng.Range(-100f, 100f), rng.Range(1.3f, 2.8f));
                    if (k == loops) p.Forward(heading, rng.Range(1f, 2f));
                    else
                    {
                        // Two straights that cross, joined by most of a circle that touches both.
                        float side = rng.Chance(0.5f) ? 1f : -1f, turn = rng.Range(235f, 295f), radius = rng.Range(0.85f, 1.35f);
                        float tail = radius / (float)Math.Tan(0.5f * (turn - 180f) * MathUtil.Deg2Rad), lead = rng.Range(0.6f, 1f);
                        p.Forward(heading, lead + tail);
                        Curve(p, ref heading, side * turn, radius);
                        p.Forward(heading, tail + lead);
                    }
                    placed = true;
                    for (int i = count; i < p.waypoints.Count && placed; i++) placed = c.Contains(p.waypoints[i]);
                    placed = placed && RoadShaper.ShapeSectionsClear(p.waypoints, s)
                        && RoadOutline.Underpasses(p.waypoints).Count == Math.Min(k + 1, loops);
                }
                if (!placed) return null;
            }
            float minX = c.w, maxX = 0f, minY = c.h, maxY = 0f;
            for (int i = 1; i < p.waypoints.Count; i++)
            {
                Vec2 q = p.waypoints[i];
                minX = Math.Min(minX, q.x); maxX = Math.Max(maxX, q.x); minY = Math.Min(minY, q.y); maxY = Math.Max(maxY, q.y);
            }
            return maxX - minX < 0.7f * c.w || maxY - minY < 0.8f * c.h ? null : p;
        }

        /// <summary>Adds an arc as short straight steps.</summary>
        private static void Curve(PatternResult p, ref float heading, float turn, float radius)
        {
            int steps = Math.Max(1, (int)Math.Ceiling(Math.Abs(turn) / CurveStep));
            float step = turn / steps, chord = 2f * radius * (float)Math.Sin(0.5f * Math.Abs(step) * MathUtil.Deg2Rad);
            for (int i = 0; i < steps; i++)
            {
                p.Forward(heading + 0.5f * step, chord);
                heading += step;
            }
        }
    }
}
