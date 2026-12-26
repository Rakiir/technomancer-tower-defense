using System;
using System.Collections.Generic;

namespace Technomancer.Core
{
    /// <summary>
    /// Complete set of gameplay data for a run. Built either from ScriptableObjects (Unity)
    /// or from <see cref="DefaultGameConfig"/> (tests / fallback).
    /// </summary>
    public sealed class GameConfig
    {
        public readonly TowerDefinition[] towers = new TowerDefinition[EnumMeta.TowerTypeCount];
        public readonly EnemyDefinition[] enemies = new EnemyDefinition[EnumMeta.EnemyTypeCount];
        public MapSettings map = new MapSettings();
        public WaveSettings waves = new WaveSettings();
        public EconomySettings economy = new EconomySettings();
        public ScoringSettings scoring = new ScoringSettings();
        public SimulationSettings simulation = new SimulationSettings();

        public TowerDefinition Tower(TowerType t) => towers[(int)t];
        public EnemyDefinition Enemy(EnemyType t) => enemies[(int)t];

        /// <summary>All tower types from cheapest to most expensive; equal costs keep the enum order.</summary>
        public TowerType[] TowerTypesByCost()
        {
            var types = new TowerType[towers.Length];
            for (int i = 0; i < types.Length; i++) types[i] = (TowerType)i;
            Array.Sort(types, (a, b) =>
            {
                int byCost = Tower(a).cost.CompareTo(Tower(b).cost);
                return byCost != 0 ? byCost : a.CompareTo(b);
            });
            return types;
        }

        /// <summary>Returns a list of configuration problems; empty when the config is usable.</summary>
        public List<string> Validate()
        {
            var errors = new List<string>();
            for (int i = 0; i < towers.Length; i++)
            {
                var t = towers[i];
                if (t == null) { errors.Add("Missing tower definition " + (TowerType)i); continue; }
                if ((int)t.type != i) errors.Add("Tower slot " + i + " holds " + t.type);
                if (t.cost <= 0) errors.Add(t.displayName + ": cost must be positive");
                if (t.range <= 0) errors.Add(t.displayName + ": range must be positive");
                if (t.cooldown <= 0) errors.Add(t.displayName + ": cooldown must be positive");
                if (t.shotsPerBurst < 1) errors.Add(t.displayName + ": shotsPerBurst must be >= 1");
                if (t.attackMode == AttackMode.Projectile && t.projectileSpeed <= 0) errors.Add(t.displayName + ": projectile speed must be positive");
                if (t.attackMode == AttackMode.Beam && (t.beamDuration <= 0 || t.beamTickInterval <= 0)) errors.Add(t.displayName + ": invalid beam timings");
                if (t.pathA.level2.cost <= 0 || t.pathA.level3.cost <= 0 || t.pathB.level2.cost <= 0 || t.pathB.level3.cost <= 0)
                    errors.Add(t.displayName + ": upgrade costs must be positive");
            }
            for (int i = 0; i < enemies.Length; i++)
            {
                var e = enemies[i];
                if (e == null) { errors.Add("Missing enemy definition " + (EnemyType)i); continue; }
                if ((int)e.type != i) errors.Add("Enemy slot " + i + " holds " + e.type);
                if (e.maxHealth <= 0) errors.Add(e.displayName + ": health must be positive");
                if (e.speed <= 0) errors.Add(e.displayName + ": speed must be positive");
                if (e.waveCost <= 0) errors.Add(e.displayName + ": wave cost must be positive");
                if (e.damageResistance < 0 || e.damageResistance > 0.9f) errors.Add(e.displayName + ": resistance must be in [0, 0.9]");
            }
            if (map.minTurns < 1 || map.maxTurns < map.minTurns) errors.Add("Map turns must satisfy 1 <= minTurns <= maxTurns");
            if (map.minLegLength < map.minSectionSeparation) errors.Add("Map minLegLength must be at least minSectionSeparation");
            if (economy.startingLives <= 0) errors.Add("Starting lives must be positive");
            if (economy.sellRefundFraction < 0 || economy.sellRefundFraction > 1) errors.Add("Sell refund must be within [0,1]");
            if (simulation.fixedTimeStep <= 0) errors.Add("Fixed time step must be positive");
            if (simulation.gameSpeeds == null || simulation.gameSpeeds.Length == 0) errors.Add("At least one game speed required");
            return errors;
        }
    }
}
