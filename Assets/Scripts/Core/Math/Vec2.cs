using System;

namespace Technomancer.Core
{
    /// <summary>
    /// Minimal 2D vector used by the engine-independent simulation.
    /// The Unity layer converts to/from UnityEngine.Vector2 at the boundary.
    /// </summary>
    [Serializable]
    public struct Vec2 : IEquatable<Vec2>
    {
        public float x;
        public float y;

        public Vec2(float x, float y)
        {
            this.x = x;
            this.y = y;
        }

        public static readonly Vec2 Zero = new Vec2(0f, 0f);
        public static readonly Vec2 One = new Vec2(1f, 1f);
        public static readonly Vec2 Up = new Vec2(0f, 1f);
        public static readonly Vec2 Right = new Vec2(1f, 0f);

        public float SqrMagnitude => x * x + y * y;
        public float Magnitude => (float)Math.Sqrt(x * x + y * y);

        public Vec2 Normalized
        {
            get
            {
                float m = Magnitude;
                return m > 1e-6f ? new Vec2(x / m, y / m) : Zero;
            }
        }

        /// <summary>Counter-clockwise perpendicular.</summary>
        public Vec2 Perp => new Vec2(-y, x);

        public float AngleDegrees => (float)(Math.Atan2(y, x) * (180.0 / Math.PI));

        public static Vec2 operator +(Vec2 a, Vec2 b) => new Vec2(a.x + b.x, a.y + b.y);
        public static Vec2 operator -(Vec2 a, Vec2 b) => new Vec2(a.x - b.x, a.y - b.y);
        public static Vec2 operator -(Vec2 a) => new Vec2(-a.x, -a.y);
        public static Vec2 operator *(Vec2 a, float s) => new Vec2(a.x * s, a.y * s);
        public static Vec2 operator *(float s, Vec2 a) => new Vec2(a.x * s, a.y * s);
        public static Vec2 operator /(Vec2 a, float s) => new Vec2(a.x / s, a.y / s);
        public static bool operator ==(Vec2 a, Vec2 b) => a.x == b.x && a.y == b.y;
        public static bool operator !=(Vec2 a, Vec2 b) => !(a == b);

        public static float Dot(Vec2 a, Vec2 b) => a.x * b.x + a.y * b.y;
        public static float Cross(Vec2 a, Vec2 b) => a.x * b.y - a.y * b.x;
        public static float Distance(Vec2 a, Vec2 b) => (a - b).Magnitude;
        public static float SqrDistance(Vec2 a, Vec2 b) => (a - b).SqrMagnitude;
        public static Vec2 Lerp(Vec2 a, Vec2 b, float t) => new Vec2(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t);

        public static Vec2 FromAngleDegrees(float degrees)
        {
            double r = degrees * (Math.PI / 180.0);
            return new Vec2((float)Math.Cos(r), (float)Math.Sin(r));
        }

        public Vec2 Rotated(float degrees)
        {
            double r = degrees * (Math.PI / 180.0);
            float c = (float)Math.Cos(r), s = (float)Math.Sin(r);
            return new Vec2(x * c - y * s, x * s + y * c);
        }

        public bool Equals(Vec2 other) => this == other;
        public override bool Equals(object obj) => obj is Vec2 v && this == v;
        public override int GetHashCode() => x.GetHashCode() * 397 ^ y.GetHashCode();
        public override string ToString() => "(" + x.ToString("0.###") + ", " + y.ToString("0.###") + ")";
    }

    /// <summary>Axis-aligned rectangle.</summary>
    [Serializable]
    public struct Rect2
    {
        public float xMin, yMin, xMax, yMax;

        public Rect2(float xMin, float yMin, float xMax, float yMax)
        {
            this.xMin = xMin; this.yMin = yMin; this.xMax = xMax; this.yMax = yMax;
        }

        public float Width => xMax - xMin;
        public float Height => yMax - yMin;
        public Vec2 Center => new Vec2((xMin + xMax) * 0.5f, (yMin + yMax) * 0.5f);

        public bool Contains(Vec2 p) => p.x >= xMin && p.x <= xMax && p.y >= yMin && p.y <= yMax;

        public Rect2 Inset(float d) => new Rect2(xMin + d, yMin + d, xMax - d, yMax - d);
    }
}
