using NUnit.Framework;
using Technomancer.Core;

namespace Technomancer.Tests
{
    public class ScoreSaveTests
    {
        [Test]
        public void ScoringFollowsConfiguredValues()
        {
            var cfg = DefaultGameConfig.Create();
            var s = new GameSession(cfg, 2);
            foreach (EnemyType t in new[] { EnemyType.Standard, EnemyType.Scout, EnemyType.Tank, EnemyType.Armored })
            {
                long before = s.Score.Score;
                s.ApplyDamage(s.DebugSpawn(t, 3f), DamageInfo.Simple(1e9f));
                Assert.AreEqual(cfg.Enemy(t).scorePoints, s.Score.Score - before);
            }
            Assert.AreEqual(20, cfg.Enemy(EnemyType.Standard).scorePoints);
            Assert.AreEqual(10, cfg.Enemy(EnemyType.Scout).scorePoints);
            Assert.AreEqual(100, cfg.Enemy(EnemyType.Tank).scorePoints);
            Assert.AreEqual(50, cfg.Enemy(EnemyType.Armored).scorePoints);

            var sm = new ScoreManager(cfg.scoring);
            sm.AddWaveCompleted(7, 12);
            Assert.AreEqual(100 * 7 + cfg.scoring.livesBonusPerLife * 12, sm.Score);
            sm.AddEarlyStart(4f);
            Assert.AreEqual(100 * 7 + cfg.scoring.livesBonusPerLife * 12 + cfg.scoring.earlyStartPointsPerSecond * 4, sm.Score);
        }

        private static HighScoreRecord R(long score, int wave = 1, string date = "2026-01-01") =>
            new HighScoreRecord { score = score, highestWave = wave, dateUtc = date, mapSeed = (int)score };

        [Test]
        public void LeaderboardKeepsTopTenSorted()
        {
            var t = new HighScoreTable(10);
            int[] scores = { 500, 100, 900, 300, 700, 50, 1000, 200, 800, 400, 600, 150 };
            foreach (var sc in scores) t.Submit(R(sc));
            Assert.AreEqual(10, t.Records.Count);
            for (int i = 1; i < t.Records.Count; i++) Assert.GreaterOrEqual(t.Records[i - 1].score, t.Records[i].score);
            Assert.AreEqual(1000, t.Records[0].score);
            Assert.AreEqual(150, t.Records[9].score);
            Assert.AreEqual(-1, t.Submit(R(10)), "too low to qualify");
            Assert.AreEqual(0, t.Submit(R(5000)), "new best ranks first");
            Assert.AreEqual(0, t.PotentialRank(99999, 1));
            Assert.AreEqual(-1, t.PotentialRank(1, 1));
        }

        [Test]
        public void TiesBreakByWaveThenDate()
        {
            var t = new HighScoreTable(10);
            t.Submit(R(100, 3, "2026-02-01"));
            t.Submit(R(100, 5, "2026-03-01"));
            t.Submit(R(100, 5, "2026-01-01"));
            Assert.AreEqual(5, t.Records[0].highestWave);
            Assert.AreEqual("2026-01-01", t.Records[0].dateUtc);
            Assert.AreEqual(3, t.Records[2].highestWave);
        }

        [Test]
        public void SaveRoundTripPreservesEverything()
        {
            var storage = new MemoryStorage();
            var sm = new SaveManager(storage);
            Assert.AreEqual(SaveLoadStatus.NoSaveFound, sm.Load());
            sm.Data.settings.musicVolume = 0.25f;
            sm.Data.settings.sfxMuted = true;
            sm.Data.highScores.Add(new HighScoreRecord { score = 1234, highestWave = 9, enemiesDestroyed = 88, livesRemaining = 3, runDurationSeconds = 321.5f, mapSeed = -17, mapPattern = "Spiral", dateUtc = "2026-12-20T03:00:00.0000000Z" });
            sm.Data.statistics.totalRuns = 4;
            sm.Data.statistics.totalPlaytimeSeconds = 3600.5;
            sm.Data.statistics.towersBuiltByType[(int)TowerType.Laser] = 7;
            Assert.IsTrue(sm.SafeSave());

            var again = new SaveManager(storage);
            Assert.AreEqual(SaveLoadStatus.Loaded, again.Load());
            var d = again.Data;
            Assert.AreEqual(0.25f, d.settings.musicVolume, 1e-6f);
            Assert.IsTrue(d.settings.sfxMuted);
            Assert.AreEqual(1, d.highScores.Count);
            var r = d.highScores[0];
            Assert.AreEqual(1234, r.score); Assert.AreEqual(9, r.highestWave); Assert.AreEqual(88, r.enemiesDestroyed);
            Assert.AreEqual(3, r.livesRemaining); Assert.AreEqual(321.5f, r.runDurationSeconds, 1e-3f);
            Assert.AreEqual(-17, r.mapSeed); Assert.AreEqual("Spiral", r.mapPattern); Assert.AreEqual("2026-12-20T03:00:00.0000000Z", r.dateUtc);
            Assert.AreEqual(4, d.statistics.totalRuns);
            Assert.AreEqual(3600.5, d.statistics.totalPlaytimeSeconds, 1e-6);
            Assert.AreEqual(7, d.statistics.towersBuiltByType[(int)TowerType.Laser]);
        }

