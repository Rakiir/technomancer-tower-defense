using NUnit.Framework;
using Technomancer.Core;

namespace Technomancer.Tests
{
    public class GameFlowTests
    {
        [Test]
        public void StateMachineAllowsOnlyDefinedTransitions()
        {
            var m = new GameStateMachine();
            Assert.AreEqual(GameState.MainMenu, m.State);
            Assert.IsFalse(m.TryTransition(GameState.Playing));
            Assert.IsFalse(m.TryTransition(GameState.GameOver));
            Assert.IsTrue(m.TryTransition(GameState.Preparing));
            Assert.IsTrue(m.TryTransition(GameState.Paused));
            Assert.IsFalse(m.TryTransition(GameState.Playing), "must resume to the paused state");
            Assert.IsTrue(m.TryTransition(GameState.Preparing));
            Assert.IsTrue(m.TryTransition(GameState.Playing));
            Assert.IsTrue(m.TryTransition(GameState.WaveIntermission));
            Assert.IsTrue(m.TryTransition(GameState.Playing));
            Assert.IsTrue(m.TryTransition(GameState.GameOver));
            Assert.IsFalse(m.TryTransition(GameState.Paused));
            Assert.IsTrue(m.TryTransition(GameState.MainMenu));
        }

        [Test]
        public void FullRunLifecycleRecordsHighScoreAndStatistics()
        {
            var storage = new MemoryStorage();
            var cfg = DefaultGameConfig.Create();
            cfg.waves.intermissionDuration = 1f;
            var flow = new GameFlow(cfg, storage);
            Assert.AreEqual(GameState.MainMenu, flow.State);
            Assert.IsTrue(flow.StartNewRun(12345));
            Assert.AreEqual(GameState.Preparing, flow.State);
            Assert.AreEqual(12345, flow.Session.Seed);

            // Kill a few enemies so the run has a score, then let the rest leak.
            int killed = 0;
            flow.Session.Events.EnemySpawned += e => { if (killed < 5) { killed++; flow.Session.ApplyDamage(e, DamageInfo.Simple(1e9f)); } };
            Assert.IsTrue(flow.StartWave());
            Assert.AreEqual(GameState.Playing, flow.State);

            bool sawIntermission = false;
            flow.States.StateChanged += (a, b) => { if (b == GameState.WaveIntermission) sawIntermission = true; };
            Assert.IsTrue(flow.Pause());
            Assert.AreEqual(GameState.Paused, flow.State);
            float simBefore = flow.Session.SimTime;
            flow.Update(1f);
            Assert.AreEqual(simBefore, flow.Session.SimTime, "paused simulation does not advance");
            Assert.IsTrue(flow.Resume());
            Assert.AreEqual(GameState.Playing, flow.State);

            flow.SetGameSpeedIndex(2);
            int guard = 0;
            while (flow.State != GameState.GameOver && guard++ < 200000) flow.Update(1f / 30f);
            Assert.AreEqual(GameState.GameOver, flow.State);
            Assert.IsTrue(sawIntermission || flow.Session.WaveNumber == 1);
            Assert.AreEqual(0, flow.Session.Lives);
            var result = flow.LastResult;
            Assert.IsNotNull(result);
            Assert.AreEqual(0, result.Rank);
            Assert.IsTrue(result.IsPersonalBest);
            Assert.AreEqual(12345, result.Record.mapSeed);
            Assert.Greater(result.Record.runDurationSeconds, 0f);
            Assert.AreEqual(5, result.Record.enemiesDestroyed);

            // Persistence survives a "restart" of the application.
            var restarted = new GameFlow(cfg, storage);
            Assert.AreEqual(1, restarted.HighScores.Records.Count);
            Assert.AreEqual(result.Record.score, restarted.HighScores.Records[0].score);
            Assert.AreEqual(1, restarted.Save.Data.statistics.totalRuns);
            Assert.AreEqual(5, restarted.Save.Data.statistics.totalEnemiesDestroyed);
            Assert.Greater(restarted.Save.Data.statistics.totalPlaytimeSeconds, 0);

            // A second, worse run is not a personal best.
            Assert.IsTrue(restarted.StartNewRun(1));
            restarted.SetGameSpeedIndex(2);
            restarted.StartWave();
            guard = 0;
            while (restarted.State != GameState.GameOver && guard++ < 200000) restarted.Update(1f / 30f);
            Assert.IsFalse(restarted.LastResult.IsPersonalBest);
            Assert.AreEqual(2, restarted.Save.Data.statistics.totalRuns);
        }

        [Test]
        public void QuitToMenuRecordsStatsButNotHighScore()
        {
            var storage = new MemoryStorage();
            var flow = new GameFlow(DefaultGameConfig.Create(), storage);
            flow.StartNewRun(5);
            flow.Session.ApplyDamage(flow.Session.DebugSpawn(EnemyType.Tank, 3f), DamageInfo.Simple(1e9f));
            Assert.IsTrue(flow.Pause());
            Assert.IsTrue(flow.QuitToMenu());
            Assert.AreEqual(GameState.MainMenu, flow.State);
            Assert.IsNull(flow.Session);
            Assert.AreEqual(1, flow.Save.Data.statistics.totalRuns);
            Assert.AreEqual(0, flow.HighScores.Records.Count);
        }

        [Test]
        public void RestartFromPauseCreatesFreshRun()
        {
            var flow = new GameFlow(DefaultGameConfig.Create(), new MemoryStorage());
            flow.StartNewRun(5);
            var first = flow.Session;
            flow.StartWave();
            flow.Pause();
            Assert.IsTrue(flow.StartNewRun(6));
            Assert.AreNotSame(first, flow.Session);
            Assert.AreEqual(GameState.Preparing, flow.State);
            Assert.AreEqual(flow.Config.economy.startingCredits, flow.Session.Economy.Credits);
        }

        [Test]
        public void SuspendPausesAndSaves()
        {
            var storage = new MemoryStorage();
            var flow = new GameFlow(DefaultGameConfig.Create(), storage);
            flow.StartNewRun(5);
            flow.StartWave();
            flow.Update(0.5f);
            flow.OnApplicationSuspended();
            Assert.AreEqual(GameState.Paused, flow.State);
            Assert.IsTrue(storage.Exists(SaveManager.MainFile));
            Assert.Greater(new GameFlow(DefaultGameConfig.Create(), storage).Save.Data.statistics.totalPlaytimeSeconds, 0);
        }

        [Test]
        public void LargeFrameHitchesAreClampedAndStepsCapped()
        {
            var flow = new GameFlow(DefaultGameConfig.Create(), new MemoryStorage());
            flow.StartNewRun(5);
            flow.StartWave();
            int steps = flow.Update(10f);
            Assert.LessOrEqual(steps, flow.Config.simulation.maxStepsPerFrame);
        }

        [Test]
        public void DefaultConfigIsValid()
        {
            CollectionAssert.IsEmpty(DefaultGameConfig.Create().Validate());
        }
    }
}
