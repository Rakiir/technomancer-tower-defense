using System.Collections.Generic;
using NUnit.Framework;
using Technomancer.Core;

namespace Technomancer.Tests
{
    public class TowerCombatTests
    {
        private static List<float> RecordFireTimes(GameSession s, Tower t)
        {
            var times = new List<float>();
            s.Events.TowerFired += tw => { if (tw == t) times.Add(s.SimTime); };
            return times;
        }

        private static float RoadDistanceNear(GameSession s, Vec2 p)
        {
            float best = 0f, bestD = float.MaxValue;
            for (int i = 0; i < s.Map.Road.PointCount; i++)
            {
                float d = Vec2.Distance(s.Map.Road.Point(i), p);
                if (d < bestD) { bestD = d; best = s.Map.Road.DistanceAt(i); }
            }
            return best;
        }

        private static GameSession Setup(TowerType type, out Tower tower, out float targetDistance)
        {
            var s = new GameSession(TestUtil.StationaryEnemies(), 21);
            float mid = (s.Map.EntranceDistance + s.Map.ExitDistance) * 0.5f;
            tower = TestUtil.BuildNear(s, type, mid, out var roadPoint);
            targetDistance = RoadDistanceNear(s, roadPoint);
            return s;
        }

        [TestCase(TowerType.Railgun)]
        [TestCase(TowerType.MachineGun)]
        [TestCase(TowerType.Burst)]
        [TestCase(TowerType.Thumper)]
        [TestCase(TowerType.Laser)]
        [TestCase(TowerType.Sniper)]
        public void EveryTowerKillsEnemiesInRange(TowerType type)
        {
            var cfg = DefaultGameConfig.Create();
            foreach (var e in cfg.enemies) e.speed = 0.0001f;
            cfg.economy.startingCredits = 10000;
            var s = new GameSession(cfg, 21);
            float mid = (s.Map.EntranceDistance + s.Map.ExitDistance) * 0.5f;
            var tower = TestUtil.BuildNear(s, type, mid, out var rp);
            var e1 = s.DebugSpawn(EnemyType.Standard, RoadDistanceNear(s, rp));
            int kills = 0;
            s.Events.EnemyKilled += (e, t) => { if (t == tower) kills++; };
            TestUtil.Run(s, 25f);
            Assert.AreEqual(1, kills, type + " should kill a standard enemy in range");
            Assert.AreEqual(1, tower.Kills);
            Assert.Greater(tower.DamageDealt, 0f);
        }

        [Test]
        public void RailgunFiresAboutEveryThreeSeconds()
        {
            var s = Setup(TowerType.Railgun, out var t, out float d);
            s.DebugSpawn(EnemyType.Tank, d);
            var times = RecordFireTimes(s, t);
            TestUtil.Run(s, 30.5f);
            Assert.That(times.Count, Is.InRange(10, 11));
            for (int i = 1; i < times.Count; i++) Assert.AreEqual(3f, times[i] - times[i - 1], 0.05f);
        }

        [Test]
        public void MachineGunFiresFiveToTenShotsPerSecond()
        {
            var s = Setup(TowerType.MachineGun, out var t, out float d);
            s.DebugSpawn(EnemyType.Tank, d);
            var times = RecordFireTimes(s, t);
            TestUtil.Run(s, 10f);
            float rate = (times.Count - 1) / (times[times.Count - 1] - times[0]);
            Assert.That(rate, Is.InRange(5f, 10f));
        }

        [Test]
        public void BurstFiresThreeShotsHalfSecondApartThenCoolsDown()
        {
            var s = Setup(TowerType.Burst, out var t, out float d);
            s.DebugSpawn(EnemyType.Tank, d);
            var times = RecordFireTimes(s, t);
            TestUtil.Run(s, 7.5f);
            Assert.GreaterOrEqual(times.Count, 6);
            Assert.AreEqual(0.5f, times[1] - times[0], 0.04f);
            Assert.AreEqual(0.5f, times[2] - times[1], 0.04f);
            Assert.AreEqual(3f, times[3] - times[2], 0.05f);
            Assert.AreEqual(0.5f, times[4] - times[3], 0.04f);
        }

        [Test]
        public void BurstProjectilesDealAreaDamage()
        {
            var s = Setup(TowerType.Burst, out var t, out float d);
            var a = s.DebugSpawn(EnemyType.Standard, d);
            var b = s.DebugSpawn(EnemyType.Standard, d + 0.3f);  // inside 0.5 AOE
            var far = s.DebugSpawn(EnemyType.Standard, d + 4f); // outside AOE
            float farHealth = far.Health;
            TestUtil.Run(s, 1.2f);
            Assert.Less(a.Health, a.MaxHealth);
            Assert.Less(b.Health, b.MaxHealth);
            if (!Targeting.InRange(t.Position, t.Stats.range, far))
                Assert.AreEqual(farHealth, far.Health, "enemy outside the blast and range is untouched");
        }

