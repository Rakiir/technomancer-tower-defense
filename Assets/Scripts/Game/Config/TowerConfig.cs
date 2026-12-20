using Technomancer.Core;
using UnityEngine;

namespace Technomancer.Game
{
    /// <summary>Designer-editable tower definition (statistics, costs, specialisations).</summary>
    [CreateAssetMenu(menuName = "Technomancer/Tower Config", fileName = "TowerConfig")]
    public sealed class TowerConfig : ScriptableObject
    {
        public TowerDefinition definition = new TowerDefinition();
    }
}
