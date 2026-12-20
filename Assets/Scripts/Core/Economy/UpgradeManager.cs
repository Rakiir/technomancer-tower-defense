using System;

namespace Technomancer.Core
{
    /// <summary>A purchasable upgrade, used to inspect an upgrade before buying it.</summary>
    public struct UpgradeOption
    {
        public Specialization path;
        public int targetLevel;
        public int cost;
        public string pathName;
        public string pathDescription;
        public string summary;
        public TowerStats currentStats;
        public TowerStats upgradedStats;
        public bool affordable;
    }

    public enum UpgradeResult
    {
        Success = 0,
        MaxLevel = 1,
        WrongPath = 2,
        InsufficientCredits = 3,
        InvalidPath = 4,
    }

    /// <summary>
    /// Tower levels and specialisations. Level 1 is the base tower, level 2 chooses one of two
    /// mutually exclusive paths, level 3 enhances the chosen path. No resets during a run.
    /// </summary>
    public sealed class UpgradeManager
    {
        public const int MaxLevel = 3;
        private readonly EconomyManager _economy;

        public UpgradeManager(EconomyManager economy)
        {
            _economy = economy;
        }

        public static TowerStats ComputeStats(TowerDefinition def, int level, Specialization spec)
        {
            var s = new TowerStats
            {
                damage = def.damage,
                range = def.range,
                cooldown = def.cooldown,
                shotsPerBurst = Math.Max(1, def.shotsPerBurst),
                shotInterval = def.shotInterval,
                projectileSpeed = def.projectileSpeed,
                projectileRadius = def.projectileRadius,
                aoeRadius = def.aoeRadius,
                aoeDamageFraction = def.aoeDamageFraction,
                pierce = def.pierce,
                armorPierce = def.armorPierce,
                beamDuration = def.beamDuration,
                beamWidth = def.beamWidth,
                beamTickInterval = def.beamTickInterval,
                slowAmount = 0f,
                slowDuration = 0f,
                executeThreshold = 0f,
                executeMultiplier = 1f,
                turnSpeed = def.turnSpeed,
                aimTolerance = def.aimTolerance,
            };
            if (level <= 1 || spec == Specialization.None) return s;

            var path = def.GetPath(spec);
            StatModifiers m = level >= 3 ? path.level3.modifiers : path.level2.modifiers;
            s.damage *= m.damageMultiplier;
            s.cooldown *= m.cooldownMultiplier;
            s.shotInterval *= m.shotIntervalMultiplier;
            s.range *= m.rangeMultiplier;
            s.aoeRadius += m.aoeRadiusBonus;
            s.pierce += m.pierceBonus;
            s.armorPierce += m.armorPierceBonus;
            s.slowAmount = m.slowAmount;
            s.slowDuration = m.slowDuration;
            s.executeThreshold = m.executeThreshold;
            s.executeMultiplier = Math.Max(1f, m.executeMultiplier);
            s.beamWidth *= m.beamWidthMultiplier;
            s.beamDuration *= m.beamDurationMultiplier;
            return s;
        }

        /// <summary>Number of options (0, 1 or 2) available for the tower's next level.</summary>
        public int GetOptions(Tower tower, UpgradeOption[] buffer)
        {
            if (tower.Level >= MaxLevel) return 0;
            if (tower.Level == 1)
            {
                buffer[0] = MakeOption(tower, Specialization.PathA, 2);
                buffer[1] = MakeOption(tower, Specialization.PathB, 2);
                return 2;
            }
            buffer[0] = MakeOption(tower, tower.Specialization, 3);
            return 1;
        }

        public UpgradeOption MakeOption(Tower tower, Specialization path, int targetLevel)
        {
            var def = tower.Definition;
            var spec = def.GetPath(path);
            var lvl = targetLevel >= 3 ? spec.level3 : spec.level2;
            return new UpgradeOption
            {
                path = path,
                targetLevel = targetLevel,
                cost = lvl.cost,
                pathName = spec.name,
                pathDescription = spec.description,
                summary = lvl.summary,
                currentStats = tower.Stats,
                upgradedStats = ComputeStats(def, targetLevel, path),
                affordable = _economy.CanAfford(lvl.cost),
            };
        }

        public UpgradeResult Validate(Tower tower, Specialization path)
        {
            if (path == Specialization.None) return UpgradeResult.InvalidPath;
            if (tower.Level >= MaxLevel) return UpgradeResult.MaxLevel;
            if (tower.Level >= 2 && tower.Specialization != path) return UpgradeResult.WrongPath;
            int cost = MakeOption(tower, path, tower.Level + 1).cost;
            if (!_economy.CanAfford(cost)) return UpgradeResult.InsufficientCredits;
            return UpgradeResult.Success;
        }

        public UpgradeResult TryUpgrade(Tower tower, Specialization path)
        {
            var v = Validate(tower, path);
            if (v != UpgradeResult.Success) return v;
            int cost = MakeOption(tower, path, tower.Level + 1).cost;
            if (!_economy.TrySpend(cost, CreditSink.TowerUpgrade)) return UpgradeResult.InsufficientCredits;
            tower.Level += 1;
            tower.Specialization = path;
            tower.Invested += cost;
            tower.Stats = ComputeStats(tower.Definition, tower.Level, tower.Specialization);
            return UpgradeResult.Success;
        }
    }
}
