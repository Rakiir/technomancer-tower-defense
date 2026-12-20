using System;
using System.Collections.Generic;

namespace Technomancer.Core
{
    /// <summary>A polyline in local shape space.</summary>
    public sealed class ShapeStroke
    {
        public readonly List<Vec2> points = new List<Vec2>();
        public bool closed;
        /// <summary>Relative line width multiplier.</summary>
        public float width = 1f;
        /// <summary>Blend toward white for highlight strokes (0..1).</summary>
        public float whiteness;
    }

    /// <summary>A filled disc (glowing core).</summary>
    public struct ShapeDisc
    {
        public Vec2 center;
        public float radius;
        public float alpha;
    }

    /// <summary>Vector artwork described as strokes and glowing discs.</summary>
    public sealed class ShapeDef
    {
        public readonly List<ShapeStroke> strokes = new List<ShapeStroke>();
        public readonly List<ShapeDisc> discs = new List<ShapeDisc>();

        public ShapeDef Polygon(int sides, float radius, float rotationDeg = 0f, float width = 1f, float whiteness = 0f, Vec2 offset = default(Vec2))
        {
            var s = new ShapeStroke { closed = true, width = width, whiteness = whiteness };
            for (int i = 0; i < sides; i++)
                s.points.Add(offset + Vec2.FromAngleDegrees(rotationDeg + 360f * i / sides) * radius);
            strokes.Add(s);
            return this;
        }

        public ShapeDef Circle(float radius, float width = 1f, float whiteness = 0f, int segments = 40, Vec2 offset = default(Vec2))
            => Polygon(segments, radius, 0f, width, whiteness, offset);

        public ShapeDef Line(Vec2 a, Vec2 b, float width = 1f, float whiteness = 0f)
        {
            var s = new ShapeStroke { closed = false, width = width, whiteness = whiteness };
            s.points.Add(a);
            s.points.Add(b);
            strokes.Add(s);
            return this;
        }

        public ShapeDef Path(bool closed, float width, float whiteness, params Vec2[] pts)
        {
            var s = new ShapeStroke { closed = closed, width = width, whiteness = whiteness };
            s.points.AddRange(pts);
            strokes.Add(s);
            return this;
        }

        public ShapeDef Disc(float radius, float alpha = 0.9f, Vec2 center = default(Vec2))
        {
            discs.Add(new ShapeDisc { center = center, radius = radius, alpha = alpha });
            return this;
        }

        /// <summary>Ring of small tick marks / glyph dashes (summoning circle detail).</summary>
        public ShapeDef Ticks(int count, float inner, float outer, float width = 0.7f, float rotationDeg = 0f)
        {
            for (int i = 0; i < count; i++)
            {
                Vec2 d = Vec2.FromAngleDegrees(rotationDeg + 360f * i / count);
                Line(d * inner, d * outer, width);
            }
            return this;
        }
    }

    public enum ShapeId
    {
        // Enemies
        EnemyStandard, EnemyScout, EnemyTank, EnemyArmored,
        // Tower bases and heads
        TowerBase, TowerGlyphRing,
        HeadRailgun, HeadMachineGun, HeadBurst, HeadThumper, HeadLaser, HeadSniper,
        // Specialisation emblems (orbiting markers)
        EmblemPathA, EmblemPathB,
        // Projectiles
        ProjRailgun, ProjMachineGun, ProjBurst, ProjSniper,
        // World
        PortalEntrance, PortalExit, Chevron, Ring, RingThin, Disc, Hexagram, Square,
        // Icons
        IconLives, IconCredits, IconWave, IconPause, IconPlay, IconSpeed, IconClose, IconCheck, IconSell, IconTarget,
    }

    /// <summary>
    /// All vector artwork of the game, defined procedurally (unit-ish scale, +X = forward).
    /// The Unity layer converts these into neon meshes.
    /// </summary>
    public static class ShapeLibrary
    {
        private static readonly Dictionary<ShapeId, ShapeDef> Cache = new Dictionary<ShapeId, ShapeDef>();

        public static ShapeDef Get(ShapeId id)
        {
            if (!Cache.TryGetValue(id, out var def))
            {
                def = Build(id);
                Cache[id] = def;
            }
            return def;
        }