        [Test]
        public void CorruptedSaveRecoversFromBackup()
        {
            var storage = new MemoryStorage();
            var sm = new SaveManager(storage);
            sm.Load();
            sm.Data.statistics.totalRuns = 1;
            sm.SafeSave();
            sm.Data.statistics.totalRuns = 2;
            sm.SafeSave(); // backup now holds totalRuns = 1
            storage.Files[SaveManager.MainFile] = storage.Files[SaveManager.MainFile].Replace("\"totalRuns\":2", "\"totalRuns\":9");
            var loaded = new SaveManager(storage);
            Assert.AreEqual(SaveLoadStatus.RecoveredFromBackup, loaded.Load());
            Assert.AreEqual(1, loaded.Data.statistics.totalRuns);
            Assert.IsTrue(storage.Exists(SaveManager.CorruptFile), "corrupted file preserved for the player");
        }

        [TestCase("")]
        [TestCase("garbage")]
        [TestCase("TTDSAVE 1 00000000 5\n{abc}")]
        [TestCase("TTDSAVE 1 deadbeef 999\n{\"version\":1}")]
        public void GarbageSaveFallsBackToDefaults(string content)
        {
            var storage = new MemoryStorage();
            storage.Files[SaveManager.MainFile] = content;
            var sm = new SaveManager(storage);
            Assert.AreEqual(SaveLoadStatus.CorruptedReset, sm.Load());
            Assert.AreEqual(0, sm.Data.statistics.totalRuns);
            Assert.AreEqual(0, sm.Data.highScores.Count);
        }

        [Test]
        public void TruncatedSaveIsDetected()
        {
            var data = SaveData.CreateDefault();
            data.statistics.totalRuns = 5;
            string full = SaveManager.Encode(data);
            Assert.Throws<System.FormatException>(() => SaveManager.Decode(full.Substring(0, full.Length - 10)));
            Assert.AreEqual(5, SaveManager.Decode(full).statistics.totalRuns);
        }

        [Test]
        public void OutOfRangeValuesAreSanitised()
        {
            string json = "{\"version\":1,\"settings\":{\"musicVolume\":7,\"sfxVolume\":-3},\"highScores\":[{\"score\":-5},{\"score\":50,\"highestWave\":-2}],\"statistics\":{\"totalRuns\":-1,\"towersBuiltByType\":[1,2]}}";
            var d = SaveSerializer.FromJson(json);
            Assert.AreEqual(1f, d.settings.musicVolume);
            Assert.AreEqual(0f, d.settings.sfxVolume);
            Assert.AreEqual(1, d.highScores.Count);
            Assert.AreEqual(0, d.highScores[0].highestWave);
            Assert.AreEqual(0, d.statistics.totalRuns);
            Assert.AreEqual(EnumMeta.TowerTypeCount, d.statistics.towersBuiltByType.Length);
            Assert.AreEqual(2, d.statistics.towersBuiltByType[1]);
        }

        [Test]
        public void WriteFailuresNeverThrow()
        {
            var storage = new MemoryStorage { FailWrites = true };
            var sm = new SaveManager(storage);
            sm.Load();
            Assert.IsFalse(sm.SafeSave());
            Assert.IsNotNull(sm.LastError);
        }

        [Test]
        public void ResetClearsRecordsButKeepsSettings()
        {
            var storage = new MemoryStorage();
            var sm = new SaveManager(storage);
            sm.Load();
            sm.Data.settings.musicVolume = 0.1f;
            sm.Data.highScores.Add(R(10));
            sm.Data.statistics.totalRuns = 3;
            sm.SafeSave();
            sm.ResetRecordsAndStatistics();
            var again = new SaveManager(storage);
            again.Load();
            Assert.AreEqual(0, again.Data.highScores.Count);
            Assert.AreEqual(0, again.Data.statistics.totalRuns);
            Assert.AreEqual(0.1f, again.Data.settings.musicVolume, 1e-6f);
        }

        [Test]
        public void FileStorageRoundTrip()
        {
            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ttd_test_" + System.Guid.NewGuid().ToString("N"));
            try
            {
                var sm = new SaveManager(new FileSaveStorage(dir));
                sm.Load();
                sm.Data.statistics.highestWave = 42;
                Assert.IsTrue(sm.SafeSave());
                var again = new SaveManager(new FileSaveStorage(dir));
                Assert.AreEqual(SaveLoadStatus.Loaded, again.Load());
                Assert.AreEqual(42, again.Data.statistics.highestWave);
            }
            finally
            {
                if (System.IO.Directory.Exists(dir)) System.IO.Directory.Delete(dir, true);
            }
        }
    }
}
