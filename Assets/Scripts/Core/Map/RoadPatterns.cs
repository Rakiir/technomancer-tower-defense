using System;
using System.Collections.Generic;

namespace Technomancer.Core
{
    /// <summary>
    /// The area a pattern is drawn in, in world units. The origin is the bottom-left limit for corners;
    /// <see cref="outside"/> is how far beyond the limits the off-screen road ends lie.
    /// </summary>
    public readonly struct PatternCanvas
    {
        public readonly float w, h, outside;

        public PatternCanvas(float w, float h, float outside)
        {
            this.w = w; this.h = h; this.outside = outside;
        }

        public PatternCanvas Transposed => new PatternCanvas(h, w, outside);
        public bool Contains(Vec2 p) => p.x >= -1e-3f && p.y >= -1e-3f && p.x <= w + 1e-3f && p.y <= h + 1e-3f;
    }

    /// <summary>A road layout as a chain of straight legs. Leg headings are multiples of 15 degrees.</summary>
    public sealed class PatternResult
    {
        public string name;
        public List<Vec2> waypoints = new List<Vec2>();
        /// <summary>True when the exit is an interior "core" rather than an edge.</summary>
        public bool exitIsInterior;
        /// <summary>Whether the layout tolerates being transposed (x/y swapped).</summary>
        public bool allowTranspose = true;

        private Vec2 Last => waypoints[waypoints.Count - 1];

        public PatternResult Start(float x, float y) { waypoints.Add(new Vec2(x, y)); return this; }

        /// <summary>Adds a straight leg of the given heading (0 = right, 90 = up) and length.</summary>
        public PatternResult Forward(float heading, float length)
        {
            waypoints.Add(Last + Vec2.FromAngleDegrees(heading) * length);
            return this;
        }

        /// <summary>Adds a straight leg that ends at the given x.</summary>
        public PatternResult ToX(float heading, float x) => Forward(heading, (x - Last.x) / Vec2.FromAngleDegrees(heading).x);

        /// <summary>Adds a straight leg that ends at the given y.</summary>
        public PatternResult ToY(float heading, float y) => Forward(heading, (y - Last.y) / Vec2.FromAngleDegrees(heading).y);
    }

    /// <summary>
    /// Step 1 of the hybrid generator: road layouts with randomised proportions. Every road enters from the
    /// top; the generator mirrors and transposes the result. Corners may be sharper than 90 degrees here,
    /// because the generator splits those into two. A factory returns null when its random choices do not fit.
    /// </summary>
    public static class RoadPatterns
    {
        private const float Right = 0f, Up = 90f, Left = 180f, Down = -90f;

        public static readonly string[] Names = { "Serpentine", "Zigzag", "Spiral", "Sweep", "Staircase", "Loop", "Weave" };

        public static PatternResult Create(int index, Rng rng, PatternCanvas c, MapSettings s)
        {
            // Proportions are drawn independently, so some draws do not fit; try a few more.
            for (int tries = 0; tries < 60; tries++)
            {
                PatternResult p = CreateOnce(index, rng, c, s);
                if (p != null) return p;
            }
            return null;
        }

        private static PatternResult CreateOnce(int index, Rng rng, PatternCanvas c, MapSettings s)
        {
            switch (index)
            {
                case 0: return Serpentine(rng, c, s);
                case 1: return Zigzag(rng, c, s);
                case 2: return Spiral(rng, c);
                case 3: return Sweep(rng, c, s);
                case 4: return Staircase(rng, c, s);
                case 5: return Loop(rng, c);
                default: return Weave(rng, c, s);
            }
        }

        /// <summary>S-curves: level or gently sloped runs connected by U-turns.</summary>
        public static PatternResult Serpentine(Rng rng, PatternCanvas c, MapSettings s)
        {
            var p = new PatternResult { name = "Serpentine" };
            int rows = rng.Range(3, 6);
            float left = rng.Range(0f, 0.12f) * c.w, right = rng.Range(0.88f, 1f) * c.w;
            var slopes = new float[rows];
            float runDrop = 0f;
            for (int r = 0; r < rows; r++)
            {
                slopes[r] = rng.Chance(0.35f) ? 15f : 0f;
                runDrop += (right - left) * (float)Math.Tan(slopes[r] * MathUtil.Deg2Rad);
            }
            float top = rng.Range(0.88f, 0.96f) * c.h, bottom = rng.Range(0.04f, 0.12f) * c.h;
            float gap = (top - bottom - runDrop) / (rows - 1);
            if (gap < s.minLegLength) return null;

            p.Start(left, c.h + c.outside).ToY(Down, top);
            for (int r = 0; r < rows; r++)
            {
                bool toRight = r % 2 == 0;
                bool last = r == rows - 1;
                float heading = toRight ? -slopes[r] : -180f + slopes[r];
                if (last && slopes[r] == 0f && rng.Chance(0.5f))
                    return p.ToX(heading, toRight ? c.w + c.outside : -c.outside); // leave through the side
                p.ToX(heading, toRight ? right : left);
                if (!last) p.Forward(Down, gap);
            }
            return p.ToY(Down, -c.outside);
        }