        public static ShapeId ForEnemy(EnemyType t)
        {
            switch (t)
            {
                case EnemyType.Standard: return ShapeId.EnemyStandard;
                case EnemyType.Scout: return ShapeId.EnemyScout;
                case EnemyType.Tank: return ShapeId.EnemyTank;
                default: return ShapeId.EnemyArmored;
            }
        }

        public static ShapeId HeadFor(TowerType t)
        {
            switch (t)
            {
                case TowerType.Railgun: return ShapeId.HeadRailgun;
                case TowerType.MachineGun: return ShapeId.HeadMachineGun;
                case TowerType.Burst: return ShapeId.HeadBurst;
                case TowerType.Thumper: return ShapeId.HeadThumper;
                case TowerType.Laser: return ShapeId.HeadLaser;
                default: return ShapeId.HeadSniper;
            }
        }

        public static ShapeId ProjectileFor(TowerType t)
        {
            switch (t)
            {
                case TowerType.Railgun: return ShapeId.ProjRailgun;
                case TowerType.Burst: return ShapeId.ProjBurst;
                case TowerType.Sniper: return ShapeId.ProjSniper;
                default: return ShapeId.ProjMachineGun;
            }
        }

        private static Vec2 V(float x, float y) => new Vec2(x, y);

        private static ShapeDef Build(ShapeId id)
        {
            var d = new ShapeDef();
            switch (id)
            {
                // ---------------------------------------------------------- Enemies (radius ~1)
                case ShapeId.EnemyStandard: // square drone with inner square
                    d.Polygon(4, 1f, 45f, 1.2f);
                    d.Polygon(4, 0.5f, 0f, 0.8f, 0.3f);
                    d.Disc(0.28f, 0.8f);
                    break;
                case ShapeId.EnemyScout: // forward-pointing dart
                    d.Path(true, 1.2f, 0f, V(1.1f, 0f), V(-0.8f, 0.75f), V(-0.35f, 0f), V(-0.8f, -0.75f));
                    d.Line(V(-0.2f, 0f), V(0.55f, 0f), 0.8f, 0.4f);
                    d.Disc(0.18f, 0.8f, V(0.2f, 0f));
                    break;
                case ShapeId.EnemyTank: // heavy double hexagon
                    d.Polygon(6, 1f, 0f, 1.5f);
                    d.Polygon(6, 0.7f, 30f, 1f);
                    d.Polygon(6, 0.35f, 0f, 0.8f, 0.3f);
                    d.Disc(0.25f, 0.85f);
                    break;
                case ShapeId.EnemyArmored: // octagon shell with armour plates
                    d.Polygon(8, 1f, 22.5f, 1.4f);
                    d.Polygon(8, 0.8f, 22.5f, 0.8f);
                    for (int i = 0; i < 4; i++)
                    {
                        Vec2 dir = Vec2.FromAngleDegrees(45f + i * 90f);
                        Vec2 side = dir.Perp;
                        d.Line(dir * 0.45f + side * 0.22f, dir * 0.45f - side * 0.22f, 1.1f, 0.2f);
                    }
                    d.Disc(0.2f, 0.85f);
                    break;

                // ---------------------------------------------------------- Towers (radius ~1 = tower radius)
                case ShapeId.TowerBase:
                    d.Circle(1f, 1.1f);
                    d.Circle(0.82f, 0.5f);
                    d.Ticks(12, 0.84f, 0.95f, 0.5f);
                    break;
                case ShapeId.TowerGlyphRing: // rotating summoning glyph
                    d.Polygon(3, 0.72f, 90f, 0.55f);
                    d.Polygon(3, 0.72f, 270f, 0.55f);
                    d.Circle(0.62f, 0.4f, 0f, 32);
                    break;
                case ShapeId.HeadRailgun: // twin rails with diamond core
                    d.Line(V(-0.2f, 0.18f), V(1.05f, 0.18f), 1.1f);
                    d.Line(V(-0.2f, -0.18f), V(1.05f, -0.18f), 1.1f);
                    d.Polygon(4, 0.32f, 0f, 1f, 0.3f);
                    d.Disc(0.17f, 0.95f);
                    break;
                case ShapeId.HeadMachineGun: // rotary triple barrel
                    d.Circle(0.3f, 1f, 0.2f, 20);
                    for (int i = -1; i <= 1; i++)
                        d.Line(V(0.25f, i * 0.16f), V(0.85f, i * 0.16f), 0.8f);
                    d.Disc(0.15f, 0.9f);
                    break;
                case ShapeId.HeadBurst: // three charge orbs and wide muzzle
                    d.Path(false, 1f, 0f, V(0.2f, 0.36f), V(0.75f, 0.24f), V(0.75f, -0.24f), V(0.2f, -0.36f));
                    for (int i = 0; i < 3; i++) d.Disc(0.13f, 0.9f, Vec2.FromAngleDegrees(i * 120f + 180f) * 0.28f);
                    d.Polygon(3, 0.4f, 180f, 0.8f, 0.2f);
                    break;
                case ShapeId.HeadThumper: // hexagram resonator
                    d.Polygon(3, 0.62f, 90f, 0.9f);
                    d.Polygon(3, 0.62f, 270f, 0.9f);
                    d.Circle(0.3f, 0.8f, 0.3f, 24);
                    d.Disc(0.22f, 0.9f);
                    break;
                case ShapeId.HeadLaser: // prism lens with emitter
                    d.Path(true, 1f, 0f, V(0.9f, 0f), V(0f, 0.32f), V(-0.35f, 0f), V(0f, -0.32f));
                    d.Line(V(0f, 0f), V(1.05f, 0f), 0.7f, 0.5f);
                    d.Disc(0.16f, 0.95f, V(0.05f, 0f));
                    break;
                case ShapeId.HeadSniper: // long barrel with scope ring
                    d.Line(V(-0.3f, 0f), V(1.2f, 0f), 1f);
                    d.Circle(0.28f, 0.8f, 0.2f, 24);
                    d.Line(V(-0.28f, 0f), V(0.28f, 0f), 0.5f);
                    d.Line(V(0f, -0.28f), V(0f, 0.28f), 0.5f);
                    d.Disc(0.1f, 0.95f, V(1.15f, 0f));
                    break;
                case ShapeId.EmblemPathA: // orbiting triangles
                    for (int i = 0; i < 3; i++)
                        d.Polygon(3, 0.14f, i * 120f, 0.8f, 0.4f, Vec2.FromAngleDegrees(i * 120f) * 1.22f);
                    break;
                case ShapeId.EmblemPathB: // orbiting diamonds
                    for (int i = 0; i < 4; i++)
                        d.Polygon(4, 0.13f, i * 90f, 0.8f, 0.4f, Vec2.FromAngleDegrees(i * 90f + 45f) * 1.22f);
                    break;

                // ---------------------------------------------------------- Projectiles (length ~1)
                case ShapeId.ProjRailgun:
                    d.Line(V(-1.6f, 0f), V(0.4f, 0f), 1.4f, 0.5f);
                    d.Disc(0.16f, 1f, V(0.3f, 0f));
                    break;
                case ShapeId.ProjMachineGun:
                    d.Line(V(-0.4f, 0f), V(0.3f, 0f), 1.2f, 0.4f);
                    break;
                case ShapeId.ProjBurst:
                    d.Circle(0.22f, 1f, 0.3f, 12);
                    d.Disc(0.18f, 1f);
                    break;
                case ShapeId.ProjSniper:
                    d.Line(V(-1.2f, 0f), V(0.3f, 0f), 0.9f, 0.6f);
                    d.Disc(0.09f, 1f, V(0.25f, 0f));
                    break;

                // ---------------------------------------------------------- World
                case ShapeId.PortalEntrance:
                    d.Circle(1f, 1f);
                    d.Circle(0.72f, 0.6f);
                    d.Polygon(4, 0.72f, 0f, 0.6f);
                    d.Polygon(4, 0.72f, 45f, 0.6f);
                    d.Ticks(16, 1.05f, 1.2f, 0.5f);
                    break;
                case ShapeId.PortalExit:
                    d.Circle(1f, 1.2f);
                    d.Polygon(6, 0.85f, 0f, 0.7f);
                    d.Polygon(3, 0.85f, 90f, 0.8f);
                    d.Polygon(3, 0.85f, 270f, 0.8f);
                    d.Disc(0.35f, 0.9f);
                    break;
                case ShapeId.Chevron:
                    d.Path(false, 1f, 0f, V(-0.5f, 0.6f), V(0.3f, 0f), V(-0.5f, -0.6f));
                    break;
                case ShapeId.Ring:
                    d.Circle(1f, 1f, 0f, 64);
                    break;
                case ShapeId.RingThin:
                    d.Circle(1f, 0.5f, 0f, 64);
                    break;
                case ShapeId.Disc:
                    d.Disc(1f, 1f);
                    break;
                case ShapeId.Hexagram:
                    d.Polygon(3, 1f, 90f, 1f);
                    d.Polygon(3, 1f, 270f, 1f);
                    d.Circle(1f, 0.8f, 0f, 64);
                    d.Circle(0.5f, 0.6f, 0f, 48);
                    break;
                case ShapeId.Square:
                    d.Polygon(4, 1f, 45f, 1f);
                    break;

                // ---------------------------------------------------------- Icons (radius ~1)
                case ShapeId.IconLives: // core crystal
                    d.Path(true, 1.2f, 0f, V(0f, 1f), V(0.75f, 0.15f), V(0f, -1f), V(-0.75f, 0.15f));
                    d.Disc(0.3f, 0.9f, V(0f, 0.05f));
                    break;
                case ShapeId.IconCredits: // hex coin
                    d.Polygon(6, 0.95f, 30f, 1.2f);
                    d.Polygon(6, 0.5f, 30f, 0.9f, 0.3f);
                    break;
                case ShapeId.IconWave: // stacked chevrons
                    d.Path(false, 1.2f, 0f, V(-0.8f, 0.55f), V(0f, -0.15f), V(0.8f, 0.55f));
                    d.Path(false, 1.2f, 0f, V(-0.8f, 0.05f), V(0f, -0.65f), V(0.8f, 0.05f));
                    break;
                case ShapeId.IconPause:
                    d.Line(V(-0.35f, -0.7f), V(-0.35f, 0.7f), 1.6f);
                    d.Line(V(0.35f, -0.7f), V(0.35f, 0.7f), 1.6f);
                    break;
                case ShapeId.IconPlay:
                    d.Path(true, 1.4f, 0f, V(-0.5f, 0.75f), V(0.75f, 0f), V(-0.5f, -0.75f));
                    break;
                case ShapeId.IconSpeed:
                    d.Path(false, 1.3f, 0f, V(-0.9f, 0.6f), V(-0.2f, 0f), V(-0.9f, -0.6f));
                    d.Path(false, 1.3f, 0f, V(-0.1f, 0.6f), V(0.6f, 0f), V(-0.1f, -0.6f));
                    break;
                case ShapeId.IconClose:
                    d.Line(V(-0.65f, -0.65f), V(0.65f, 0.65f), 1.4f);
                    d.Line(V(-0.65f, 0.65f), V(0.65f, -0.65f), 1.4f);
                    break;
                case ShapeId.IconCheck:
                    d.Path(false, 1.5f, 0f, V(-0.75f, 0f), V(-0.2f, -0.6f), V(0.8f, 0.6f));
                    break;
                case ShapeId.IconSell:
                    d.Polygon(6, 0.9f, 30f, 1f);
                    d.Line(V(-0.45f, 0f), V(0.45f, 0f), 1.4f);
                    break;
                case ShapeId.IconTarget:
                    d.Circle(0.75f, 1f, 0f, 32);
                    d.Line(V(-1f, 0f), V(-0.4f, 0f), 1f);
                    d.Line(V(1f, 0f), V(0.4f, 0f), 1f);
                    d.Line(V(0f, -1f), V(0f, -0.4f), 1f);
                    d.Line(V(0f, 1f), V(0f, 0.4f), 1f);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(id));
            }
            return d;
        }
    }
}
