using System;
using System.Collections.Generic;

namespace Technomancer.Core
{
    /// <summary>
    /// Budget-based endless wave generator. Each wave gets a difficulty budget that is spent on
    /// eligible enemy types (by wave cost). Enemies are scheduled in groups. Deterministic per
    /// (seed, wave number).
    /// </summary>
    public sealed class WaveGenerator
    {
        private readonly GameConfig _config;
        private readonly int _seed;
        private readonly List<EnemyType> _scratchTypes = new List<EnemyType>();
        private readonly List<float> _scratchWeights = new List<float>();

        public WaveGenerator(GameConfig config, int seed)
        {
            _config = config;
            _seed = seed;
        }

        public float BudgetFor(int wave)
        {
            var w = _config.waves;
            float n = Math.Max(0, wave - 1);
            return w.baseBudget + w.budgetPerWave * n + w.budgetCurve * (float)Math.Pow(n, w.budgetExponent);
        }

        public float HealthMultiplierFor(int wave)
        {
            var w = _config.waves;
            float n = Math.Max(0, wave - 1);
            return 1f + w.healthGrowthPerWave * n + w.healthGrowthQuadratic * n * n;
        }

        public float SpeedMultiplierFor(int wave)
        {
            var w = _config.waves;
            float n = Math.Max(0, wave - 1);
            return Math.Min(w.maxSpeedMultiplier, 1f + w.speedGrowthPerWave * n);
        }

        public float RewardMultiplierFor(int wave)
        {
            float n = Math.Max(0, wave - 1);
            return 1f / (1f + Math.Max(0f, _config.waves.rewardDecayPerWave) * n);
        }

        public bool IsEligible(EnemyDefinition def, int wave) => wave >= def.firstWave;

        public WavePlan Generate(int wave)
        {
            if (wave < 1) throw new ArgumentOutOfRangeException(nameof(wave));
            var ws = _config.waves;
            var rng = Rng.Derive(_seed, wave * 7919 + 13);
            var plan = new WavePlan
            {
                Number = wave,
                Budget = BudgetFor(wave),
                HealthMultiplier = HealthMultiplierFor(wave),
                SpeedMultiplier = SpeedMultiplierFor(wave),
                RewardMultiplier = RewardMultiplierFor(wave),
            };
            int armorSteps = ws.armorGrowthInterval > 0 ? (wave - 1) / ws.armorGrowthInterval : 0;
            for (int i = 0; i < EnumMeta.EnemyTypeCount; i++)
                plan.ArmorBonus[i] = _config.enemies[i].armorGrowth * armorSteps;

            // Newly introduced enemy types get a guaranteed showcase group on their debut wave.
            var groups = new List<KeyValuePair<EnemyType, int>>();
            float budget = plan.Budget;
            for (int i = 0; i < EnumMeta.EnemyTypeCount; i++)
            {
                var def = _config.enemies[i];
                if (def.firstWave == wave && def.firstWave > 1 && budget >= def.waveCost * 2)
                {
                    int count = Math.Max(1, Math.Min(3, (int)(budget * 0.35f / def.waveCost)));
                    groups.Add(new KeyValuePair<EnemyType, int>(def.type, count));
                    budget -= count * def.waveCost;
                }
            }

            int groupGrowth = ws.groupSizeGrowthInterval > 0 ? (wave - 1) / ws.groupSizeGrowthInterval : 0;
            int minGroup = ws.minGroupSize + groupGrowth / 2;
            int maxGroup = ws.maxGroupSize + groupGrowth;
            int minCost = int.MaxValue;
            foreach (var e in _config.enemies) if (IsEligible(e, wave)) minCost = Math.Min(minCost, e.waveCost);

            int safety = 0;
            while (budget >= minCost && safety++ < 500)
            {
                _scratchTypes.Clear();
                _scratchWeights.Clear();
                float totalWeight = 0f;
                foreach (var e in _config.enemies)
                {
                    if (!IsEligible(e, wave) || e.waveCost > budget) continue;
                    float decadesSinceIntro = Math.Max(0f, (wave - e.firstWave) / 10f);
                    float weight = e.selectionWeight * (1f + e.lateWaveWeightGrowth * decadesSinceIntro);
                    if (weight <= 0f) continue;
                    _scratchTypes.Add(e.type);
                    _scratchWeights.Add(weight);
                    totalWeight += weight;
                }
                if (_scratchTypes.Count == 0) break;
                float pick = rng.NextFloat() * totalWeight;
                int chosen = 0;
                for (int i = 0; i < _scratchWeights.Count; i++)
                {
                    pick -= _scratchWeights[i];
                    if (pick <= 0f) { chosen = i; break; }
                    chosen = i;
                }
                var type = _scratchTypes[chosen];
                var d = _config.Enemy(type);
                int size = rng.Range(minGroup, maxGroup + 1);
                // Expensive enemies come in smaller groups.
                if (d.waveCost >= 5) size = Math.Max(1, size / 2);
                int affordable = (int)(budget / d.waveCost);
                size = Math.Max(1, Math.Min(size, affordable));
                groups.Add(new KeyValuePair<EnemyType, int>(type, size));
                budget -= size * d.waveCost;
            }

            // Mix the groups so compositions vary inside a wave.
            rng.Shuffle(groups);
            plan.GroupCount = groups.Count;

            float spacingMultiplier = Math.Max(ws.minSpacingMultiplier, 1f - 0.01f * (wave - 1));
            float t = 0f;
            foreach (var g in groups)
            {
                var def = _config.Enemy(g.Key);
                float spacing = def.spawnSpacing * spacingMultiplier / plan.SpeedMultiplier;
                for (int k = 0; k < g.Value; k++)
                {
                    plan.Spawns.Add(new SpawnEvent { time = t, type = g.Key });
                    plan.Counts[(int)g.Key]++;
                    plan.SpentBudget += def.waveCost;
                    t += spacing;
                }
                t += rng.Range(ws.minGroupGap, ws.maxGroupGap) * spacingMultiplier;
            }
            return plan;
        }
    }
}
