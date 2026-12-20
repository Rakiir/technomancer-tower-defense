using System;

namespace Technomancer.Core
{
    /// <summary>Runtime state of a single enemy. Instances are pooled and reused.</summary>
    public sealed class Enemy
    {
        public int Id { get; internal set; }
        public EnemyDefinition Definition { get; private set; }
        public EnemyType Type => Definition.type;

        public float MaxHealth { get; private set; }
        public float Health { get; internal set; }
        public float BaseSpeed { get; private set; }
        public float Armor { get; private set; }
        public float DamageResistance { get; private set; }
        public float Radius { get; private set; }
        public int CreditReward { get; private set; }
        public int ScorePoints { get; private set; }

        /// <summary>Distance travelled along the road (the enemy's "road position").</summary>
        public float Distance { get; internal set; }
        public Vec2 Position { get; internal set; }
        public Vec2 Direction { get; internal set; }
        internal int SegmentHint;

        public float SlowAmount { get; internal set; }
        public float SlowTimer { get; internal set; }

        public bool IsAlive { get; internal set; }
        public bool ReachedExit { get; internal set; }
        /// <summary>Seconds since the enemy last took damage (for hit-flash feedback).</summary>
        public float TimeSinceHit { get; internal set; } = 999f;
        public float Age { get; internal set; }
        public int WaveNumber { get; internal set; }

        public float HealthFraction => MaxHealth > 0f ? Health / MaxHealth : 0f;
        public float CurrentSpeed => BaseSpeed * (1f - SlowAmount);
        public bool IsSlowed => SlowTimer > 0f && SlowAmount > 0f;

        internal void Init(int id, EnemyDefinition def, float healthMultiplier, float speedMultiplier, float armorBonus, int wave, float rewardMultiplier = 1f)
        {
            Id = id;
            Definition = def;
            MaxHealth = def.maxHealth * healthMultiplier;
            Health = MaxHealth;
            BaseSpeed = def.speed * speedMultiplier;
            Armor = def.armor + armorBonus;
            DamageResistance = def.damageResistance;
            Radius = def.radius;
            CreditReward = Math.Max(1, (int)Math.Round(def.creditReward * rewardMultiplier));
            ScorePoints = def.scorePoints;
            Distance = 0f;
            SegmentHint = 0;
            SlowAmount = 0f;
            SlowTimer = 0f;
            IsAlive = true;
            ReachedExit = false;
            TimeSinceHit = 999f;
            Age = 0f;
            WaveNumber = wave;
        }

        internal void ApplySlow(float amount, float duration)
        {
            if (amount <= 0f || duration <= 0f) return;
            if (amount >= SlowAmount)
            {
                SlowAmount = MathUtil.Clamp(amount, 0f, 0.9f);
                SlowTimer = duration;
            }
            else if (SlowTimer < duration * 0.5f)
            {
                SlowTimer = duration * 0.5f;
            }
        }
    }
}
