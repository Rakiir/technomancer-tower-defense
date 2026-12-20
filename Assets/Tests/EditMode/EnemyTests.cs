using NUnit.Framework;
using Technomancer.Core;

namespace Technomancer.Tests
{
    public class EnemyTests
    {
        [TestCase(EnemyType.Standard)]
        [TestCase(EnemyType.Scout)]
        [TestCase(EnemyType.Tank)]
        [TestCase(EnemyType.Armored)]
        public void EnemyMovesAlongRoadAtItsSpeed(EnemyType type)
        {
            var cfg = DefaultGameConfig.Create();
            var s = new GameSession(cfg, 7);
            var e = s.DebugSpawn(type, 0f);
            TestUtil.Run(s, 4f);
            Assert.AreEqual(cfg.Enemy(type).speed * 4f, e.Distance, 0.05f);
            Assert.AreEqual(e.Position, s.Map.Road.Sample(e.Distance));
        }

        [Test]
        public void EnemyTypesHaveDistinctRoles()
        {
            var c = DefaultGameConfig.Create();
            var std = c.Enemy(EnemyType.Standard); var scout = c.Enemy(EnemyType.Scout);
            var tank = c.Enemy(EnemyType.Tank); var armored = c.Enemy(EnemyType.Armored);
            Assert.Greater(scout.speed, std.speed);
            Assert.Less(scout.maxHealth, std.maxHealth);
            Assert.Less(tank.speed, std.speed);
            Assert.Greater(tank.maxHealth, std.maxHealth * 3f);
            Assert.Greater(armored.armor, tank.armor);
            Assert.Greater(armored.damageResistance, 0f);
            Assert.That(armored.speed, Is.InRange(tank.speed, scout.speed));
        }

        [Test]
        public void ReachingExitRemovesExactlyOneLife()
        {
            var cfg = DefaultGameConfig.Create();
            var s = new GameSession(cfg, 3);
            int escaped = 0;
            s.Events.EnemyEscaped += _ => escaped++;
            s.DebugSpawn(EnemyType.Scout, s.Map.Road.Length - 0.5f);
            TestUtil.Run(s, 1f);
            Assert.AreEqual(1, escaped);
            Assert.AreEqual(cfg.economy.startingLives - 1, s.Lives);
            Assert.AreEqual(0, s.Enemies.Count);
            TestUtil.Run(s, 1f);
            Assert.AreEqual(cfg.economy.startingLives - 1, s.Lives, "no regeneration and no double-counting");
        }

        [Test]
        public void LosingAllLivesEndsRunAndStopsSpawning()
        {
            var cfg = DefaultGameConfig.Create();
            var s = new GameSession(cfg, 3);
            bool ended = false;
            s.Events.RunEnded += () => ended = true;
            for (int i = 0; i < 20; i++) s.DebugSpawn(EnemyType.Scout, s.Map.Road.Length - 0.2f - i * 0.01f);
            s.StartNextWave();
            TestUtil.Run(s, 1f);
            Assert.IsTrue(ended);
            Assert.AreEqual(0, s.Lives);
            Assert.AreEqual(RunPhase.Over, s.Phase);
            Assert.IsTrue(s.Waves.Stopped);
            int count = s.Enemies.Count;
            TestUtil.Run(s, 5f);
            Assert.AreEqual(count, s.Enemies.Count, "no further spawns after game over");
        }

        [Test]
        public void DeathAwardsCreditsAndScoreExactlyOnce()
        {
            var cfg = DefaultGameConfig.Create();
            var s = new GameSession(cfg, 3);
            var e = s.DebugSpawn(EnemyType.Standard, 5f);
            int credits0 = s.Economy.Credits;
            int kills = 0;
            s.Events.EnemyKilled += (en, t) => kills++;
            s.ApplyDamage(e, DamageInfo.Simple(1000f));
            s.ApplyDamage(e, DamageInfo.Simple(1000f));
            Assert.AreEqual(1, kills);
            Assert.IsFalse(e.IsAlive);
            Assert.AreEqual(credits0 + cfg.Enemy(EnemyType.Standard).creditReward, s.Economy.Credits);
            Assert.AreEqual(cfg.Enemy(EnemyType.Standard).scorePoints, s.Score.Score);
            TestUtil.Run(s, TestUtil.Dt);
            Assert.AreEqual(0, s.Enemies.Count, "dead enemies are removed and pooled");
        }

        [Test]
        public void ArmoredResistsLowDamageHitsMoreThanHighDamageHits()
        {
            var cfg = DefaultGameConfig.Create();
            var s = new GameSession(cfg, 3);
            var armored = s.DebugSpawn(EnemyType.Armored, 5f, 100f);
            float small = DamageCalculator.Compute(DamageInfo.Simple(3f), armored) / 3f;
            float big = DamageCalculator.Compute(DamageInfo.Simple(50f), armored) / 50f;
            Assert.Less(small, 0.2f);
            Assert.Greater(big, 0.65f);
            var standard = s.DebugSpawn(EnemyType.Standard, 5f);
            Assert.AreEqual(3f, DamageCalculator.Compute(DamageInfo.Simple(3f), standard), 1e-5f);
        }

        [Test]
        public void ArmorPierceAndExecuteAreApplied()
        {
            var cfg = DefaultGameConfig.Create();
            var s = new GameSession(cfg, 3);
            var armored = s.DebugSpawn(EnemyType.Armored, 5f, 100f);
            var info = DamageInfo.Simple(10f);
            float plain = DamageCalculator.Compute(info, armored);
            info.armorPierce = 10f;
            Assert.Greater(DamageCalculator.Compute(info, armored), plain);
            var std = s.DebugSpawn(EnemyType.Standard, 5f);
            var exec = DamageInfo.Simple(10f);
            exec.executeThreshold = 0.5f;
            exec.executeMultiplier = 3f;
            Assert.AreEqual(10f, DamageCalculator.Compute(exec, std), 1e-4f);
            std.Health = std.MaxHealth * 0.4f;
            Assert.AreEqual(30f, DamageCalculator.Compute(exec, std), 1e-4f);
        }

        [Test]
        public void SlowReducesSpeedTemporarily()
        {
            var cfg = DefaultGameConfig.Create();
            var s = new GameSession(cfg, 3);
            var e = s.DebugSpawn(EnemyType.Standard, 2f);
            var info = DamageInfo.Simple(0.01f);
            info.slowAmount = 0.5f;
            info.slowDuration = 1f;
            s.ApplyDamage(e, info);
            Assert.AreEqual(e.BaseSpeed * 0.5f, e.CurrentSpeed, 1e-4f);
            TestUtil.Run(s, 1.1f);
            Assert.AreEqual(e.BaseSpeed, e.CurrentSpeed, 1e-4f);
        }

        [Test]
        public void EnemiesArePooled()
        {
            var cfg = DefaultGameConfig.Create();
            var s = new GameSession(cfg, 3);
            int created = s.EnemyPoolCreated;
            for (int round = 0; round < 5; round++)
            {
                for (int i = 0; i < 30; i++) s.ApplyDamage(s.DebugSpawn(EnemyType.Scout, 3f), DamageInfo.Simple(999f));
                TestUtil.Run(s, TestUtil.Dt);
            }
            Assert.AreEqual(created, s.EnemyPoolCreated, "pool pre-warm should cover 30 concurrent enemies");
        }
    }
}
