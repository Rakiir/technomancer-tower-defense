using Technomancer.Core;
using UnityEngine;

namespace Technomancer.Game
{
    /// <summary>Conversions between the engine-independent core types and Unity types.</summary>
    public static class Conv
    {
        public static Vector3 ToV3(this Vec2 v, float z = 0f) => new Vector3(v.x, v.y, z);
        public static Vector2 ToV2(this Vec2 v) => new Vector2(v.x, v.y);
        public static Vec2 ToVec2(this Vector2 v) => new Vec2(v.x, v.y);
        public static Vec2 ToVec2(this Vector3 v) => new Vec2(v.x, v.y);
        public static Color ToColor(this Rgba c) => new Color(c.r, c.g, c.b, c.a);
        public static Color WithAlpha(this Color c, float a) => new Color(c.r, c.g, c.b, a);
        public static Color Whiten(this Color c, float t) => Color.Lerp(c, new Color(1f, 1f, 1f, c.a), t);
    }

    /// <summary>Renderer sorting orders (all content is transparent and drawn back to front).</summary>
    public static class SortOrder
    {
        public const int Background = -100;
        public const int BackgroundDetail = -90;
        public const int RoadFill = -60;
        public const int Road = -55;
        public const int RoadFlow = -50;
        public const int Portal = -45;
        public const int BuildZone = -40;
        public const int Range = -30;
        public const int TowerBase = 0;
        public const int TowerHead = 2;
        public const int Enemy = 10;
        public const int EnemyBar = 12;
        public const int Projectile = 20;
        public const int Beam = 25;
        public const int Particles = 30;
        public const int Ghost = 40;

        public const int UiBase = 100;
    }

    public static class Layers
    {
        public const int UI = 5;
    }
}