        /// <summary>Diagonal zigzag descending the field.</summary>
        public static PatternResult Zigzag(Rng rng, PatternCanvas c, MapSettings s)
        {
            var p = new PatternResult { name = "Zigzag", allowTranspose = false };
            int legs = rng.Range(3, 6);
            float y = rng.Range(0.88f, 0.96f) * c.h;
            float x = rng.Range(0f, 0.15f) * c.w;
            p.Start(x, c.h + c.outside).ToY(Down, y);
            for (int i = 0; i < legs; i++)
            {
                bool toRight = i % 2 == 0;
                float slope = 15f * rng.Range(1, 4);
                float inset = rng.Range(0f, 0.18f) * c.w;
                p.ToX(toRight ? -slope : -180f + slope, toRight ? c.w - inset : inset);
            }
            float end = p.waypoints[p.waypoints.Count - 1].y;
            if (end < 0f || end > 0.25f * c.h) return null;
            return p.ToY(Down, -c.outside);
        }

        /// <summary>Rectangular inward spiral that ends at an interior core.</summary>
        public static PatternResult Spiral(Rng rng, PatternCanvas c)
        {
            var p = new PatternResult { name = "Spiral", exitIsInterior = true, allowTranspose = false };
            float l = rng.Range(0f, 0.05f) * c.w, r = rng.Range(0.95f, 1f) * c.w;
            float b = rng.Range(0f, 0.05f) * c.h, t = rng.Range(0.9f, 0.97f) * c.h;
            float gx = rng.Range(0.19f, 0.25f) * c.w, gy = rng.Range(0.14f, 0.2f) * c.h;
            p.Start(l, c.h + c.outside).ToY(Down, b).ToX(Right, r).ToY(Up, t).ToX(Left, l + gx).ToY(Down, b + gy).ToX(Right, r - gx);
            float inner = t - gy;
            p.ToY(Up, inner).ToX(Left, l + 2f * gx);
            return p.ToY(Down, MathUtil.Lerp(b + 2f * gy, inner - 1.5f, rng.NextFloat()));
        }

        /// <summary>A few large bends, each made of many shallow turns.</summary>
        public static PatternResult Sweep(Rng rng, PatternCanvas c, MapSettings s)
        {
            var p = new PatternResult { name = "Sweep", allowTranspose = false };
            int bends = rng.Range(2, 4);
            float step = bends == 2 ? 30f : 45f;
            float slope = 15f * rng.Range(0, 2);
            p.Start(0f, c.h + c.outside).ToY(Down, rng.Range(0.9f, 0.98f) * c.h);
            float heading = Down;
            for (int i = 0; i <= bends; i++)
            {
                // Turn step by step until the road runs across the field.
                float across = i % 2 == 0 ? -slope : -180f + slope;
                float side = i % 2 == 0 ? 1f : -1f;
                while (Math.Abs(across - heading) > step + 0.1f)
                {
                    heading += side * step;
                    p.Forward(heading, s.minLegLength * rng.Range(1f, 1.9f));
                }
                heading = across;
                p.Forward(heading, rng.Range(0.25f, 0.8f) * c.w);
            }
            p.Forward(Down, 1f);
            // Shift the finished shape sideways into the field; the last leg then leaves at the bottom.
            float min = float.MaxValue, max = float.MinValue;
            foreach (var q in p.waypoints) { min = Math.Min(min, q.x); max = Math.Max(max, q.x); }
            float low = p.waypoints[p.waypoints.Count - 2].y;
            if (max - min > c.w || max - min < 0.65f * c.w || low < 0f || low > 0.3f * c.h) return null;
            float shift = rng.Range(0f, c.w - (max - min)) - min;
            for (int i = 0; i < p.waypoints.Count; i++) p.waypoints[i] += new Vec2(shift, 0f);
            p.waypoints.RemoveAt(p.waypoints.Count - 1);
            return p.ToY(Down, -c.outside);
        }

        /// <summary>Steps down the field, reversing direction whenever a side is reached.</summary>
        public static PatternResult Staircase(Rng rng, PatternCanvas c, MapSettings s)
        {
            var p = new PatternResult { name = "Staircase" };
            float x = rng.Range(0.05f, 0.4f) * c.w;
            float y = rng.Range(0.88f, 0.97f) * c.h;
            bool toRight = true;
            p.Start(x, c.h + c.outside).ToY(Down, y);
            int steps = rng.Range(4, 8);
            float bottom = rng.Range(0.03f, 0.1f) * c.h;
            var drops = new float[steps - 1];
            float total = 0f;
            for (int i = 0; i < drops.Length; i++) { drops[i] = rng.Range(0.8f, 1.25f); total += drops[i]; }
            for (int i = 0; i < steps; i++)
            {
                float room = toRight ? c.w - x : x;
                if (room < 0.25f * c.w) { toRight = !toRight; room = c.w - room; }
                x += (toRight ? 1f : -1f) * Math.Min(room, rng.Range(0.25f, 0.65f) * c.w);
                p.ToX(toRight ? Right : Left, x);
                if (i == steps - 1) break;
                y -= drops[i] / total * (p.waypoints[1].y - bottom);
                p.ToY(Down, y);
            }
            return p.ToY(Down, -c.outside);
        }

