using System;

namespace Technomancer.Core
{
    /// <summary>Data describing one enemy archetype. Wrapped by EnemyConfig ScriptableObjects in Unity.</summary>
    [Serializable]
    public class EnemyDefinition
    {
        public EnemyType type;
        public string displayName = "Enemy";
        public float maxHealth = 30f;
        /// <summary>World units per second along the road.</summary>
        public float speed = 1.2f;
        /// <summary>Flat damage reduction per hit (per second for continuous damage).</summary>
        public float armor;
        /// <summary>Fractional damage reduction, 0..0.9.</summary>
        public float damageResistance;
        /// <summary>Collision radius in world units.</summary>
        public float radius = 0.22f;
        public int creditReward = 3;
        public int scorePoints = 20;
        /// <summary>Cost against the wave difficulty budget.</summary>
        public int waveCost = 2;
        /// <summary>First wave on which this enemy can appear.</summary>
        public int firstWave = 1;
        /// <summary>Relative chance of being picked by the wave generator.</summary>
        public float selectionWeight = 1f;
        /// <summary>How much the selection weight grows per 10 waves after introduction.</summary>
        public float lateWaveWeightGrowth;
        /// <summary>Seconds between consecutive spawns of this type inside a group.</summary>
        public float spawnSpacing = 0.6f;
        /// <summary>Extra armor granted every WaveSettings.armorGrowthInterval waves (durability scaling).</summary>
        public float armorGrowth;

        public EnemyDefinition Clone() => (EnemyDefinition)MemberwiseClone();
    }
}
