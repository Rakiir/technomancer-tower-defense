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

    /// <summary>A road layout as a chain of straight legs. All corners turn by the same angle.</summary>
    public sealed class PatternResult
    {
        public string name;
        public List<Vec2> waypoints = new List<Vec2>();
        /// <summary>True when the exit is an interior "core" rather than an edge.</summary>
        public bool exitIsInterior;
        /// <summary>True when the layout only makes sense this way up, so it must not be flipped.</summary>
        public bool upright;

        private Vec2 Last => waypoints[waypoints.Count - 1];

        public PatternResult Start(float x, float y) { waypoints.Add(new Vec2(x, y)); return this; }

        /// <summary>Adds a straight leg of the given heading (0 = right, 90 = up) and length.</summary>
        public PatternResult Forward(float heading, float length)
        {
            waypoints.Add(Last + Vec2.FromAngleDegrees(heading) * length);
            return this;
        }

        /// <summary>Adds a straight leg to the given point.</summary>
        public PatternResult To(float x, float y) { waypoints.Add(new Vec2(x, y)); return this; }

        /// <summary>Adds a straight leg towards the given point that ends some distance before it.</summary>
        public PatternResult EndShortOf(float x, float y, float distance)
        {
            var target = new Vec2(x, y);
            waypoints.Add(target - (target - Last).Normalized * distance);
            return this;
        }

        /// <summary>Adds a straight leg that ends at the given x.</summary>
        public PatternResult ToX(float heading, float x) => Forward(heading, (x - Last.x) / Vec2.FromAngleDegrees(heading).x);

        /// <summary>Adds a straight leg that ends at the given y.</summary>
        public PatternResult ToY(float heading, float y) => Forward(heading, (y - Last.y) / Vec2.FromAngleDegrees(heading).y);
    }

    /// <summary>
    /// Step 1 of the hybrid generator. A pattern decides in which direction the road turns at each corner;
    /// all corners share one turn angle. Leg lengths are then drawn at random until the road fits the field.
    /// Every road enters from the top; the generator mirrors and transposes the result.
    /// </summary>
    public static class RoadPatterns
    {
        private const float Right = 0f, Up = 90f, Left = 180f, Down = -90f;

        public static readonly string[] Names = { "Serpentine", "Spiral", "Staircase", "Loop", "Weave", "Meander" };

        /// <summary>
        /// How often each pattern (column, in the order of <see cref="Names"/>) is used with each turn angle (row, in
        /// the order of <see cref="RoadShaper.TurnAngles"/>). Tuned in reviews of 100 maps each. The shapes in
        /// <see cref="RoadShapes"/> have weights on the same scale.
        /// </summary>
        private static readonly int[,] StyleWeights =
        {
            { 0, 0, 0, 0, 0, 0 }, // 15: not used
            { 10, 0, 0, 0, 0, 0 }, // 30: only roads that do not cross themselves
            { 0, 0, 0, 0, 0, 0 }, // 45: not used
            { 0, 0, 0, 12, 8, 0 }, // 60
            { 10, 0, 0, 8, 12, 18 }, // 75
            { 4, 12, 8, 12, 24, 0 }, // 90
        };

        /// <summary>
        /// Draws a style according to the weights: a turn angle and a pattern, or angle 0 and one of the shapes.
        /// </summary>
        public static void ChooseStyle(Rng rng, out int angle, out int pattern)
        {
            int total = 0;
            foreach (int weight in StyleWeights) total += weight;
            foreach (int weight in RoadShapes.Weights) total += weight;
            int pick = rng.Range(0, total), cell = 0;
            angle = 0;
            for (pattern = 0; pattern < RoadShapes.Weights.Length; pattern++)
            {
                pick -= RoadShapes.Weights[pattern];
                if (pick < 0) return;
            }
            while (true)
            {
                angle = RoadShaper.TurnAngles[cell / Names.Length];
                pattern = cell % Names.Length;
                pick -= StyleWeights[cell / Names.Length, pattern];
                if (pick < 0) return;
                cell++;
            }
        }

        /// <summary>The corners of a road before its leg lengths are known.</summary>
        private sealed class Plan
        {
            public string name;
            /// <summary>One entry per corner: +1 turns left, -1 turns right.</summary>
            public readonly List<int> turns = new List<int>();
            /// <summary>Whether the leg after each corner is a long run rather than a short part of a bend.</summary>
            public readonly List<bool> runs = new List<bool>();
            /// <summary>Range of the run length, as a fraction of the field width.</summary>
            public float runMin = 0.35f, runMax = 0.9f;
            public bool mustCross;
            /// <summary>Draw every leg length independently instead of keeping bends and runs regular.</summary>
            public bool irregular;
            public bool mustNotCross;
            /// <summary>End inside the field instead of at an edge.</summary>
            public bool interiorExit;
            /// <summary>Shortest leg, as a multiple of the shortest one allowed.</summary>
            public float legScale = 1f;

            public Plan Bend(int count, int side)
            {
                for (int i = 0; i < count; i++) { turns.Add(side); runs.Add(i == count - 1); }
                return this;
            }
        }

        /// <summary>
        /// Draws a pattern with the given turn angle. Null when the pattern does not exist for this angle and
        /// turn range, or when no fitting road was found.
        /// </summary>
        public static PatternResult Create(int index, int angle, Rng rng, PatternCanvas c, MapSettings s)
        {
            for (int tries = 0; tries < 150; tries++)
            {
                PatternResult p;
                if (index == 1) p = Spiral(angle, rng, c, s);
                else
                {
                    Plan plan = CreatePlan(index, angle, rng, s);
                    p = plan == null ? null : Draw(plan, angle, rng, c, s);
                }
                if (p != null) return p;
            }
            return null;
        }

        private static Plan CreatePlan(int index, int angle, Rng rng, MapSettings s)
        {
            switch (index)
            {
                case 0: return Serpentine(angle, rng, s);
                case 2: return Staircase(angle, rng, s);
                case 3: return Loop(angle, rng, s);
                case 4: return Weave(angle, rng, s);
                default: return Meander(angle, rng, s);
            }
        }

        /// <summary>Runs across the field, joined by bends. The runs are level or descend at up to 45 degrees.</summary>
        private static Plan Serpentine(int angle, Rng rng, MapSettings s)
        {
            // A quarter bend takes the road from straight down to a run; a full bend reverses the run.
            int quarter = rng.Range(1, 90 / angle + 1);
            int slope = 90 - quarter * angle;
            if (slope > 45) return null;
            int count = rng.Range(s.minTurns, s.maxTurns + 1);
            count -= count % quarter;
            if (count < s.minTurns || count < 3 * quarter) return null;

            var p = new Plan { name = "Serpentine" };
            // Sloped runs are longer for the same width.
            float stretch = 1f / (float)Math.Cos(slope * MathUtil.Deg2Rad);
            p.runMin *= stretch; p.runMax *= stretch;
            p.Bend(quarter, 1);
            int side = -1;
            while (count - p.turns.Count >= 2 * quarter)
            {
                p.Bend(2 * quarter, side);
                side = -side;
            }
            // What is left over turns the last run back down.
            if (p.turns.Count < count) p.Bend(quarter, side);
            return p;
        }

        /// <summary>Steps down the field, changing sides now and then.</summary>
        private static Plan Staircase(int angle, Rng rng, MapSettings s)
        {
            if (angle < 60) return null; // shallow steps are just a straight road
            int count = rng.Range(s.minTurns, s.maxTurns + 1) & ~1;
            if (count < s.minTurns) return null;
            var p = new Plan { name = "Staircase", runMin = 0.2f, runMax = 0.55f };
            int side = 1, sameSide = rng.Range(1, 4);
            while (p.turns.Count < count)
            {
                p.turns.Add(side); p.runs.Add(true);
                p.turns.Add(-side); p.runs.Add(false);
                if (--sameSide > 0) continue;
                side = -side;
                sameSide = rng.Range(1, 4);
            }
            return p;
        }

        /// <summary>The road circles round and crosses itself, then wanders on to an edge.</summary>
        private static Plan Loop(int angle, Rng rng, MapSettings s)
        {
            int count = rng.Range(s.minTurns, s.maxTurns + 1);
            int circle = rng.Range((225 + angle - 1) / angle, 300 / angle + 1);
            if (circle > count) return null;
            var p = new Plan { name = "Loop", mustCross = true, irregular = angle >= 60 };
            p.Bend(circle, 1);
            int side = -1;
            while (p.turns.Count < count)
            {
                p.Bend(Math.Min(count - p.turns.Count, rng.Range(1, 180 / angle + 1)), side);
                side = -side;
            }
            return p;
        }

        /// <summary>A free-form road that crosses itself at least once.</summary>
        private static Plan Weave(int angle, Rng rng, MapSettings s)
        {
            var p = new Plan { name = "Weave", mustCross = true, irregular = true, legScale = angle == 75 ? 1.4f : 1f };
            int count = rng.Range(s.minTurns, s.maxTurns + 1), side = 1;
            for (int i = 0; i < count; i++)
            {
                // Mostly keep curving the same way, which produces loops rather than jitter.
                if (i > 0 && rng.Chance(0.28f)) side = -side;
                p.turns.Add(side);
                p.runs.Add(false);
            }
            return p;
        }

        /// <summary>A free-form road that does not cross itself and may end inside the field.</summary>
        private static Plan Meander(int angle, Rng rng, MapSettings s)
        {
            if (angle < 60) return null;
            var p = new Plan
            {
                name = "Meander", mustNotCross = true, irregular = true, legScale = 1.3f, interiorExit = rng.Chance(0.6f),
            };
            int count = rng.Range(s.minTurns, s.maxTurns + 1), side = 1, net = 0;
            for (int i = 0; i < count; i++)
            {
                if (rng.Chance(0.5f)) side = -side;
                // Turning further than this from straight down winds the road up.
                if (Math.Abs(net + side * angle) > 165) side = -side;
                net += side * angle;
                p.turns.Add(side);
                p.runs.Add(Math.Abs(net) > 45);
            }
            return p;
        }

        /// <summary>Chooses leg lengths for a plan, checking each leg against the road so far.</summary>
        private static PatternResult Draw(Plan plan, int angle, Rng rng, PatternCanvas c, MapSettings s)
        {
            var p = new PatternResult { name = plan.name };
            var pts = p.waypoints;
            float run = rng.Range(plan.runMin, plan.runMax) * c.w;
            float minLeg = RoadShaper.MinLeg(angle, s) * plan.legScale;
            float bend = minLeg * rng.Range(1f, 3.5f);
            float heading = Down, minX = 0f, maxX = 0f;
            int crossings = 0;
            // The sideways position is still open: only the width of the road matters until it is complete.
            p.Start(0f, c.h + c.outside).ToY(Down, rng.Range(0.65f, 0.97f) * c.h);
            float minY = pts[1].y, maxY = minY;
            for (int t = 0; t < plan.turns.Count - 1; t++)
            {
                heading += plan.turns[t] * angle;
                Vec2 from = pts[pts.Count - 1], dir = Vec2.FromAngleDegrees(heading);
                bool placed = false;
                for (int tries = 0; tries < 8 && !placed; tries++)
                {
                    float leg = plan.irregular
                        ? rng.Range(minLeg, (plan.runs[t] ? 0.8f : 0.5f) * c.w)
                        : Math.Max(minLeg, (plan.runs[t] ? run : bend) * rng.Range(0.85f, 1.15f));
                    Vec2 to = from + dir * leg;
                    if (to.y < 0f || to.y > c.h || Math.Max(maxX, to.x) - Math.Min(minX, to.x) > c.w) continue;
                    if (!Fits(pts, from, to, angle, s, ref crossings)) continue;
                    pts.Add(to);
                    minX = Math.Min(minX, to.x); maxX = Math.Max(maxX, to.x); minY = Math.Min(minY, to.y); maxY = Math.Max(maxY, to.y);
                    placed = true;
                }
                if (!placed) return null;
            }
            // Roads should use most of the field.
            if (maxX - minX < 0.65f * c.w || maxY - minY < 0.6f * c.h) return null;

            float shift = rng.Range(0f, c.w - (maxX - minX)) - minX;
            for (int i = 0; i < pts.Count; i++) pts[i] += new Vec2(shift, 0f);
            heading += plan.turns[plan.turns.Count - 1] * angle;
            Vec2 last = pts[pts.Count - 1];
            Vec2 exit;
            if (plan.interiorExit)
            {
                exit = last + Vec2.FromAngleDegrees(heading) * rng.Range(1.2f, 0.4f * c.w);
                if (!c.Contains(exit)) return null;
                p.exitIsInterior = true;
            }
            else if (!RayToOutside(last, Vec2.FromAngleDegrees(heading), c, out exit)) return null;
            if (!Fits(pts, last, exit, angle, s, ref crossings)) return null;
            pts.Add(exit);
            // Slanted ends lose a little more than this off screen; the validator measures the exact length.
            float length = -2f * MapGenerator.OffscreenDistance;
            for (int i = 1; i < pts.Count; i++) length += Vec2.Distance(pts[i - 1], pts[i]);
            if (length < s.minRoadLength || length > s.maxRoadLength) return null;
            if (plan.mustNotCross && crossings > 0) return null;
            return plan.mustCross && crossings == 0 ? null : p;
        }

        /// <summary>Whether a new leg may join the road; counts the crossings it adds.</summary>
        private static bool Fits(List<Vec2> pts, Vec2 from, Vec2 to, int angle, MapSettings s, ref int crossings)
        {
            int added = 0;
            for (int i = 0; i < pts.Count - RoadShaper.SeparateFrom(angle); i++)
            {
                if (!RoadShaper.LegsCompatible(pts[i], pts[i + 1], from, to, s, out bool crosses)) return false;
                if (crosses) added++;
            }
            if (crossings + added > s.maxCrossings) return false;
            crossings += added;
            return true;
        }

        /// <summary>
        /// Rectangular inward spiral that ends at an interior core. Each quarter turn is made of equal
        /// corners, so it needs an angle that divides 90.
        /// </summary>
        private static PatternResult Spiral(int angle, Rng rng, PatternCanvas c, MapSettings s)
        {
            if (90 % angle != 0) return null;
            int perCorner = 90 / angle;
            int corners = rng.Range(s.minTurns, s.maxTurns + 1) / perCorner;
            if (corners < 4 || corners > 8 || corners * perCorner < s.minTurns) return null;

            var p = new PatternResult { name = "Spiral", exitIsInterior = true };
            float l = rng.Range(0f, 0.05f) * c.w, r = rng.Range(0.95f, 1f) * c.w;
            float b = rng.Range(0f, 0.05f) * c.h, t = rng.Range(0.9f, 0.97f) * c.h;
            float gx = rng.Range(0.19f, 0.25f) * c.w, gy = rng.Range(0.14f, 0.2f) * c.h;
            var full = new PatternResult().Start(l, c.h + c.outside)
                .ToY(Down, b).ToX(Right, r).ToY(Up, t).ToX(Left, l + gx).ToY(Down, b + gy).ToX(Right, r - gx)
                .ToY(Up, t - gy).ToX(Left, l + 2f * gx).ToY(Down, MathUtil.Lerp(b + 2f * gy, t - gy - 1.5f, rng.NextFloat())).waypoints;
            // Fewer corners simply end the spiral earlier.
            full.RemoveRange(corners + 2, full.Count - corners - 2);

            float cut = RoadShaper.MinLeg(angle, s) * rng.Range(1f, 1.3f);
            p.waypoints.Add(full[0]);
            for (int i = 1; i <= corners; i++) RoundCorner(p, full[i - 1], full[i], perCorner, cut);
            p.waypoints.Add(full[corners + 1]);
            return p;
        }

        /// <summary>Replaces a square left-hand corner with equal turns joined by legs of the given length.</summary>
        private static void RoundCorner(PatternResult p, Vec2 before, Vec2 corner, int turns, float leg)
        {
            Vec2 dir = (corner - before).Normalized;
            float heading = dir.AngleDegrees, step = 90f / turns, along = 0f;
            for (int i = 1; i < turns; i++) along += leg * (float)Math.Cos(i * step * MathUtil.Deg2Rad);
            p.waypoints.Add(corner - dir * along);
            for (int i = 1; i < turns; i++) p.Forward(heading + i * step, leg);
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
