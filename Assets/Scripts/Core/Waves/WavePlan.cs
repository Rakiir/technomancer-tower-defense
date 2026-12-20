using System.Collections.Generic;

namespace Technomancer.Core
{
    public struct SpawnEvent
    {
        /// <summary>Seconds after the wave starts.</summary>
        public float time;
        public EnemyType type;
    }

    /// <summary>Fully resolved schedule and scaling for one wave.</summary>
    public sealed class WavePlan
    {
        public int Number;
        public float Budget;
        public float SpentBudget;
        public float HealthMultiplier = 1f;
        public float SpeedMultiplier = 1f;
        public float RewardMultiplier = 1f;
        public readonly float[] ArmorBonus = new float[EnumMeta.EnemyTypeCount];
        public readonly int[] Counts = new int[EnumMeta.EnemyTypeCount];
        public readonly List<SpawnEvent> Spawns = new List<SpawnEvent>();
        public int GroupCount;

        public int TotalEnemies => Spawns.Count;
        public float Duration => Spawns.Count == 0 ? 0f : Spawns[Spawns.Count - 1].time;
    }
}
