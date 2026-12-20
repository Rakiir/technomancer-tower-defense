using System;

namespace Technomancer.Core
{
    public enum GameState
    {
        MainMenu = 0,
        Preparing = 1,
        Playing = 2,
        WaveIntermission = 3,
        Paused = 4,
        GameOver = 5,
    }

    /// <summary>
    /// Centralised, table-driven application state. All transitions go through
    /// <see cref="TryTransition"/>; illegal transitions are rejected.
    /// </summary>
    public sealed class GameStateMachine
    {
        public GameState State { get; private set; } = GameState.MainMenu;
        /// <summary>State to return to when leaving <see cref="GameState.Paused"/>.</summary>
        public GameState ResumeState { get; private set; } = GameState.Preparing;

        public event Action<GameState, GameState> StateChanged;

        public bool IsInRun => State == GameState.Preparing || State == GameState.Playing ||
                               State == GameState.WaveIntermission || State == GameState.Paused;

        /// <summary>States in which the simulation advances.</summary>
        public bool IsSimulating => State == GameState.Preparing || State == GameState.Playing || State == GameState.WaveIntermission;

        public static bool IsAllowed(GameState from, GameState to)
        {
            if (from == to) return false;
            switch (from)
            {
                case GameState.MainMenu:
                    return to == GameState.Preparing;
                case GameState.Preparing:
                    return to == GameState.Playing || to == GameState.Paused || to == GameState.MainMenu;
                case GameState.Playing:
                    return to == GameState.WaveIntermission || to == GameState.Paused || to == GameState.GameOver || to == GameState.MainMenu;
                case GameState.WaveIntermission:
                    return to == GameState.Playing || to == GameState.Paused || to == GameState.GameOver || to == GameState.MainMenu;
                case GameState.Paused:
                    return to == GameState.Preparing || to == GameState.Playing || to == GameState.WaveIntermission ||
                           to == GameState.MainMenu || to == GameState.GameOver;
                case GameState.GameOver:
                    return to == GameState.Preparing || to == GameState.MainMenu;
                default:
                    return false;
            }
        }

        public bool TryTransition(GameState to)
        {
            if (!IsAllowed(State, to)) return false;
            // Leaving Paused for a gameplay state is only allowed back to the state that was paused,
            // or to Preparing when restarting.
            if (State == GameState.Paused && (to == GameState.Playing || to == GameState.WaveIntermission) && to != ResumeState)
                return false;
            var from = State;
            if (to == GameState.Paused) ResumeState = from;
            State = to;
            StateChanged?.Invoke(from, to);
            return true;
        }

        /// <summary>Records a gameplay-phase change that happened while paused (e.g. it cannot normally happen, kept for safety).</summary>
        internal void SetResumeState(GameState s)
        {
            if (State == GameState.Paused) ResumeState = s;
        }
    }
}