        /// <summary>The road circles back over itself once, then runs on across the lower field.</summary>
        public static PatternResult Loop(Rng rng, PatternCanvas c)
        {
            var p = new PatternResult { name = "Loop", allowTranspose = false };
            float stem = rng.Range(0.3f, 0.5f) * c.w;
            float cross = rng.Range(0.8f, 0.88f) * c.h;
            float turn = rng.Range(0.42f, 0.56f) * c.h;
            float far = rng.Range(0.85f, 1f) * c.w;
            float near = rng.Range(0f, 0.08f) * c.w;
            float low = rng.Range(0.18f, 0.28f) * c.h;
            // Down, round to the right and back across the stem...
            p.Start(stem, c.h + c.outside).ToY(Down, turn).ToX(Right, far).ToY(Up, cross).ToX(Left, near);
            // ...then down the side and along the bottom.
            p.ToY(Down, low);
            float slope = rng.Chance(0.5f) ? 15f : 0f;
            p.ToX(-slope, rng.Range(0.6f, 1f) * c.w);
            return p.ToY(Down, -c.outside);
        }

        /// <summary>
        /// A free-form road that crosses itself at least once. Legs are added one at a time, and each one is
        /// checked against the road so far.
        /// </summary>
        public static PatternResult Weave(Rng rng, PatternCanvas c, MapSettings s)
        {
            var p = new PatternResult { name = "Weave" };
            int turns = rng.Range(s.minTurns, s.maxTurns + 1);
            float heading = Down, side = rng.Sign();
            p.Start(rng.Range(0.1f, 0.9f) * c.w, c.h + c.outside).ToY(Down, rng.Range(0.7f, 0.95f) * c.h);
            int crossings = 0;
            for (int t = 1; t <= turns; t++)
                if (!AddWeaveLeg(p, rng, c, s, t == turns, ref heading, ref side, ref crossings)) return null;
            if (crossings == 0) return null;

            float minX = c.w, maxX = 0f, minY = c.h, maxY = 0f;
            for (int i = 1; i < p.waypoints.Count - 1; i++)
            {
                Vec2 q = p.waypoints[i];
                minX = Math.Min(minX, q.x); maxX = Math.Max(maxX, q.x);
                minY = Math.Min(minY, q.y); maxY = Math.Max(maxY, q.y);
            }
            return maxX - minX >= 0.7f * c.w && maxY - minY >= 0.7f * c.h ? p : null;
        }

        private static bool AddWeaveLeg(PatternResult p, Rng rng, PatternCanvas c, MapSettings s, bool last,
            ref float heading, ref float side, ref int crossings)
        {
            var pts = p.waypoints;
            Vec2 from = pts[pts.Count - 1];
            for (int tries = 0; tries < 14; tries++)
            {
                // Mostly keep curving the same way, which produces loops rather than jitter.
                float newSide = rng.Chance(0.72f) ? side : -side;
                float newHeading = heading + newSide * RoadShaper.AngleStep * rng.Range(1, RoadShaper.MaxTurnAngle / RoadShaper.AngleStep + 1);
                Vec2 dir = Vec2.FromAngleDegrees(newHeading);
                Vec2 to;
                if (last)
                {
                    if (!RayToOutside(from, dir, c, out to)) continue;
                }
                else
                {
                    to = from + dir * rng.Range(s.minLegLength, 0.6f * c.w);
                    if (!c.Contains(to)) continue;
                }
                int added = 0;
                bool fits = true;
                for (int i = 0; i < pts.Count - 2 && fits; i++)
                {
                    fits = RoadShaper.LegsCompatible(pts[i], pts[i + 1], from, to, s, out bool crosses);
                    if (crosses) added++;
                }
                if (!fits || crossings + added > s.maxCrossings) continue;
                crossings += added;
                heading = newHeading;
                side = newSide;
                pts.Add(to);
                return true;
            }
            return false;
        }

        /// <summary>Extends a ray to the off-screen edge it faces. False when it would leave at a shallow angle.</summary>
        private static bool RayToOutside(Vec2 from, Vec2 dir, PatternCanvas c, out Vec2 to)
        {
            bool vertical = Math.Abs(dir.y) >= Math.Abs(dir.x) - 1e-4f;
            float distance = vertical
                ? ((dir.y > 0f ? c.h + c.outside : -c.outside) - from.y) / dir.y
                : ((dir.x > 0f ? c.w + c.outside : -c.outside) - from.x) / dir.x;
            to = from + dir * distance;
            // It must not drift over a neighbouring edge first.
            return vertical ? to.x >= 0f && to.x <= c.w : to.y >= 0f && to.y <= c.h;
        }
    }
}
