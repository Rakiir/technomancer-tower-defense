using UnityEngine;

namespace Technomancer.Game
{
    /// <summary>
    /// Creates the game at startup. The whole game is constructed from code, so the scene only needs
    /// to exist; nothing has to be wired by hand in the editor.
    /// </summary>
    public static class Bootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Start()
        {
            if (Object.FindObjectOfType<GameManager>() != null) return;
            var go = new GameObject("Technomancer");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<GameManager>();
        }
    }
}
