using System;

namespace Technomancer.Core
{
    /// <summary>Description of a single damage event before resistances.</summary>
    public struct DamageInfo
    {
        public float amount;
        public float armorPierce;
        /// <summary>
        /// Scales flat armor for this hit. 1 for discrete hits; for continuous damage ticks this is
        /// the tick duration so armor acts as "per second" reduction.
        /// </summary>
        public float armorScale;
        public float executeThreshold;
        public float executeMultiplier;
        public float slowAmount;
        public float slowDuration;
        public Tower source;

        public static DamageInfo Simple(float amount)
        {
            return new DamageInfo { amount = amount, armorScale = 1f, executeMultiplier = 1f };
        }
    }

    /// <summary>
    /// Centralised damage formula used by every tower:
    ///   raw      = amount (x executeMultiplier when target health fraction is at or below executeThreshold)
    ///   resisted = raw * (1 - damageResistance)
    ///   armored  = resisted - max(0, armor - armorPierce) * armorScale
    ///   final    = max(armored, resisted * MinimumDamageFraction)
    /// Flat armor makes the Armored enemy especially resistant to many small hits.
    /// </summary>
    public static class DamageCalculator
    {
        public const float MinimumDamageFraction = 0.12f;

        public static float Compute(in DamageInfo info, Enemy target)
        {
            if (info.amount <= 0f) return 0f;
            float raw = info.amount;
            if (info.executeThreshold > 0f && target.HealthFraction <= info.executeThreshold && info.executeMultiplier > 1f)
                raw *= info.executeMultiplier;
            float resisted = raw * (1f - MathUtil.Clamp(target.DamageResistance, 0f, 0.9f));
            float effectiveArmor = Math.Max(0f, target.Armor - info.armorPierce) * (info.armorScale <= 0f ? 1f : info.armorScale);
            float armored = resisted - effectiveArmor;
            return Math.Max(armored, resisted * MinimumDamageFraction);
        }
    }
}
