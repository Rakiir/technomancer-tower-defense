using System;

namespace Technomancer.Core
{
    /// <summary>
    /// Events raised by a <see cref="GameSession"/>. Presentation (views, audio, UI) subscribes;
    /// the simulation never depends on its listeners.
    /// Enemy and projectile references are pooled: listeners must not keep them after a
    /// Killed/Escaped/ProjectileDespawned event.
    /// </summary>
    public sealed class GameEvents
    {
        public event Action<Enemy> EnemySpawned;
        public event Action<Enemy, float> EnemyDamaged;
        public event Action<Enemy, Tower> EnemyKilled;
        public event Action<Enemy> EnemyEscaped;

        public event Action<Tower> TowerBuilt;
        public event Action<Tower> TowerUpgraded;
        public event Action<Tower, int> TowerSold;
        public event Action<Tower> TowerFired;
        public event Action<Tower, float> TowerPulsed;
        public event Action<Tower> BeamStarted;
        public event Action<Tower> BeamEnded;

        public event Action<Projectile> ProjectileSpawned;
        public event Action<Projectile> ProjectileDespawned;
        /// <summary>Position, explosion radius (0 = single hit), source tower type.</summary>
        public event Action<Vec2, float, TowerType> ProjectileImpact;

        public event Action<WavePlan> WaveStarted;
        /// <summary>Wave number, credit reward.</summary>
        public event Action<int, int> WaveCompleted;
        /// <summary>Credits bonus, seconds skipped.</summary>
        public event Action<int, float> EarlyStartBonus;
        public event Action<int> LivesChanged;
        public event Action RunEnded;

        internal void RaiseEnemySpawned(Enemy e) => EnemySpawned?.Invoke(e);
        internal void RaiseEnemyDamaged(Enemy e, float d) => EnemyDamaged?.Invoke(e, d);
        internal void RaiseEnemyKilled(Enemy e, Tower t) => EnemyKilled?.Invoke(e, t);
        internal void RaiseEnemyEscaped(Enemy e) => EnemyEscaped?.Invoke(e);
        internal void RaiseTowerBuilt(Tower t) => TowerBuilt?.Invoke(t);
        internal void RaiseTowerUpgraded(Tower t) => TowerUpgraded?.Invoke(t);
        internal void RaiseTowerSold(Tower t, int refund) => TowerSold?.Invoke(t, refund);
        internal void RaiseTowerFired(Tower t) => TowerFired?.Invoke(t);
        internal void RaiseTowerPulsed(Tower t, float r) => TowerPulsed?.Invoke(t, r);
        internal void RaiseBeamStarted(Tower t) => BeamStarted?.Invoke(t);
        internal void RaiseBeamEnded(Tower t) => BeamEnded?.Invoke(t);
        internal void RaiseProjectileSpawned(Projectile p) => ProjectileSpawned?.Invoke(p);
        internal void RaiseProjectileDespawned(Projectile p) => ProjectileDespawned?.Invoke(p);
        internal void RaiseProjectileImpact(Vec2 pos, float radius, TowerType type) => ProjectileImpact?.Invoke(pos, radius, type);
        internal void RaiseWaveStarted(WavePlan p) => WaveStarted?.Invoke(p);
        internal void RaiseWaveCompleted(int wave, int reward) => WaveCompleted?.Invoke(wave, reward);
        internal void RaiseEarlyStartBonus(int credits, float seconds) => EarlyStartBonus?.Invoke(credits, seconds);
        internal void RaiseLivesChanged(int lives) => LivesChanged?.Invoke(lives);
        internal void RaiseRunEnded() => RunEnded?.Invoke();
    }
}
