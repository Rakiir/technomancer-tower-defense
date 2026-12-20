using UnityEngine;

namespace Technomancer.Game
{
    /// <summary>
    /// Root configuration asset, loaded from Resources/TechnomancerConfig at startup.
    /// Generated automatically by the editor tooling (Technomancer > Generate Default Config Assets).
    /// </summary>
    [CreateAssetMenu(menuName = "Technomancer/Config Database", fileName = "TechnomancerConfig")]
    public sealed class ConfigDatabase : ScriptableObject
    {
        public const string ResourcePath = "TechnomancerConfig";

        public TowerConfig[] towers = new TowerConfig[0];
        public EnemyConfig[] enemies = new EnemyConfig[0];
        public WaveConfig waves;
        public GameBalanceConfig balance;
    }
}
