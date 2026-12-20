namespace Technomancer.Core
{
    /// <summary>Effective (post-upgrade) combat statistics of a tower.</summary>
    public struct TowerStats
    {
        public float damage;
        public float range;
        public float cooldown;
        public int shotsPerBurst;
        public float shotInterval;
        public float projectileSpeed;
        public float projectileRadius;
        public float aoeRadius;
        public float aoeDamageFraction;
        public int pierce;
        public float armorPierce;
        public float beamDuration;
        public float beamWidth;
        public float beamTickInterval;
        public float slowAmount;
        public float slowDuration;
        public float executeThreshold;
        public float executeMultiplier;
        public float turnSpeed;
        public float aimTolerance;

        /// <summary>Rough sustained single-target damage per second, for UI comparisons.</summary>
        public float EstimatedDps(AttackMode mode)
        {
            switch (mode)
            {
                case AttackMode.Beam:
                    return damage * beamDuration / (beamDuration + cooldown);
                case AttackMode.Pulse:
                    return damage / cooldown;
                default:
                    float cycle = cooldown + shotInterval * (shotsPerBurst - 1);
                    return damage * shotsPerBurst / cycle;
            }
        }
    }

    /// <summary>Runtime state of a placed tower.</summary>
    public sealed class Tower
    {
        public int Id { get; internal set; }
        public TowerDefinition Definition { get; internal set; }
        public TowerType Type => Definition.type;
        public AttackMode Mode => Definition.attackMode;
        public Vec2 Position { get; internal set; }
        public int Level { get; internal set; } = 1;
        public Specialization Specialization { get; internal set; }
        public TargetPriority Priority { get; set; } = TargetPriority.First;
        public TowerStats Stats { get; internal set; }

        /// <summary>Total credits spent on construction and upgrades (basis for sell refund).</summary>
        public int Invested { get; internal set; }
        public int Kills { get; internal set; }
        public float DamageDealt { get; internal set; }
        public float BuildTime { get; internal set; }

        /// <summary>Current turret heading in degrees.</summary>
        public float AimAngle { get; internal set; } = 90f;
        public Enemy Target { get; internal set; }
        internal int TargetId;
        internal float RetargetTimer;
        internal float CooldownTimer;
        internal int ShotsRemaining;
        internal float ShotTimer;

        public bool BeamActive { get; internal set; }
        internal float BeamTimer;
        internal float BeamTickTimer;
        internal float BeamIdleTimer;
        public Vec2 BeamEnd { get; internal set; }

        /// <summary>Seconds since the last shot/pulse/beam start (for recoil animation).</summary>
        public float TimeSinceFire { get; internal set; } = 999f;

        /// <summary>0..1 readiness of the next attack cycle (for UI / glow).</summary>
        public float Readiness
        {
            get
            {
                if (BeamActive || ShotsRemaining > 0) return 1f;
                float cd = Stats.cooldown;
                return cd <= 0f ? 1f : MathUtil.Clamp01(1f - CooldownTimer / cd);
            }
        }

        public bool HasValidTarget => Target != null && Target.IsAlive && Target.Id == TargetId;
    }
}
