using System.Linq;
using NUnit.Framework;
using Technomancer.Core;

namespace Technomancer.Tests
{
    public class WaveEconomyTests
    {
        [Test]
        public void EnemyIntroductionFollowsSchedule()
        {
            var cfg = DefaultGameConfig.Create();
            for (int seed = 1; seed <= 25; seed++)
            {
                var gen = new WaveGenerator(cfg, seed);
                for (int w = 1; w <= 3; w++)
                {
                    var p = gen.Generate(w);
                    Assert.AreEqual(0, p.Counts[(int)EnemyType.Tank], "no tanks before wave 4");
                    Assert.AreEqual(0, p.Counts[(int)EnemyType.Armored], "no armored before wave 8");
                }
                for (int w = 4; w <= 7; w++)
                    Assert.AreEqual(0, gen.Generate(w).Counts[(int)EnemyType.Armored]);
                Assert.Greater(gen.Generate(4).Counts[(int)EnemyType.Tank], 0, "tanks debut on wave 4");
                Assert.Greater(gen.Generate(8).Counts[(int)EnemyType.Armored], 0, "armored debut on wave 8");
            }
        }

        [Test]
        public void BudgetQuantityAndDifficultyGrow()
        {
            var cfg = DefaultGameConfig.Create();
            var gen = new WaveGenerator(cfg, 5);
            float prevBudget = 0;
            for (int w = 1; w <= 80; w++)
            {
                var p = gen.Generate(w);
                Assert.Greater(p.Budget, prevBudget);
                prevBudget = p.Budget;
                Assert.LessOrEqual(p.SpentBudget, p.Budget + 1e-3f);
                Assert.Greater(p.SpentBudget, p.Budget - 2.01f, "budget is (nearly) fully spent");
                for (int i = 1; i < p.Spawns.Count; i++) Assert.GreaterOrEqual(p.Spawns[i].time, p.Spawns[i - 1].time);
            }
            Assert.Greater(gen.Generate(30).TotalEnemies, gen.Generate(5).TotalEnemies * 2);
            Assert.Greater(gen.HealthMultiplierFor(30), gen.HealthMultiplierFor(10));
            Assert.Less(gen.HealthMultiplierFor(50), 10f, "avoid excessive health inflation");
            Assert.Greater(gen.BudgetFor(50) / gen.BudgetFor(1), gen.HealthMultiplierFor(50), "quantity grows faster than health");
            Assert.LessOrEqual(gen.SpeedMultiplierFor(500), cfg.waves.maxSpeedMultiplier);
            // Composition shifts toward tougher enemies.
            float Share(int w) { var p = gen.Generate(w); return (p.Counts[2] * 5f + p.Counts[3] * 8f) / p.SpentBudget; }
            Assert.Greater(Share(60), Share(10));
        }

        [Test]
        public void WaveGenerationIsDeterministicAndEndless()
        {
            var cfg = DefaultGameConfig.Create();
            var a = new WaveGenerator(cfg, 77);
            var b = new WaveGenerator(cfg, 77);
            for (int w = 1; w <= 300; w++)
            {
                var pa = a.Generate(w); var pb = b.Generate(w);
                Assert.AreEqual(pa.TotalEnemies, pb.TotalEnemies);
                Assert.Greater(pa.TotalEnemies, 0);
            }
        }

        [Test]
        public void EnemiesArriveInGroups()
        {
            var cfg = DefaultGameConfig.Create();
            var p = new WaveGenerator(cfg, 3).Generate(10);
            Assert.Greater(p.GroupCount, 2);
            Assert.Greater(p.Duration, 5f, "not all at once");
        }

