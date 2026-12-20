using System;

namespace Technomancer.Core
{
    /// <summary>
    /// Stat changes applied by a specialization level. Values describe the TOTAL effect at that level
    /// (level 3 values are not stacked on top of level 2 values).
    /// </summary>
    [Serializable]
    public class StatModifiers
    {
        public float damageMultiplier = 1f;
        /// <summary>Multiplies the cooldown between bursts/shots (lower = faster).</summary>
        public float cooldownMultiplier = 1f;
        public float shotIntervalMultiplier = 1f;
        public float rangeMultiplier = 1f;
        public float aoeRadiusBonus;
        public int pierceBonus;
        public float armorPierceBonus;
        /// <summary>Fractional movement slow applied to hit enemies (0..0.9).</summary>
        public float slowAmount;
        public float slowDuration;
        /// <summary>Enemies at or below this health fraction take executeMultiplier damage.</summary>
        public float executeThreshold;
        public float executeMultiplier = 1f;
        public float beamWidthMultiplier = 1f;
        public float beamDurationMultiplier = 1f;

        public StatModifiers Clone() => (StatModifiers)MemberwiseClone();

        public static StatModifiers Identity() => new StatModifiers();
    }

    [Serializable]
    public class UpgradeLevel
    {
        public int cost = 50;
        /// <summary>Short human-readable summary shown in the upgrade inspector.</summary>
        public string summary = "";
        public StatModifiers modifiers = new StatModifiers();

        public UpgradeLevel Clone()
        {
            var c = (UpgradeLevel)MemberwiseClone();
            c.modifiers = modifiers.Clone();
            return c;
        }
    }

    [Serializable]
    public class SpecializationDefinition
    {
        public string name = "Path";
        public string description = "";
        /// <summary>Upgrade from level 1 to level 2 (chooses this path).</summary>
        public UpgradeLevel level2 = new UpgradeLevel();
        /// <summary>Upgrade from level 2 to level 3 on this path.</summary>
        public UpgradeLevel level3 = new UpgradeLevel();

        public SpecializationDefinition Clone()
        {
            var c = (SpecializationDefinition)MemberwiseClone();
            c.level2 = level2.Clone();
            c.level3 = level3.Clone();
            return c;
        }
    }

    /// <summary>Data describing one tower type. Wrapped by TowerConfig ScriptableObjects in Unity.</summary>
    [Serializable]
    public class TowerDefinition
    {
        public TowerType type;
        public string displayName = "Tower";
        public string role = "";
        public AttackMode attackMode = AttackMode.Projectile;
        public int cost = 50;

        /// <summary>Targeting / effect radius in world units.</summary>
        public float range = 2.5f;
        /// <summary>Damage per projectile, per pulse, or per second for beams.</summary>
        public float damage = 10f;
        public int shotsPerBurst = 1;
        /// <summary>Seconds between shots inside a burst.</summary>
        public float shotInterval = 0.5f;
        /// <summary>Seconds between bursts (or between shots when shotsPerBurst == 1, or between beams/pulses).</summary>
        public float cooldown = 1f;

        public float projectileSpeed = 12f;
        public float projectileRadius = 0.06f;
        /// <summary>Area damage radius on impact (projectiles) – 0 for single target.</summary>
        public float aoeRadius;
        /// <summary>Fraction of the impact damage dealt to other enemies inside the AOE radius.</summary>
        public float aoeDamageFraction = 1f;
        /// <summary>Additional enemies a projectile passes through.</summary>
        public int pierce;
        public float armorPierce;

        public float beamDuration = 2.5f;
        public float beamWidth = 0.18f;
        public float beamTickInterval = 0.1f;

        /// <summary>Degrees per second the turret head can rotate. 0 = instant.</summary>
        public float turnSpeed = 540f;
        /// <summary>Maximum aim error in degrees before the tower will fire.</summary>
        public float aimTolerance = 12f;

        public SpecializationDefinition pathA = new SpecializationDefinition();
        public SpecializationDefinition pathB = new SpecializationDefinition();

        public SpecializationDefinition GetPath(Specialization s) => s == Specialization.PathB ? pathB : pathA;

        public TowerDefinition Clone()
        {
            var c = (TowerDefinition)MemberwiseClone();
            c.pathA = pathA.Clone();
            c.pathB = pathB.Clone();
            return c;
        }
    }
}
