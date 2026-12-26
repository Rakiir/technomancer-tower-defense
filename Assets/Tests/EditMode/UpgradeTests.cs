using NUnit.Framework;
using Technomancer.Core;

namespace Technomancer.Tests
{
    public class UpgradeTests
    {
        private static GameSession Rich(out Tower t, TowerType type = TowerType.Railgun)
        {
            var cfg = DefaultGameConfig.Create();
            cfg.economy.startingCredits = 5000;
            var s = new GameSession(cfg, 9);
            t = TestUtil.BuildNear(s, type, (s.Map.EntranceDistance + s.Map.ExitDistance) / 2f, out _);
            return s;
        }

        [Test]
        public void EveryTowerHasTwoDistinctFunctionalPaths()
        {
            var cfg = DefaultGameConfig.Create();
            foreach (var def in cfg.towers)
            {
                Assert.AreNotEqual(def.pathA.name, def.pathB.name);
                foreach (var spec in new[] { Specialization.PathA, Specialization.PathB })
                {
                    var base1 = UpgradeManager.ComputeStats(def, 1, Specialization.None);
                    var l2 = UpgradeManager.ComputeStats(def, 2, spec);
                    var l3 = UpgradeManager.ComputeStats(def, 3, spec);
                    Assert.IsFalse(StatsEqual(base1, l2), def.displayName + " " + spec + " level 2 must change stats");
                    Assert.IsFalse(StatsEqual(l2, l3), def.displayName + " " + spec + " level 3 must change stats");
                    Assert.Greater(Power(def, l3), Power(def, l2) * 0.999f, def.displayName + " " + spec + " L3 >= L2");
                }
                Assert.IsFalse(StatsEqual(UpgradeManager.ComputeStats(def, 2, Specialization.PathA), UpgradeManager.ComputeStats(def, 2, Specialization.PathB)));
            }
        }

        [Test]
        public void TowerTypesByCostListsEveryTowerCheapestFirst()
        {
            var cfg = DefaultGameConfig.Create();
            CollectionAssert.AreEqual(new[]
            {
                TowerType.MachineGun, TowerType.Burst, TowerType.Thumper,
                TowerType.Railgun, TowerType.Laser, TowerType.Sniper,
            }, cfg.TowerTypesByCost());

            // Follows the configured costs, and equal costs keep the enum order.
            foreach (var def in cfg.towers) def.cost = 50;
            cfg.Tower(TowerType.Sniper).cost = 10;
            CollectionAssert.AreEqual(new[]
            {
                TowerType.Sniper, TowerType.Railgun, TowerType.MachineGun,
                TowerType.Burst, TowerType.Thumper, TowerType.Laser,
            }, cfg.TowerTypesByCost());
        }

        // A crude power metric: dps * (1 + aoe + pierce + slow + width)
        private static float Power(TowerDefinition def, TowerStats s) =>
            s.EstimatedDps(def.attackMode) * (1f + s.aoeRadius + s.pierce + s.slowAmount + s.beamWidth + s.armorPierce * 0.05f + (s.executeMultiplier - 1f) * s.executeThreshold) * s.range;

        private static bool StatsEqual(TowerStats a, TowerStats b) => a.Equals(b);

        [Test]
        public void SpecializationSpecificEffects()
        {
            var c = DefaultGameConfig.Create();
            TowerStats S(TowerType t, Specialization p, int l) => UpgradeManager.ComputeStats(c.Tower(t), l, p);
            var rail = S(TowerType.Railgun, Specialization.None, 1);
            Assert.Greater(S(TowerType.Railgun, Specialization.PathA, 2).pierce, rail.pierce);
            Assert.Greater(S(TowerType.Railgun, Specialization.PathA, 2).armorPierce, rail.armorPierce);
            Assert.Greater(S(TowerType.Railgun, Specialization.PathB, 2).damage, rail.damage);
            Assert.Greater(S(TowerType.Railgun, Specialization.PathB, 2).cooldown, rail.cooldown);
            Assert.Less(S(TowerType.MachineGun, Specialization.PathA, 3).cooldown, S(TowerType.MachineGun, Specialization.None, 1).cooldown);
            Assert.Greater(S(TowerType.MachineGun, Specialization.PathB, 3).damage, S(TowerType.MachineGun, Specialization.None, 1).damage);
            Assert.Greater(S(TowerType.Burst, Specialization.PathA, 2).aoeRadius, S(TowerType.Burst, Specialization.None, 1).aoeRadius);
            Assert.Greater(S(TowerType.Burst, Specialization.PathB, 2).damage, S(TowerType.Burst, Specialization.PathA, 2).damage);
            Assert.Greater(S(TowerType.Thumper, Specialization.PathA, 2).range, S(TowerType.Thumper, Specialization.None, 1).range);
            Assert.Greater(S(TowerType.Thumper, Specialization.PathB, 2).slowAmount, 0f);
            Assert.Greater(S(TowerType.Laser, Specialization.PathA, 2).damage, S(TowerType.Laser, Specialization.PathB, 2).damage);
            Assert.Greater(S(TowerType.Laser, Specialization.PathB, 2).beamWidth, S(TowerType.Laser, Specialization.None, 1).beamWidth);
            Assert.Greater(S(TowerType.Sniper, Specialization.PathA, 2).executeMultiplier, 1f);
            Assert.Greater(S(TowerType.Sniper, Specialization.PathB, 2).pierce, 0);
        }

