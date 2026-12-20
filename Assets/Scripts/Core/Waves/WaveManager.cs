using System;

namespace Technomancer.Core
{
    /// <summary>Executes a <see cref="WavePlan"/>: emits spawns on schedule and tracks completion.</summary>
    public sealed class WaveManager
    {
        private readonly WaveGenerator _generator;
        private WavePlan _plan;
        private int _nextSpawn;
        private float _elapsed;

        public int CurrentWave { get; private set; }
        public bool WaveActive { get; private set; }
        public bool AllSpawned => _plan == null || _nextSpawn >= _plan.Spawns.Count;
        public WavePlan CurrentPlan => _plan;
        public int SpawnedThisWave => _nextSpawn;
        public bool Stopped { get; private set; }

        public WaveManager(WaveGenerator generator)
        {
            _generator = generator;
        }

        public WaveGenerator Generator => _generator;

        /// <summary>Generates and starts the next wave. Returns the plan.</summary>
        public WavePlan BeginNextWave()
        {
            if (Stopped) throw new InvalidOperationException("Wave manager stopped");
            if (WaveActive) throw new InvalidOperationException("A wave is already active");
            CurrentWave++;
            _plan = _generator.Generate(CurrentWave);
            _nextSpawn = 0;
            _elapsed = 0f;
            WaveActive = true;
            return _plan;
        }

        /// <summary>Advances the schedule; invokes <paramref name="spawn"/> for each due enemy.</summary>
        public void Update(float dt, Action<EnemyType, WavePlan> spawn)
        {
            if (!WaveActive || Stopped || _plan == null) return;
            _elapsed += dt;
            while (_nextSpawn < _plan.Spawns.Count && _plan.Spawns[_nextSpawn].time <= _elapsed)
            {
                spawn(_plan.Spawns[_nextSpawn].type, _plan);
                _nextSpawn++;
            }
        }

        public void MarkWaveComplete()
        {
            WaveActive = false;
        }

        /// <summary>Permanently stops spawning (game over).</summary>
        public void Stop()
        {
            Stopped = true;
            WaveActive = false;
        }
    }
}
