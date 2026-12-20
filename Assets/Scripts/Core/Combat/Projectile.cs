namespace Technomancer.Core
{
    /// <summary>A pooled projectile in flight.</summary>
    public sealed class Projectile
    {
        public const int MaxTrackedHits = 8;

        public int Id { get; internal set; }
        public TowerType SourceType { get; internal set; }
        public Specialization SourceSpecialization { get; internal set; }
        public Tower Source { get; internal set; }
        public Vec2 Position { get; internal set; }
        public Vec2 Velocity { get; internal set; }
        public float Radius { get; internal set; }
        public float AoeRadius { get; internal set; }
        public float AoeDamageFraction { get; internal set; }
        public int PierceRemaining { get; internal set; }
        public float Lifetime { get; internal set; }
        public bool IsAlive { get; internal set; }
        internal DamageInfo Damage;

        internal readonly int[] HitIds = new int[MaxTrackedHits];
        internal int HitCount;

        internal bool AlreadyHit(int enemyId)
        {
            for (int i = 0; i < HitCount; i++) if (HitIds[i] == enemyId) return true;
            return false;
        }

        internal void RecordHit(int enemyId)
        {
            if (HitCount < MaxTrackedHits) HitIds[HitCount++] = enemyId;
            else HitIds[HitCount - 1] = enemyId;
        }
    }
}