        [Test]
        public void UpgradePathIsMutuallyExclusiveAndCapsAtLevelThree()
        {
            var s = Rich(out var t);
            Assert.AreEqual(UpgradeResult.Success, s.TryUpgradeTower(t, Specialization.PathB));
            Assert.AreEqual(2, t.Level);
            Assert.AreEqual(Specialization.PathB, t.Specialization);
            Assert.AreEqual(UpgradeResult.WrongPath, s.TryUpgradeTower(t, Specialization.PathA));
            Assert.AreEqual(UpgradeResult.Success, s.TryUpgradeTower(t, Specialization.PathB));
            Assert.AreEqual(3, t.Level);
            Assert.AreEqual(UpgradeResult.MaxLevel, s.TryUpgradeTower(t, Specialization.PathB));
            Assert.AreEqual(UpgradeResult.InvalidPath, s.TryUpgradeTower(t, Specialization.None));
        }

        [Test]
        public void UpgradesCostCreditsAndApplyImmediately()
        {
            var s = Rich(out var t, TowerType.MachineGun);
            int before = s.Economy.Credits;
            float cd = t.Stats.cooldown;
            var buffer = new UpgradeOption[2];
            int n = s.Upgrades.GetOptions(t, buffer);
            Assert.AreEqual(2, n, "inspect both specialisations before buying");
            Assert.AreEqual(Specialization.PathA, buffer[0].path);
            Assert.Less(buffer[0].upgradedStats.cooldown, buffer[0].currentStats.cooldown, "preview shows the effect");
            Assert.AreEqual(UpgradeResult.Success, s.TryUpgradeTower(t, Specialization.PathA));
            Assert.AreEqual(before - buffer[0].cost, s.Economy.Credits);
            Assert.Less(t.Stats.cooldown, cd);
            Assert.AreEqual(1, s.Upgrades.GetOptions(t, buffer));
            Assert.AreEqual(3, buffer[0].targetLevel);
        }

        [Test]
        public void UpgradeFailsWithoutCredits()
        {
            var cfg = DefaultGameConfig.Create();
            var s = new GameSession(cfg, 9);
            var t = TestUtil.BuildNear(s, TowerType.Railgun, (s.Map.EntranceDistance + s.Map.ExitDistance) / 2f, out _);
            while (s.Economy.Credits >= cfg.Tower(TowerType.Railgun).pathA.level2.cost)
                s.Economy.TrySpend(1, CreditSink.TowerConstruction);
            int credits = s.Economy.Credits;
            Assert.AreEqual(UpgradeResult.InsufficientCredits, s.TryUpgradeTower(t, Specialization.PathA));
            Assert.AreEqual(1, t.Level);
            Assert.AreEqual(credits, s.Economy.Credits);
        }

        [Test]
        public void SellingRefundsSeventyPercentOfTotalInvestment()
        {
            var s = Rich(out var t, TowerType.Sniper);
            s.TryUpgradeTower(t, Specialization.PathA);
            s.TryUpgradeTower(t, Specialization.PathA);
            var d = s.Config.Tower(TowerType.Sniper);
            int invested = d.cost + d.pathA.level2.cost + d.pathA.level3.cost;
            Assert.AreEqual(invested, t.Invested);
            int before = s.Economy.Credits;
            int refund = s.SellTower(t);
            Assert.AreEqual((int)System.Math.Floor(invested * 0.7f), refund);
            Assert.AreEqual(before + refund, s.Economy.Credits);
            Assert.AreEqual(0, s.Towers.Count);
            Assert.AreEqual(0, s.SellTower(t), "cannot sell twice");
            Assert.IsTrue(s.Economy.IsConsistent);
        }
    }
}
