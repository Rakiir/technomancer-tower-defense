using Technomancer.Core;
using UnityEngine;

namespace Technomancer.Game
{
    /// <summary>Designer-editable endless wave generation settings.</summary>
    [CreateAssetMenu(menuName = "Technomancer/Wave Config", fileName = "WaveConfig")]
    public sealed class WaveConfig : ScriptableObject
    {
        public WaveSettings settings = new WaveSettings();
    }
}
