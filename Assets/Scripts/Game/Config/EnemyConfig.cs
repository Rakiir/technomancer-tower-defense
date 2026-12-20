using Technomancer.Core;
using UnityEngine;

namespace Technomancer.Game
{
    /// <summary>Designer-editable enemy definition.</summary>
    [CreateAssetMenu(menuName = "Technomancer/Enemy Config", fileName = "EnemyConfig")]
    public sealed class EnemyConfig : ScriptableObject
    {
        public EnemyDefinition definition = new EnemyDefinition();
    }
}
