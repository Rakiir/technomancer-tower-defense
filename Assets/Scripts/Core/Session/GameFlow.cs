using System;

namespace Technomancer.Core
{
    public sealed class RunResult
    {
        public HighScoreRecord Record;
        /// <summary>0-based leaderboard rank, or -1 when the score did not qualify.</summary>
        public int Rank = -1;
        public bool IsPersonalBest;
        public long PreviousBest;
        public int WavesCompleted;
    }

    /// <summary>
    /// Engine-independent game controller: owns the state machine, the current run, persistence,
    /// high scores and statistics. The Unity GameManager forwards frame time and player commands here.
    /// </summary>
    public sealed class GameFlow
    {
        public GameConfig Config { get; }
        public GameStateMachine States { get; } = new GameStateMachine();
        public SaveManager Save { get; }
        public HighScoreTable HighScores { get; }
        public GameSession Session { get; private set; }
        public RunResult LastResult { get; private set; }

        public int SpeedIndex { get; private set; }
        public float GameSpeed => Config.simulation.gameSpeeds[SpeedIndex];
        public double RunRealSeconds { get; private set; }

        private float _accumulator;
        private double _unflushedPlaytime;
        private bool _runRecorded;

        /// <summary>Raised after a new session is created (before its first tick).</summary>
        public event Action<GameSession> SessionStarted;
        /// <summary>Raised when the current session is discarded.</summary>
        public event Action<GameSession> SessionEnded;
        public event Action<RunResult> RunFinished;
        public event Action<float> GameSpeedChanged;

        public GameFlow(GameConfig config, ISaveStorage storage)
        {
            Config = config ?? throw new ArgumentNullException(nameof(config));
            var errors = config.Validate();
            if (errors.Count > 0) throw new ArgumentException("Invalid game configuration: " + string.Join("; ", errors.ToArray()));
            Save = new SaveManager(storage);
            Save.Load();
            HighScores = new HighScoreTable(config.scoring.highScoreTableSize);
            HighScores.Load(Save.Data.highScores);
            Save.Data.statistics.EnsureArrays();
        }

        public GameState State => States.State;

        // ------------------------------------------------------------------ Commands

        /// <summary>Starts a new run (from menu, game over, or pause → restart).</summary>
        public bool StartNewRun(int? seed = null)
        {
            if (!GameStateMachine.IsAllowed(States.State, GameState.Preparing)) return false;
            if (Session != null && !_runRecorded && States.IsInRun) RecordAbandonedRun();
            DisposeSession();
            int s = seed ?? Rng.NewSeed();
            Session = new GameSession(Config, s);
            Session.Events.WaveStarted += OnWaveStarted;
            Session.Events.WaveCompleted += OnWaveCompleted;
            Session.Events.RunEnded += OnRunEnded;
            _accumulator = 0f;
            RunRealSeconds = 0;
            _runRecorded = false;
            LastResult = null;
            States.TryTransition(GameState.Preparing);
            SessionStarted?.Invoke(Session);
            return true;
        }

        /// <summary>Starts the first wave or the next wave early.</summary>
        public bool StartWave()
        {
            if (Session == null) return false;
            if (States.State != GameState.Preparing && States.State != GameState.WaveIntermission) return false;
            return Session.StartNextWave();
        }

        public bool Pause()
        {
            if (!States.IsSimulating) return false;
            return States.TryTransition(GameState.Paused);
        }

        public bool Resume()
        {
            if (States.State != GameState.Paused) return false;
            return States.TryTransition(States.ResumeState);
        }

        public bool QuitToMenu()
        {
            if (States.State == GameState.MainMenu) return false;
            if (Session != null && !_runRecorded && States.IsInRun) RecordAbandonedRun();
            if (!States.TryTransition(GameState.MainMenu)) return false;
            DisposeSession();
            return true;
        }

        public void CycleGameSpeed()
        {
            SpeedIndex = (SpeedIndex + 1) % Config.simulation.gameSpeeds.Length;
            GameSpeedChanged?.Invoke(GameSpeed);
        }

        public void SetGameSpeedIndex(int index)
        {
            SpeedIndex = MathUtil.Clamp(index, 0, Config.simulation.gameSpeeds.Length - 1);
            GameSpeedChanged?.Invoke(GameSpeed);
        }

        // ------------------------------------------------------------------ Frame update

