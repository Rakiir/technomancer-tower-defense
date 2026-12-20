using Technomancer.Core;
using UnityEngine;

namespace Technomancer.Game
{
    /// <summary>Map generation, economy, scoring and simulation settings.</summary>
    [CreateAssetMenu(menuName = "Technomancer/Game Balance Config", fileName = "GameBalanceConfig")]
    public sealed class GameBalanceConfig : ScriptableObject
    {
        public MapSettings map = new MapSettings();
        public EconomySettings economy = new EconomySettings();
        public ScoringSettings scoring = new ScoringSettings();
        public SimulationSettings simulation = new SimulationSettings();
    }
}
