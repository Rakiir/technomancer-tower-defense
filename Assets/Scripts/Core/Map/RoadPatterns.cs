using System;
using System.Collections.Generic;

namespace Technomancer.Core
{
    public enum CornerStyle
    {
        /// <summary>Straight segments joined by rounded fillets.</summary>
        Fillet = 0,
        /// <summary>Catmull-Rom spline through the waypoints (sweeping curves).</summary>
        Spline = 1,
    }

    /// <summary>A road layout template expressed in unit coordinates (0..1 inside the field).</summary>
    public sealed class PatternResult
    {
        public string name;
        public List<Vec2> waypoints = new List<Vec2>();
        public CornerStyle cornerStyle = CornerStyle.Fillet;
        /// <summary>True when the exit is an interior "core" rather than an edge.</summary>
        public bool exitIsInterior;
        /// <summary>Whether the layout tolerates being transposed (x/y swapped).</summary>
        public bool allowTranspose = true;
    }

    /// <summary>
    /// Step 1 and part of step 2 of the hybrid generator: predefined layouts whose proportions are
    /// randomised. Entrance/exit points sit just outside the unit square so enemies enter off screen.
    /// </summary>
    public static class RoadPatterns
    {
        public const float Outside = 1.07f;
        public const float OutsideLow = -0.07f;

        public delegate PatternResult PatternFactory(Rng rng);

        public static readonly string[] Names = { "Serpentine", "Zigzag", "Spiral", "Sweep", "Staircase", "Loop" };

        public static PatternResult Create(int index, Rng rng)
        {
            switch (index)
            {
                case 0: return Serpentine(rng);
                case 1: return Zigzag(rng);
                case 2: return Spiral(rng);
                case 3: return Sweep(rng);
                case 4: return Staircase(rng);
                default: return Loop(rng);
            }
        }

        /// <summary>S-curves: horizontal runs connected by U-turns.</summary>
        public static PatternResult Serpentine(Rng rng)
        {
            var p = new PatternResult { name = "Serpentine" };
            int rows = rng.Range(3, 5);
            float left = rng.Range(0.0f, 0.1f);
            float right = rng.Range(0.9f, 1.0f);
            float top = rng.Range(0.84f, 0.92f);
            float bottom = rng.Range(0.08f, 0.16f);
            bool startLeft = rng.Chance(0.5f);
            float x0 = startLeft ? left : right;
            p.waypoints.Add(new Vec2(x0, Outside));
            for (int r = 0; r < rows; r++)
            {
                float y = MathUtil.Lerp(top, bottom, rows == 1 ? 0f : r / (float)(rows - 1));
                bool fromLeft = (r % 2 == 0) == startLeft;
                p.waypoints.Add(new Vec2(fromLeft ? left : right, y));
                p.waypoints.Add(new Vec2(fromLeft ? right : left, y));
            }
            Vec2 lastPt = p.waypoints[p.waypoints.Count - 1];
            if (rng.Chance(0.5f))
                p.waypoints.Add(new Vec2(lastPt.x, OutsideLow));
            else
            {
                // Exit through the side the last run is heading to.
                p.waypoints[p.waypoints.Count - 1] = new Vec2(lastPt.x < 0.5f ? OutsideLow : Outside, lastPt.y);
            }
            return p;
        }

        /// <summary>Diagonal zigzag descending the field.</summary>
        public static PatternResult Zigzag(Rng rng)
        {
            var p = new PatternResult { name = "Zigzag", allowTranspose = false };
            int legs = rng.Range(3, 6);
            float left = rng.Range(0.0f, 0.08f);
            float right = rng.Range(0.92f, 1.0f);
            float top = rng.Range(0.88f, 0.96f);
            float bottom = rng.Range(0.04f, 0.12f);
            bool startLeft = rng.Chance(0.5f);
            p.waypoints.Add(new Vec2(startLeft ? left : right, Outside));
            for (int i = 0; i <= legs; i++)
            {
                float y = MathUtil.Lerp(top, bottom, i / (float)legs);
                bool isLeft = (i % 2 == 0) == startLeft;
                // Alternate between wall points and slightly inset points for a less regular look.
                float x = isLeft ? left + rng.Range(0f, 0.06f) : right - rng.Range(0f, 0.06f);
                p.waypoints.Add(new Vec2(x, y));
            }
            Vec2 lastPt = p.waypoints[p.waypoints.Count - 1];
            p.waypoints.Add(new Vec2(lastPt.x, OutsideLow));
            return p;
        }