        [Test]
        public void WaveCompletionGivesRewardAndIntermissionThenAutoStarts()
        {
            var cfg = DefaultGameConfig.Create();
            var s = new GameSession(cfg, 4);
            Assert.AreEqual(RunPhase.Preparing, s.Phase);
            int completedWave = 0, reward = 0;
            s.Events.WaveCompleted += (w, r) => { completedWave = w; reward = r; };
            Assert.IsTrue(s.StartNextWave());
            Assert.AreEqual(RunPhase.WaveActive, s.Phase);
            // Kill everything as it spawns.
            s.Events.EnemySpawned += e => s.ApplyDamage(e, DamageInfo.Simple(1e9f));
            int guard = 0;
            while (s.Phase == RunPhase.WaveActive && guard++ < 100000) s.Tick(TestUtil.Dt);
            Assert.AreEqual(1, completedWave);
            Assert.AreEqual(cfg.economy.waveCompletionBase + cfg.economy.waveCompletionPerWave, reward);
            Assert.AreEqual(RunPhase.Intermission, s.Phase);
            Assert.IsFalse(s.StartNextWave() == false);
            Assert.AreEqual(2, s.WaveNumber);
            while (s.Phase == RunPhase.WaveActive) s.Tick(TestUtil.Dt);
            Assert.AreEqual(RunPhase.Intermission, s.Phase);
            TestUtil.Run(s, cfg.waves.intermissionDuration + 0.1f);
            Assert.AreEqual(3, s.WaveNumber, "intermission expiry starts the next wave automatically");
        }

        [Test]
        public void EarlyStartGivesBonusCreditsAndPoints()
        {
            var cfg = DefaultGameConfig.Create();
            var s = new GameSession(cfg, 4);
            s.Events.EnemySpawned += e => s.ApplyDamage(e, DamageInfo.Simple(1e9f));
            s.StartNextWave();
            while (s.Phase == RunPhase.WaveActive) s.Tick(TestUtil.Dt);
            TestUtil.Run(s, 5f);
            int credits = s.Economy.Credits;
            long score = s.Score.Score;
            int preview = s.EarlyStartBonusPreview;
            float remaining = s.IntermissionRemaining;
            Assert.Greater(preview, 0);
            s.StartNextWave();
            Assert.AreEqual(credits + preview, s.Economy.Credits);
            Assert.AreEqual(score + (long)System.Math.Round(remaining * cfg.scoring.earlyStartPointsPerSecond), s.Score.Score);
        }

        [Test]
        public void StartWaveIsRejectedWhileWaveActive()
        {
            var s = new GameSession(DefaultGameConfig.Create(), 4);
            Assert.IsTrue(s.StartNextWave());
            Assert.IsFalse(s.StartNextWave());
        }

        [Test]
        public void EconomyValidatesTransactions()
        {
            var e = new EconomyManager(100);
            Assert.IsFalse(e.TrySpend(101, CreditSink.TowerConstruction));
            Assert.AreEqual(100, e.Credits);
            Assert.IsTrue(e.TrySpend(100, CreditSink.TowerConstruction));
            Assert.AreEqual(0, e.Credits);
            Assert.Throws<System.ArgumentOutOfRangeException>(() => e.Earn(-5, CreditSource.EnemyKill));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => e.TrySpend(-5, CreditSink.TowerUpgrade));
            e.Earn(40, CreditSource.EnemyKill);
            Assert.IsTrue(e.IsConsistent);
        }

        [Test]
        public void BuildingRequiresCreditsAndValidSpot()
        {
            var cfg = DefaultGameConfig.Create();
            cfg.economy.startingCredits = 60;
            var s = new GameSession(cfg, 4);
            Vec2 spot = MapGenerationTests.FindBuildable(s);
            Assert.AreEqual(BuildResult.InsufficientCredits, s.TryBuildTower(TowerType.Sniper, spot, out _));
            Assert.AreEqual(60, s.Economy.Credits);
            Assert.AreEqual(BuildResult.InvalidPlacement, s.TryBuildTower(TowerType.MachineGun, s.Map.Road.Sample(10f), out _));
            Assert.AreEqual(BuildResult.Success, s.TryBuildTower(TowerType.MachineGun, spot, out _));
            Assert.AreEqual(60 - cfg.Tower(TowerType.MachineGun).cost, s.Economy.Credits);
        }

        [Test]
        public void AllRunsStartWithIdenticalEconomy()
        {
            var cfg = DefaultGameConfig.Create();
            var a = new GameSession(cfg, 1);
            var b = new GameSession(cfg, 999);
            Assert.AreEqual(a.Economy.Credits, b.Economy.Credits);
            Assert.AreEqual(a.Lives, b.Lives);
            Assert.AreEqual(20, a.Lives);
        }
    }
}
