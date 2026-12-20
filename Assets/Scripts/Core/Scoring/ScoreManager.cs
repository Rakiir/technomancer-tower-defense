using System;

namespace Technomancer.Core
{
    /// <summary>Arcade scoring for a single run. All point values come from configuration.</summary>
    public sealed class ScoreManager
    {
        private readonly ScoringSettings _settings;

        public long Score { get; private set; }
        public int EnemiesDestroyed { get; private set; }
        public readonly int[] KillsByType = new int[EnumMeta.EnemyTypeCount];
        public long PointsFromKills { get; private set; }
        public long PointsFromWaves { get; private set; }
        public long PointsFromLives { get; private set; }
        public long PointsFromEarlyStarts { get; private set; }

        public event Action<long> ScoreChanged;

        public ScoreManager(ScoringSettings settings)
        {
            _settings = settings;
        }

        private void Add(long points)
        {
            if (points <= 0) return;
            Score += points;
            ScoreChanged?.Invoke(Score);
        }

        public void AddKill(Enemy enemy)
        {
            EnemiesDestroyed++;
            KillsByType[(int)enemy.Type]++;
            PointsFromKills += enemy.ScorePoints;
            Add(enemy.ScorePoints);
        }

        /// <summary>Wave completion (100 x wave by default) plus a bonus for every life still held.</summary>
        public void AddWaveCompleted(int wave, int livesRemaining)
        {
            long wavePoints = (long)_settings.waveCompletionPointsPerWave * wave;
            long lifePoints = (long)_settings.livesBonusPerLife * Math.Max(0, livesRemaining);
            PointsFromWaves += wavePoints;
            PointsFromLives += lifePoints;
            Add(wavePoints + lifePoints);
        }

        public void AddEarlyStart(float secondsSkipped)
        {
            long pts = (long)Math.Round(_settings.earlyStartPointsPerSecond * Math.Max(0f, secondsSkipped));
            PointsFromEarlyStarts += pts;
            Add(pts);
        }
    }
}