        /// <summary>Rectangular inward spiral that ends at an interior core.</summary>
        public static PatternResult Spiral(Rng rng)
        {
            var p = new PatternResult { name = "Spiral", exitIsInterior = true, allowTranspose = false };
            float l = rng.Range(0.0f, 0.06f);
            float r = rng.Range(0.94f, 1.0f);
            float b = rng.Range(0.0f, 0.06f);
            float t = rng.Range(0.88f, 0.95f);
            float gx = rng.Range(0.33f, 0.37f);
            float gy = rng.Range(0.22f, 0.26f);
            p.waypoints.Add(new Vec2(l, Outside));
            p.waypoints.Add(new Vec2(l, b));
            p.waypoints.Add(new Vec2(r, b));
            p.waypoints.Add(new Vec2(r, t));
            p.waypoints.Add(new Vec2(l + gx, t));
            p.waypoints.Add(new Vec2(l + gx, b + gy));
            p.waypoints.Add(new Vec2(r - gx * 0.55f, b + gy));
            p.waypoints.Add(new Vec2(r - gx * 0.55f, MathUtil.Lerp(b + gy, t - gy, rng.Range(0.75f, 1f))));
            return p;
        }

        /// <summary>A few large sweeping turns (spline).</summary>
        public static PatternResult Sweep(Rng rng)
        {
            var p = new PatternResult { name = "Sweep", cornerStyle = CornerStyle.Spline, allowTranspose = false };
            int bends = rng.Range(3, 5);
            float startX = rng.Range(0.3f, 0.7f);
            p.waypoints.Add(new Vec2(startX, Outside));
            p.waypoints.Add(new Vec2(startX, 0.9f));
            bool left = rng.Chance(0.5f);
            for (int i = 0; i < bends; i++)
            {
                float y = MathUtil.Lerp(0.74f, 0.12f, bends == 1 ? 0f : i / (float)(bends - 1));
                float x = left ? rng.Range(0.0f, 0.12f) : rng.Range(0.88f, 1.0f);
                p.waypoints.Add(new Vec2(x, y));
                left = !left;
            }
            Vec2 lastPt = p.waypoints[p.waypoints.Count - 1];
            float exitX = lastPt.x < 0.5f ? rng.Range(0.55f, 0.8f) : rng.Range(0.2f, 0.45f);
            p.waypoints.Add(new Vec2(exitX, 0.0f));
            p.waypoints.Add(new Vec2(exitX, OutsideLow));
            return p;
        }

        /// <summary>Orthogonal random walk with many consecutive turns.</summary>
        public static PatternResult Staircase(Rng rng)
        {
            var p = new PatternResult { name = "Staircase" };
            float x = rng.Range(0.1f, 0.9f);
            float y = 1f;
            p.waypoints.Add(new Vec2(x, Outside));
            int steps = rng.Range(4, 7);
            float dy = 0.9f / (steps + 0.5f);
            for (int i = 0; i < steps; i++)
            {
                y -= dy * rng.Range(0.85f, 1.1f);
                if (y < 0.08f) y = 0.08f;
                p.waypoints.Add(new Vec2(x, y));
                // Horizontal run: at least 0.4 of the field width, alternating preference.
                float target;
                if (x > 0.5f) target = rng.Range(0.0f, Math.Max(0.0f, x - 0.4f) + 0.0001f);
                else target = rng.Range(Math.Min(1.0f, x + 0.4f), 1.0f);
                x = target;
                p.waypoints.Add(new Vec2(x, y));
            }
            p.waypoints.Add(new Vec2(x, OutsideLow));
            return p;
        }

        /// <summary>A loop-like bulb: the road wraps around a central area without crossing itself.</summary>
        public static PatternResult Loop(Rng rng)
        {
            var p = new PatternResult { name = "Loop", allowTranspose = false };
            float stemX = rng.Range(0.4f, 0.55f);
            float neckY = rng.Range(0.58f, 0.66f);
            float l = rng.Range(0.0f, 0.06f);
            float r = rng.Range(0.94f, 1.0f);
            float b = rng.Range(0.02f, 0.1f);
            float sideY = rng.Range(0.36f, 0.46f);
            p.waypoints.Add(new Vec2(stemX, Outside));
            p.waypoints.Add(new Vec2(stemX, neckY));
            p.waypoints.Add(new Vec2(l, sideY));
            p.waypoints.Add(new Vec2(l, b));
            p.waypoints.Add(new Vec2(r, b));
            p.waypoints.Add(new Vec2(r, sideY));
            if (rng.Chance(0.5f))
            {
                float upY = rng.Range(0.76f, 0.88f);
                p.waypoints.Add(new Vec2(r, upY));
                p.waypoints.Add(new Vec2(Outside, upY));
            }
            else
            {
                p.waypoints.Add(new Vec2(r, Outside));
            }
            return p;
        }
    }
}
