using System;

namespace Technomancer.Core
{
    /// <summary>Engine-independent RGBA colour (0..1).</summary>
    [Serializable]
    public struct Rgba
    {
        public float r, g, b, a;

        public Rgba(float r, float g, float b, float a = 1f)
        {
            this.r = r; this.g = g; this.b = b; this.a = a;
        }

        public static Rgba Hex(uint rgb, float a = 1f) =>
            new Rgba(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, a);

        public Rgba WithAlpha(float alpha) => new Rgba(r, g, b, alpha);

        public static Rgba Lerp(Rgba x, Rgba y, float t) =>
            new Rgba(x.r + (y.r - x.r) * t, x.g + (y.g - x.g) * t, x.b + (y.b - x.b) * t, x.a + (y.a - x.a) * t);
    }

    /// <summary>
    /// The single source of truth for game colours. Used by gameplay visuals, icons, menus and effects
    /// so every element of a type keeps the same colour everywhere.
    /// </summary>
    public static class Palette
    {
        // Backgrounds
        public static readonly Rgba NearBlackNavy = Rgba.Hex(0x070A1A);
        public static readonly Rgba DarkPurple = Rgba.Hex(0x170C2E);
        public static readonly Rgba VeryDarkBlue = Rgba.Hex(0x050C24);

        // Towers
        public static readonly Rgba Railgun = Rgba.Hex(0x00F6FF);      // cyan
        public static readonly Rgba MachineGun = Rgba.Hex(0xB4FF2A);   // lime
        public static readonly Rgba Burst = Rgba.Hex(0x4D5BFF);        // cobalt
        public static readonly Rgba Thumper = Rgba.Hex(0x3CFFC0);      // aqua
        public static readonly Rgba Laser = Rgba.Hex(0x2E9BFF);        // electric blue
        public static readonly Rgba Sniper = Rgba.Hex(0xB45CFF);       // violet

        // Enemies
        public static readonly Rgba Standard = Rgba.Hex(0xFFE53B);     // yellow
        public static readonly Rgba Scout = Rgba.Hex(0xFF2BD6);        // magenta
        public static readonly Rgba Tank = Rgba.Hex(0xFF1F4B);         // crimson
        public static readonly Rgba Armored = Rgba.Hex(0xFF8A1F);      // orange

        // Interface
        public static readonly Rgba Lives = Rgba.Hex(0xFF7A85);        // light red
        public static readonly Rgba Credits = Rgba.Hex(0xFFC93C);      // gold
        public static readonly Rgba Wave = Rgba.Hex(0x00F6FF);         // cyan
        public static readonly Rgba White = Rgba.Hex(0xF4F7FF);        // bright white
        public static readonly Rgba Dim = Rgba.Hex(0x8A93B8);
        public static readonly Rgba Valid = Rgba.Hex(0xF4F7FF);
        public static readonly Rgba Invalid = Rgba.Hex(0xFF4A5E);
        public static readonly Rgba Road = Rgba.Hex(0x7A5CFF);
        public static readonly Rgba RoadFill = Rgba.Hex(0x1A0F38);

        public static Rgba ForTower(TowerType t)
        {
            switch (t)
            {
                case TowerType.Railgun: return Railgun;
                case TowerType.MachineGun: return MachineGun;
                case TowerType.Burst: return Burst;
                case TowerType.Thumper: return Thumper;
                case TowerType.Laser: return Laser;
                default: return Sniper;
            }
        }

        public static Rgba ForEnemy(EnemyType t)
        {
            switch (t)
            {
                case EnemyType.Standard: return Standard;
                case EnemyType.Scout: return Scout;
                case EnemyType.Tank: return Tank;
                default: return Armored;
            }
        }
    }
}