        [Test]
        public void ThumperDamagesAllEnemiesWithinRadiusOnly()
        {
            var s = Setup(TowerType.Thumper, out var t, out float d);
            var inside = new List<Enemy>();
            for (int i = -2; i <= 2; i++) inside.Add(s.DebugSpawn(EnemyType.Standard, d + i * 0.25f));
            var outside = s.DebugSpawn(EnemyType.Standard, d + 12f);
            var times = RecordFireTimes(s, t);
            TestUtil.Run(s, 5f);
            foreach (var e in inside)
                if (Targeting.InRange(t.Position, t.Stats.range, e)) Assert.Less(e.Health, e.MaxHealth);
            if (!Targeting.InRange(t.Position, t.Stats.range, outside)) Assert.AreEqual(outside.MaxHealth, outside.Health);
            float rate = (times.Count - 1) / (times[times.Count - 1] - times[0]);
            Assert.That(rate, Is.InRange(1f, 2f), "Thumper fires 1-2 times per second");
        }

        [Test]
        public void LaserPiercesMultipleEnemiesAndCoolsDown()
        {
            var s = Setup(TowerType.Laser, out var t, out float d);
            var group = new List<Enemy>();
            // Close together, so that the beam covers several of them even where it runs straight across the road.
            for (int i = 0; i < 4; i++) group.Add(s.DebugSpawn(EnemyType.Standard, d + i * 0.1f));
            int starts = 0, ends = 0;
            float startTime = -1, endTime = -1, secondStart = -1;
            s.Events.BeamStarted += tw => { starts++; if (starts == 1) startTime = s.SimTime; else if (starts == 2) secondStart = s.SimTime; };
            s.Events.BeamEnded += tw => { ends++; if (ends == 1) endTime = s.SimTime; };
            TestUtil.Run(s, 16f);
            int damaged = 0;
            foreach (var e in group) if (e.Health < e.MaxHealth) damaged++;
            Assert.GreaterOrEqual(damaged, 2, "beam must damage multiple enemies along its length");
            Assert.AreEqual(t.Stats.beamDuration, endTime - startTime, 0.1f);
            Assert.That(secondStart - endTime, Is.InRange(7f, 10.1f), "7-10 s cooldown after activation");
        }

        [Test]
        public void SniperFiresLongBurstsWithCooldown()
        {
            var s = Setup(TowerType.Sniper, out var t, out float d);
            s.DebugSpawn(EnemyType.Tank, d);
            var times = RecordFireTimes(s, t);
            TestUtil.Run(s, 14f);
            int burst = t.Stats.shotsPerBurst;
            Assert.That(burst, Is.InRange(5, 8));
            for (int i = 1; i < burst; i++) Assert.AreEqual(0.5f, times[i] - times[i - 1], 0.04f);
            Assert.AreEqual(5f, times[burst] - times[burst - 1], 0.05f);
        }

        [Test]
        public void TowersStopWhenNoTargetsAndResumeAutomatically()
        {
            var s = Setup(TowerType.MachineGun, out var t, out float d);
            var times = RecordFireTimes(s, t);
            TestUtil.Run(s, 2f);
            Assert.AreEqual(0, times.Count, "no target, no fire");
            var e = s.DebugSpawn(EnemyType.Standard, d);
            TestUtil.Run(s, 1f);
            int fired = times.Count;
            Assert.Greater(fired, 0);
            s.ApplyDamage(e, DamageInfo.Simple(1e9f));
            TestUtil.Run(s, 0.5f); // in-flight shots may land, but no new ones
            int afterDeath = times.Count;
            TestUtil.Run(s, 2f);
            Assert.AreEqual(afterDeath, times.Count, "stops firing when target dies");
            s.DebugSpawn(EnemyType.Standard, d);
            TestUtil.Run(s, 1f);
            Assert.Greater(times.Count, afterDeath, "resumes with a new target");
        }

        [Test]
        public void TowerDoesNotFireAtEnemiesOutOfRange()
        {
            var s = Setup(TowerType.Burst, out var t, out float d);
            var e = s.DebugSpawn(EnemyType.Standard, d + 15f);
            if (Targeting.InRange(t.Position, t.Stats.range, e)) Assert.Ignore("map geometry put the far enemy in range");
            var times = RecordFireTimes(s, t);
            TestUtil.Run(s, 3f);
            Assert.AreEqual(0, times.Count);
        }

