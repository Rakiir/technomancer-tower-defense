using System;
using System.Collections.Generic;

namespace Technomancer.Core
{
    /// <summary>
    /// Hand-designed road shapes: symmetrical figures and loop-de-loops. Unlike <see cref="RoadPatterns"/> they mix
    /// turn angles, may curve, and may have fewer or more corners than the turn limits. Proportions are random.
    /// </summary>
    public static class RoadShapes
    {
        public static readonly string[] Names = { "Loops", "Twist", "Hourglass", "Cross", "Arch", "Switchback" };
        /// <summary>How often each shape is used, on the same scale as the pattern weights.</summary>
        public static readonly int[] Weights = { 6, 3, 3, 2, 2, 2 };

        private const float CurveStep = 15f;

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
                case 2: return rng.Chance(0.5f) ? HourglassOutline(rng, c) : HourglassCrossed(rng, c);
                case 3: return Cross(rng, c);
                case 4: return Arch(rng, c);
                default: return Switchback(rng, c);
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

        /// <summary>The outline of an hourglass, open at the top.</summary>
        private static PatternResult HourglassOutline(Rng rng, PatternCanvas c)
        {
            float outer = rng.Range(0f, 0.6f), waist = rng.Range(2.2f, 3.1f), neck = rng.Range(1.8f, 3f);
            float tilt = rng.Range(-0.6f, 0.6f), y1 = c.h - rng.Range(1.3f, 2.2f), bottom = rng.Range(0f, 0.5f);
            float y2 = rng.Range(0.6f, 0.68f) * c.h, y3 = rng.Range(0.3f, 0.38f) * c.h, lean = rng.Range(-0.4f, 0.4f);
            var left = new List<Vec2>
            {
                new Vec2(neck, y1), new Vec2(outer, y1 - Math.Abs(tilt)), new Vec2(outer, y2 + tilt), new Vec2(waist, y2),
                new Vec2(waist + lean, y3), new Vec2(outer, y3 - tilt), new Vec2(outer + rng.Range(0f, 0.8f), bottom),
            };
            var p = Shape(true).Start(neck, c.h + c.outside);
            foreach (Vec2 q in left) p.To(q.x, q.y);
            for (int i = left.Count - 1; i >= 0; i--) p.To(c.w - left[i].x, left[i].y);
            return p.To(c.w - neck, Math.Min(c.h, y1 + rng.Range(1.2f, 1.8f)));
        }

        /// <summary>An hourglass drawn with two crossing diagonals. It ends inside the upper half.</summary>
        private static PatternResult HourglassCrossed(Rng rng, PatternCanvas c)
        {
            float x = rng.Range(0f, 0.9f), top = c.h - rng.Range(0.6f, 1.6f), bottom = rng.Range(0f, 0.8f);
            float middle = 0.5f * (top + bottom);
            return Shape(true).Start(x, c.h + c.outside).To(x, top).To(c.w - x, bottom).To(x, bottom).To(c.w - x, top)
                .To(0.5f * c.w, top).To(0.5f * c.w, middle + rng.Range(2.2f, 3f));
        }

        /// <summary>The outline of an X, open at the end of one arm, where the road enters and ends.</summary>
        private static PatternResult Cross(Rng rng, PatternCanvas c)
        {
            float half = rng.Range(1.1f, 1.4f), angle = rng.Range(46f, 58f) * MathUtil.Deg2Rad;
            float cos = (float)Math.Cos(angle), sin = (float)Math.Sin(angle);
            float reach = Math.Min((0.5f * c.w - half * sin) / cos, (0.5f * c.h - half * cos) / sin) * rng.Range(0.94f, 1f);
            // Corners in the upper right quarter: the two ends of the arm and the notches beside it.
            var a = new Vec2(reach * cos - half * sin, reach * sin + half * cos);
            var b = new Vec2(reach * cos + half * sin, reach * sin - half * cos);
            float notchX = half / sin, notchY = half / cos, cx = 0.5f * c.w, cy = 0.5f * c.h;
            float toLeft = (cx - a.x + c.outside) / cos, toTop = (cy - a.y + c.outside) / sin, lead = Math.Min(toLeft, toTop);
            return Shape(true).Start(cx - a.x - lead * cos, cy + a.y + lead * sin)
                .To(cx, cy + notchY).To(cx + a.x, cy + a.y).To(cx + b.x, cy + b.y)
                .To(cx + notchX, cy).To(cx + b.x, cy - b.y).To(cx + a.x, cy - a.y)
                .To(cx, cy - notchY).To(cx - a.x, cy - a.y).To(cx - b.x, cy - b.y)
                .To(cx - notchX, cy).To(cx - b.x, cy + b.y);
        }

        /// <summary>One tall arch or two side by side, with feet that spread outward.</summary>
        private static PatternResult Arch(Rng rng, PatternCanvas c)
        {
            float foot = rng.Range(0f, 0.12f) * c.h, knee = foot + rng.Range(1f, 2f), top = c.h - rng.Range(0f, 1.2f);
            float drop = rng.Range(-0.5f, 0.5f);
            if (rng.Chance(0.5f))
            {
                float x = rng.Range(1.8f, 2.8f), lean = rng.Range(-0.5f, 0.5f);
                return Shape(true).Start(-c.outside, foot).To(x, knee).To(x + lean, top).To(c.w - x - lean, top)
                    .To(c.w - x, knee).To(c.w, foot);
            }
            float x1 = rng.Range(1.2f, 1.5f), x2 = rng.Range(3.2f, 3.5f), dip = knee + rng.Range(0f, 3f);
            top = Math.Min(c.h - Math.Abs(drop), top);
            return Shape(true).Start(-c.outside, foot).To(x1, knee).To(x1, top).To(x2, top + drop).To(x2, dip)
                .To(c.w - x2, dip).To(c.w - x2, top + drop).To(c.w - x1, top).To(c.w - x1, knee).To(c.w, foot);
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

        /// <summary>A curving road with three to six loop-de-loops.</summary>
        private static PatternResult Loops(Rng rng, PatternCanvas c, MapSettings s)
        {
            int loops = rng.Range(3, 7);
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
            return maxX - minX < 0.7f * c.w || maxY - minY < 0.75f * c.h ? null : p;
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
