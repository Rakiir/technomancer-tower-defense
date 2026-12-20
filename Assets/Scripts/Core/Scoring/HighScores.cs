using System;
using System.Collections.Generic;

namespace Technomancer.Core
{
    [Serializable]
    public class HighScoreRecord
    {
        public long score;
        public int highestWave;
        public int enemiesDestroyed;
        public int livesRemaining;
        public float runDurationSeconds;
        public int mapSeed;
        public string mapPattern = "";
        /// <summary>UTC date/time in ISO 8601 (round-trip) format.</summary>
        public string dateUtc = "";

        public HighScoreRecord Clone() => (HighScoreRecord)MemberwiseClone();
    }

    /// <summary>Local top-N leaderboard sorted by score (ties: higher wave, then earlier date).</summary>
    public sealed class HighScoreTable
    {
        private readonly List<HighScoreRecord> _records = new List<HighScoreRecord>();
        public int Capacity { get; }
        public IReadOnlyList<HighScoreRecord> Records => _records;

        public HighScoreTable(int capacity = 10)
        {
            Capacity = Math.Max(1, capacity);
        }

        public long BestScore => _records.Count > 0 ? _records[0].score : 0;

        public static int Compare(HighScoreRecord a, HighScoreRecord b)
        {
            int c = b.score.CompareTo(a.score);
            if (c != 0) return c;
            c = b.highestWave.CompareTo(a.highestWave);
            if (c != 0) return c;
            return string.CompareOrdinal(a.dateUtc ?? "", b.dateUtc ?? "");
        }

        /// <summary>Rank (0-based) the score would get, or -1 if it would not make the table.</summary>
        public int PotentialRank(long score, int wave)
        {
            if (score <= 0) return -1;
            var probe = new HighScoreRecord { score = score, highestWave = wave, dateUtc = "\uffff" };
            int rank = 0;
            while (rank < _records.Count && Compare(_records[rank], probe) <= 0) rank++;
            return rank < Capacity ? rank : -1;
        }

        /// <summary>Inserts a record. Returns its rank (0-based) or -1 if it did not qualify.</summary>
        public int Submit(HighScoreRecord record)
        {
            if (record == null || record.score <= 0) return -1;
            _records.Add(record);
            _records.Sort(Compare);
            int rank = _records.IndexOf(record);
            while (_records.Count > Capacity) _records.RemoveAt(_records.Count - 1);
            return rank < Capacity ? rank : -1;
        }

        public void Load(IEnumerable<HighScoreRecord> records)
        {
            _records.Clear();
            if (records != null)
                foreach (var r in records)
                    if (r != null && r.score > 0) _records.Add(r);
            _records.Sort(Compare);
            while (_records.Count > Capacity) _records.RemoveAt(_records.Count - 1);
        }

        public void Clear() => _records.Clear();
    }

    /// <summary>Lifetime statistics, persisted locally.</summary>
    [Serializable]
    public class PlayerStatistics
    {
        public int totalRuns;
        public long totalEnemiesDestroyed;
        public int highestWave;
        public long highestScore;
        public double totalPlaytimeSeconds;
        public long totalTowersBuilt;
        public long[] towersBuiltByType = new long[EnumMeta.TowerTypeCount];
        public long[] upgradesByType = new long[EnumMeta.TowerTypeCount];
        public long[] enemiesDestroyedByType = new long[EnumMeta.EnemyTypeCount];

        public void EnsureArrays()
        {
            towersBuiltByType = Resize(towersBuiltByType, EnumMeta.TowerTypeCount);
            upgradesByType = Resize(upgradesByType, EnumMeta.TowerTypeCount);
            enemiesDestroyedByType = Resize(enemiesDestroyedByType, EnumMeta.EnemyTypeCount);
        }

        private static long[] Resize(long[] a, int n)
        {
            if (a != null && a.Length == n) return a;
            var r = new long[n];
            if (a != null) Array.Copy(a, r, Math.Min(n, a.Length));
            return r;
        }
    }
}