        /// <summary>Advances the simulation by real (unscaled) frame time using fixed steps.</summary>
        /// <returns>Number of simulation steps executed.</returns>
        public int Update(float realDeltaTime)
        {
            if (realDeltaTime < 0f) realDeltaTime = 0f;
            if (realDeltaTime > 0.25f) realDeltaTime = 0.25f; // ignore huge hitches (e.g. after resume)
            if (States.IsInRun) _unflushedPlaytime += realDeltaTime;
            if (Session == null || !States.IsSimulating) return 0;

            RunRealSeconds += realDeltaTime;
            float step = Config.simulation.fixedTimeStep;
            _accumulator += realDeltaTime * GameSpeed;
            int maxSteps = (int)Math.Ceiling(Config.simulation.maxStepsPerFrame * GameSpeed);
            int steps = 0;
            while (_accumulator >= step && steps < maxSteps)
            {
                Session.Tick(step);
                _accumulator -= step;
                steps++;
                if (!States.IsSimulating) break; // run ended this step
            }
            if (steps >= maxSteps) _accumulator = 0f; // drop backlog instead of spiralling
            return steps;
        }

        /// <summary>Call when the app is backgrounded: pauses the run and saves.</summary>
        public void OnApplicationSuspended()
        {
            if (States.IsSimulating) Pause();
            FlushPlaytime();
            Save.SafeSave();
        }

        // ------------------------------------------------------------------ Session events

        private void OnWaveStarted(WavePlan plan)
        {
            if (States.State == GameState.Preparing || States.State == GameState.WaveIntermission)
                States.TryTransition(GameState.Playing);
        }

        private void OnWaveCompleted(int wave, int reward)
        {
            if (States.State == GameState.Playing) States.TryTransition(GameState.WaveIntermission);
        }

        private void OnRunEnded()
        {
            LastResult = RecordRun(true);
            States.TryTransition(GameState.GameOver);
            RunFinished?.Invoke(LastResult);
        }

        // ------------------------------------------------------------------ Records

        private void RecordAbandonedRun() => RecordRun(false);

        private RunResult RecordRun(bool submitHighScore)
        {
            _runRecorded = true;
            var s = Session;
            var stats = Save.Data.statistics;
            stats.EnsureArrays();
            stats.totalRuns++;
            stats.totalEnemiesDestroyed += s.Score.EnemiesDestroyed;
            for (int i = 0; i < EnumMeta.EnemyTypeCount; i++) stats.enemiesDestroyedByType[i] += s.Score.KillsByType[i];
            stats.totalTowersBuilt += s.TowersBuilt;
            for (int i = 0; i < EnumMeta.TowerTypeCount; i++)
            {
                stats.towersBuiltByType[i] += s.TowersBuiltByType[i];
                stats.upgradesByType[i] += s.UpgradesByType[i];
            }
            stats.highestWave = Math.Max(stats.highestWave, s.WaveNumber);
            stats.highestScore = Math.Max(stats.highestScore, s.Score.Score);
            FlushPlaytime();

            var result = new RunResult
            {
                PreviousBest = HighScores.BestScore,
                WavesCompleted = s.Phase == RunPhase.Over ? Math.Max(0, s.WaveNumber - 1) : s.WaveNumber,
                Record = new HighScoreRecord
                {
                    score = s.Score.Score,
                    highestWave = s.WaveNumber,
                    enemiesDestroyed = s.Score.EnemiesDestroyed,
                    livesRemaining = s.Lives,
                    runDurationSeconds = (float)RunRealSeconds,
                    mapSeed = s.Seed,
                    mapPattern = s.Map.PatternName,
                    dateUtc = DateTime.UtcNow.ToString("o"),
                },
            };
            if (submitHighScore)
            {
                result.Rank = HighScores.Submit(result.Record);
                result.IsPersonalBest = result.Rank == 0 && result.Record.score > result.PreviousBest;
                Save.Data.highScores.Clear();
                foreach (var r in HighScores.Records) Save.Data.highScores.Add(r);
            }
            Save.SafeSave();
            return result;
        }

        private void FlushPlaytime()
        {
            if (_unflushedPlaytime <= 0) return;
            Save.Data.statistics.totalPlaytimeSeconds += _unflushedPlaytime;
            _unflushedPlaytime = 0;
        }

        public void ResetRecordsAndStatistics()
        {
            Save.ResetRecordsAndStatistics();
            HighScores.Clear();
        }

        public void SaveSettings() => Save.SafeSave();

        private void DisposeSession()
        {
            if (Session == null) return;
            var old = Session;
            old.Events.WaveStarted -= OnWaveStarted;
            old.Events.WaveCompleted -= OnWaveCompleted;
            old.Events.RunEnded -= OnRunEnded;
            Session = null;
            SessionEnded?.Invoke(old);
        }
    }
}