        [Test]
        public void TargetPrioritiesSelectExpectedEnemy()
        {
            var s = new GameSession(TestUtil.StationaryEnemies(100f), 21);
            var a = s.DebugSpawn(EnemyType.Standard, 10f); a.Health = 50f;
            var b = s.DebugSpawn(EnemyType.Standard, 12f); b.Health = 90f;
            var c = s.DebugSpawn(EnemyType.Standard, 11f); c.Health = 10f;
            var list = new List<Enemy> { a, b, c };
            Vec2 towerPos = a.Position;
            Assert.AreSame(b, Targeting.Select(TargetPriority.First, towerPos, 100f, list));
            Assert.AreSame(a, Targeting.Select(TargetPriority.Last, towerPos, 100f, list));
            Assert.AreSame(b, Targeting.Select(TargetPriority.Strongest, towerPos, 100f, list));
            Assert.AreSame(c, Targeting.Select(TargetPriority.Weakest, towerPos, 100f, list));
            Assert.AreSame(a, Targeting.Select(TargetPriority.Closest, towerPos, 100f, list));
            Assert.IsNull(Targeting.Select(TargetPriority.First, towerPos + new Vec2(500f, 0f), 1f, list));
        }

        [Test]
        public void TowerUsesItsPriorityInCombat()
        {
            var s = Setup(TowerType.Sniper, out var t, out float d);
            var near = s.DebugSpawn(EnemyType.Standard, d - 0.4f);
            var far = s.DebugSpawn(EnemyType.Standard, d + 0.4f);
            t.Priority = TargetPriority.Last;
            TestUtil.Run(s, 0.3f);
            Assert.AreSame(near, t.Target);
            t.Priority = TargetPriority.First;
            TestUtil.Run(s, 0.3f);
            Assert.AreSame(far, t.Target);
        }

        [Test]
        public void PiercingProjectileHitsMultipleEnemies()
        {
            var cfg = TestUtil.StationaryEnemies(1000f);
            var s = new GameSession(cfg, 21);
            var e1 = s.DebugSpawn(EnemyType.Standard, 20f);
            var e2 = s.DebugSpawn(EnemyType.Standard, 20f);
            var e3 = s.DebugSpawn(EnemyType.Standard, 20f);
            // Fire a projectile through all three using a temporary tower and upgraded stats.
            var t = TestUtil.BuildNear(s, TowerType.Railgun, 20f, out _);
            Assert.AreEqual(UpgradeResult.Success, s.TryUpgradeTower(t, Specialization.PathA));
            TestUtil.Run(s, 3.5f);
            int hit = 0;
            foreach (var e in new[] { e1, e2, e3 }) if (e.Health < e.MaxHealth) hit++;
            Assert.AreEqual(3, hit, "Penetrator rounds pierce stacked enemies");
        }

        [Test]
        public void FastProjectilesDoNotTunnelThroughEnemies()
        {
            Vec2 a = new Vec2(0f, 0f), b = new Vec2(10f, 0f);
            Assert.GreaterOrEqual(MathUtil.SegmentCircleHit(a, b, new Vec2(5f, 0.1f), 0.2f), 0f);
            Assert.Less(MathUtil.SegmentCircleHit(a, b, new Vec2(5f, 1f), 0.2f), 0f);
            Assert.Less(MathUtil.SegmentCircleHit(a, b, new Vec2(12f, 0f), 0.2f), 0f);
        }

        [Test]
        public void ProjectilesArePooledAndCleanedUp()
        {
            var s = Setup(TowerType.MachineGun, out var t, out float d);
            s.DebugSpawn(EnemyType.Tank, d);
            TestUtil.Run(s, 20f);
            int created = s.ProjectilePoolCreated;
            TestUtil.Run(s, 20f);
            Assert.AreEqual(created, s.ProjectilePoolCreated, "steady-state firing allocates no new projectiles");
            Assert.Less(s.Projectiles.Count, 20);
        }

        [Test]
        public void AllTowersHaveDistinctBehaviourProfiles()
        {
            var c = DefaultGameConfig.Create();
            var rail = c.Tower(TowerType.Railgun); var mg = c.Tower(TowerType.MachineGun); var burst = c.Tower(TowerType.Burst);
            var thump = c.Tower(TowerType.Thumper); var laser = c.Tower(TowerType.Laser); var sniper = c.Tower(TowerType.Sniper);
            Assert.Greater(rail.damage, sniper.damage);
            Assert.Greater(sniper.damage, burst.damage);
            Assert.Greater(burst.damage, mg.damage);
            Assert.Greater(laser.range, rail.range);
            Assert.Greater(sniper.range, rail.range);
            Assert.Less(burst.range, thump.range);
            Assert.Less(thump.range, mg.range);
            Assert.AreEqual(AttackMode.Pulse, thump.attackMode);
            Assert.AreEqual(AttackMode.Beam, laser.attackMode);
            Assert.AreEqual(3, burst.shotsPerBurst);
            Assert.Greater(burst.aoeRadius, 0f);
        }
    }
}
