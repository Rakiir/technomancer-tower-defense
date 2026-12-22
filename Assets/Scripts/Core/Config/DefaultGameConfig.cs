namespace Technomancer.Core
{
    /// <summary>
    /// The shipped balance values. The Unity editor generates ScriptableObject assets from these
    /// so designers can tune them in the inspector; tests use them directly.
    ///
    /// Relative design targets (1-10 scale from the design brief) map to world values here.
    /// The battlefield is 10 x 15 world units.
    /// </summary>
    public static class DefaultGameConfig
    {
        public static GameConfig Create()
        {
            var c = new GameConfig();
            c.enemies[(int)EnemyType.Standard] = Standard();
            c.enemies[(int)EnemyType.Scout] = Scout();
            c.enemies[(int)EnemyType.Tank] = Tank();
            c.enemies[(int)EnemyType.Armored] = Armored();

            c.towers[(int)TowerType.Railgun] = Railgun();
            c.towers[(int)TowerType.MachineGun] = MachineGun();
            c.towers[(int)TowerType.Burst] = Burst();
            c.towers[(int)TowerType.Thumper] = Thumper();
            c.towers[(int)TowerType.Laser] = Laser();
            c.towers[(int)TowerType.Sniper] = Sniper();
            return c;
        }

        // ------------------------------------------------------------------ Enemies

        public static EnemyDefinition Standard() => new EnemyDefinition
        {
            type = EnemyType.Standard, displayName = "Standard",
            maxHealth = 30f, speed = 1.25f, armor = 0f, damageResistance = 0f, radius = 0.161f,
            creditReward = 3, scorePoints = 20, waveCost = 2, firstWave = 1,
            selectionWeight = 1.0f, lateWaveWeightGrowth = 0f, spawnSpacing = 0.65f, armorGrowth = 0f,
        };

        public static EnemyDefinition Scout() => new EnemyDefinition
        {
            type = EnemyType.Scout, displayName = "Scout",
            maxHealth = 13f, speed = 2.3f, armor = 0f, damageResistance = 0f, radius = 0.134f,
            creditReward = 2, scorePoints = 10, waveCost = 1, firstWave = 1,
            selectionWeight = 0.8f, lateWaveWeightGrowth = 0f, spawnSpacing = 0.38f, armorGrowth = 0f,
        };

        public static EnemyDefinition Tank() => new EnemyDefinition
        {
            type = EnemyType.Tank, displayName = "Tank",
            maxHealth = 150f, speed = 0.7f, armor = 1f, damageResistance = 0.1f, radius = 0.228f,
            creditReward = 9, scorePoints = 100, waveCost = 5, firstWave = 4,
            selectionWeight = 0.55f, lateWaveWeightGrowth = 0.25f, spawnSpacing = 1.1f, armorGrowth = 0.5f,
        };

        public static EnemyDefinition Armored() => new EnemyDefinition
        {
            type = EnemyType.Armored, displayName = "Armored",
            maxHealth = 55f, speed = 1.05f, armor = 4f, damageResistance = 0.2f, radius = 0.181f,
            creditReward = 8, scorePoints = 50, waveCost = 8, firstWave = 8,
            selectionWeight = 0.45f, lateWaveWeightGrowth = 0.35f, spawnSpacing = 0.85f, armorGrowth = 1f,
        };

        // ------------------------------------------------------------------ Towers

        private static UpgradeLevel Lvl(int cost, string summary, StatModifiers m) => new UpgradeLevel { cost = cost, summary = summary, modifiers = m };

        public static TowerDefinition Railgun() => new TowerDefinition
        {
            type = TowerType.Railgun, displayName = "Railgun", role = "Heavy precision weapon",
            attackMode = AttackMode.Projectile, cost = 70,
            range = 2.9f, damage = 48f, shotsPerBurst = 1, shotInterval = 0f, cooldown = 3f,
            projectileSpeed = 32f, projectileRadius = 0.08f, pierce = 0, armorPierce = 2f,
            turnSpeed = 300f, aimTolerance = 4f,
            pathA = new SpecializationDefinition
            {
                name = "Penetrator", description = "Slugs punch through multiple enemies and shred armor.",
                level2 = Lvl(60, "Pierces 2 enemies, +6 armor pierce, +15% damage",
                    new StatModifiers { pierceBonus = 2, armorPierceBonus = 6f, damageMultiplier = 1.15f }),
                level3 = Lvl(110, "Pierces 4 enemies, +12 armor pierce, +35% damage",
                    new StatModifiers { pierceBonus = 4, armorPierceBonus = 12f, damageMultiplier = 1.35f }),
            },
            pathB = new SpecializationDefinition
            {
                name = "Overcharger", description = "Massive charged shots with a longer firing cycle.",
                level2 = Lvl(60, "+90% damage, firing cycle 30% longer",
                    new StatModifiers { damageMultiplier = 1.9f, cooldownMultiplier = 1.3f }),
                level3 = Lvl(120, "+200% damage, firing cycle 45% longer, +10% range",
                    new StatModifiers { damageMultiplier = 3.0f, cooldownMultiplier = 1.45f, rangeMultiplier = 1.1f }),
            },
        };

        public static TowerDefinition MachineGun() => new TowerDefinition
        {
            type = TowerType.MachineGun, displayName = "Machine Gun", role = "Rapid sustained fire",
            attackMode = AttackMode.Projectile, cost = 45,
            range = 2.7f, damage = 3.2f, shotsPerBurst = 1, shotInterval = 0f, cooldown = 0.135f,
            projectileSpeed = 15f, projectileRadius = 0.05f, turnSpeed = 720f, aimTolerance = 10f,
            pathA = new SpecializationDefinition
            {
                name = "Accelerator", description = "Spins up to an even higher rate of fire.",
                level2 = Lvl(45, "Fires 50% faster",
                    new StatModifiers { cooldownMultiplier = 0.667f }),
                level3 = Lvl(85, "Fires 120% faster, +10% damage",
                    new StatModifiers { cooldownMultiplier = 0.455f, damageMultiplier = 1.1f }),
            },
            pathB = new SpecializationDefinition
            {
                name = "Overpressure", description = "Heavier rounds that hit harder and bite through armor.",
                level2 = Lvl(45, "+80% damage, +1 armor pierce",
                    new StatModifiers { damageMultiplier = 1.8f, armorPierceBonus = 1f }),
                level3 = Lvl(90, "+170% damage, +3 armor pierce",
                    new StatModifiers { damageMultiplier = 2.7f, armorPierceBonus = 3f }),
            },
        };

        public static TowerDefinition Burst() => new TowerDefinition
        {
            type = TowerType.Burst, displayName = "Burst", role = "Short-range concentrated damage",
            attackMode = AttackMode.Projectile, cost = 55,
            range = 1.75f, damage = 16f, shotsPerBurst = 3, shotInterval = 0.5f, cooldown = 3f,
            projectileSpeed = 11f, projectileRadius = 0.08f, aoeRadius = 0.5f, aoeDamageFraction = 0.6f,
            turnSpeed = 540f, aimTolerance = 12f,
            pathA = new SpecializationDefinition
            {
                name = "Fragmentation", description = "Wider explosions that catch whole groups.",
                level2 = Lvl(50, "+0.35 explosion radius, +15% damage",
                    new StatModifiers { aoeRadiusBonus = 0.35f, damageMultiplier = 1.15f }),
                level3 = Lvl(95, "+0.7 explosion radius, +35% damage",
                    new StatModifiers { aoeRadiusBonus = 0.7f, damageMultiplier = 1.35f }),
            },
            pathB = new SpecializationDefinition
            {
                name = "Concentration", description = "Focused charges with much stronger direct hits.",
                level2 = Lvl(50, "+75% damage, +2 armor pierce",
                    new StatModifiers { damageMultiplier = 1.75f, armorPierceBonus = 2f }),
                level3 = Lvl(100, "+160% damage, +4 armor pierce, bursts 20% sooner",
                    new StatModifiers { damageMultiplier = 2.6f, armorPierceBonus = 4f, cooldownMultiplier = 0.8f }),
            },
        };

        public static TowerDefinition Thumper() => new TowerDefinition
        {
            type = TowerType.Thumper, displayName = "Thumper", role = "Close-range radial area damage",
            attackMode = AttackMode.Pulse, cost = 60,
            range = 1.85f, damage = 7f, shotsPerBurst = 1, cooldown = 0.7f, turnSpeed = 0f, aimTolerance = 180f,
            pathA = new SpecializationDefinition
            {
                name = "Resonance", description = "Shockwaves reach much further.",
                level2 = Lvl(55, "+30% radius, +15% damage",
                    new StatModifiers { rangeMultiplier = 1.3f, damageMultiplier = 1.15f }),
                level3 = Lvl(100, "+55% radius, +40% damage",
                    new StatModifiers { rangeMultiplier = 1.55f, damageMultiplier = 1.4f }),
            },
            pathB = new SpecializationDefinition
            {
                name = "Disruption", description = "Shockwaves scramble enemy drives, slowing them.",
                level2 = Lvl(55, "Slows by 30% for 1.2 s, +15% damage",
                    new StatModifiers { slowAmount = 0.3f, slowDuration = 1.2f, damageMultiplier = 1.15f }),
                level3 = Lvl(100, "Slows by 45% for 1.6 s, +35% damage",
                    new StatModifiers { slowAmount = 0.45f, slowDuration = 1.6f, damageMultiplier = 1.35f }),
            },
        };

        public static TowerDefinition Laser() => new TowerDefinition
        {
            type = TowerType.Laser, displayName = "Laser", role = "Sustained piercing beam",
            attackMode = AttackMode.Beam, cost = 85,
            range = 4.7f, damage = 24f, cooldown = 7.5f, beamDuration = 3.5f, beamWidth = 0.16f, beamTickInterval = 0.1f,
            armorPierce = 1f, turnSpeed = 120f, aimTolerance = 8f,
            pathA = new SpecializationDefinition
            {
                name = "Amplification", description = "Pumps far more energy through the beam.",
                level2 = Lvl(70, "+70% beam damage",
                    new StatModifiers { damageMultiplier = 1.7f }),
                level3 = Lvl(130, "+160% beam damage, beam lasts 20% longer",
                    new StatModifiers { damageMultiplier = 2.6f, beamDurationMultiplier = 1.2f }),
            },
            pathB = new SpecializationDefinition
            {
                name = "Diffraction", description = "A much wider beam that sweeps entire columns.",
                level2 = Lvl(70, "Beam 2.5x wider, +15% damage",
                    new StatModifiers { beamWidthMultiplier = 2.5f, damageMultiplier = 1.15f }),
                level3 = Lvl(125, "Beam 4x wider, +45% damage",
                    new StatModifiers { beamWidthMultiplier = 4f, damageMultiplier = 1.45f }),
            },
        };

        public static TowerDefinition Sniper() => new TowerDefinition
        {
            type = TowerType.Sniper, displayName = "Sniper", role = "High-damage long-range attacks",
            attackMode = AttackMode.Projectile, cost = 95,
            range = 4.9f, damage = 18f, shotsPerBurst = 6, shotInterval = 0.5f, cooldown = 5f,
            projectileSpeed = 38f, projectileRadius = 0.06f, armorPierce = 2f, turnSpeed = 360f, aimTolerance = 5f,
            pathA = new SpecializationDefinition
            {
                name = "Executioner", description = "Finishes off weakened targets with devastating hits.",
                level2 = Lvl(75, "x2.5 damage vs enemies under 35% health",
                    new StatModifiers { executeThreshold = 0.35f, executeMultiplier = 2.5f }),
                level3 = Lvl(140, "x3.5 damage vs enemies under 45% health, +15% damage",
                    new StatModifiers { executeThreshold = 0.45f, executeMultiplier = 3.5f, damageMultiplier = 1.15f }),
            },
            pathB = new SpecializationDefinition
            {
                name = "Ballistic", description = "High-velocity rounds penetrate through lines of enemies.",
                level2 = Lvl(75, "Pierces 2 enemies, +15% damage",
                    new StatModifiers { pierceBonus = 2, damageMultiplier = 1.15f }),
                level3 = Lvl(135, "Pierces 4 enemies, +35% damage, +2 armor pierce",
                    new StatModifiers { pierceBonus = 4, damageMultiplier = 1.35f, armorPierceBonus = 2f }),
            },
        };
    }
}
