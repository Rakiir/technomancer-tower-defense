using Technomancer.Core;
using UnityEngine;

namespace Technomancer.Game
{
    /// <summary>
    /// Top-level lifecycle owner. Wires the engine-independent <see cref="GameFlow"/> (state machine,
    /// session, saves) to presentation: cameras, battlefield views, audio, input and UI.
    /// Holds no gameplay rules itself.
    /// </summary>
    public sealed class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        public GameFlow Flow { get; private set; }
        public GameConfig Config { get; private set; }
        public CameraController Cameras { get; private set; }
        public BackgroundController Background { get; private set; }
        public BattlefieldView Battlefield { get; private set; }
        public PlacementController Placement { get; private set; }
        public AudioManager Audio { get; private set; }
        public UIManager UI { get; private set; }

        public GameSession Session => Flow?.Session;
        public SettingsData Settings => Flow.Save.Data.settings;

        private readonly PointerInput _pointer = new PointerInput();

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;

            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            Screen.orientation = ScreenOrientation.Portrait;
            Screen.autorotateToLandscapeLeft = false;
            Screen.autorotateToLandscapeRight = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Input.multiTouchEnabled = false;
            Input.simulateMouseWithTouches = false;

            Config = ConfigProvider.Load();
            Flow = new GameFlow(Config, new FileSaveStorage(Application.persistentDataPath));
            if (Flow.Save.LastLoadStatus == SaveLoadStatus.CorruptedReset || Flow.Save.LastLoadStatus == SaveLoadStatus.RecoveredFromBackup)
                Debug.LogWarning("[Technomancer] Save data problem (" + Flow.Save.LastLoadStatus + "): " + Flow.Save.LastError);

            Cameras = Child<CameraController>("Cameras");
            Cameras.Init();
            Background = Child<BackgroundController>("Background");
            Background.Init(Cameras);
            Battlefield = Child<BattlefieldView>("Battlefield");
            Battlefield.Init();
            Audio = Child<AudioManager>("Audio");
            Audio.Init(Settings);
            Placement = Child<PlacementController>("Placement");
            Placement.Init(Cameras, Battlefield, Audio);
            UIFonts.Init();
            UI = Child<UIManager>("UI");
            UI.Init(this);

            Battlefield.SetShowAllRanges(Settings.showAllRanges);
            Flow.SessionStarted += OnSessionStarted;
            Flow.SessionEnded += OnSessionEnded;
            Flow.States.StateChanged += OnStateChanged;
            OnStateChanged(GameState.MainMenu, GameState.MainMenu);
        }

        private T Child<T>(string name) where T : Component
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            return go.AddComponent<T>();
        }

        private void OnSessionStarted(GameSession s)
        {
            Battlefield.Bind(s);
            Audio.Bind(s);
            Placement.Bind(s);
            Cameras.SetField(s.Map.Field, false);
            UI.OnSessionStarted(s);
        }

        private void OnSessionEnded(GameSession s)
        {
            Placement.Unbind();
            Audio.Unbind();
            Battlefield.Unbind();
        }

        private void OnStateChanged(GameState from, GameState to)
        {
            bool inGame = to != GameState.MainMenu;
            Background.SetIntensity(inGame ? 0.4f : 1f);
            if (!inGame) Cameras.SetField(new Rect2(0f, 0f, Config.map.fieldWidth, Config.map.fieldHeight), true);
            Audio.SetDucked(to == GameState.Paused);
            Screen.sleepTimeout = (to == GameState.Playing || to == GameState.WaveIntermission || to == GameState.Preparing)
                ? SleepTimeout.NeverSleep : SleepTimeout.SystemSetting;
            if (to == GameState.GameOver || to == GameState.MainMenu) Placement.CancelPlacement();
            UI.OnStateChanged(from, to);
        }

        private void Update()
        {
            _pointer.Poll();
            if (_pointer.BackPressed) UI.OnBack();

            bool consumed = UI.HandlePointer(_pointer);
            if (Flow.States.IsSimulating)
                Placement.HandlePointer(_pointer, consumed, UI.IsOverUi(_pointer.Position));

            Flow.Update(Time.unscaledDeltaTime);
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused && Flow != null) Flow.OnApplicationSuspended();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused && Flow != null && Flow.States.IsSimulating && Application.isMobilePlatform) Flow.Pause();
        }

        private void OnApplicationQuit()
        {
            Flow?.OnApplicationSuspended();
        }

        // ------------------------------------------------------------ Commands used by the UI

        public void StartNewRun(int? seed = null) => Flow.StartNewRun(seed);

        public void StartWave()
        {
            if (!Flow.StartWave()) Audio.Play(SoundId.Invalid, 1f, 0f);
        }

        public void TogglePause()
        {
            if (Flow.State == GameState.Paused) Flow.Resume();
            else Flow.Pause();
        }

        public void CycleSpeed() => Flow.CycleGameSpeed();

        public void QuitToMenu() => Flow.QuitToMenu();

        public bool UpgradeSelected(Specialization path)
        {
            var t = Placement.Selected;
            if (t == null || Session == null) return false;
            var r = Session.TryUpgradeTower(t, path);
            if (r != UpgradeResult.Success) Audio.Play(SoundId.Invalid, 1f, 0f);
            return r == UpgradeResult.Success;
        }

        public void SellSelected()
        {
            var t = Placement.Selected;
            if (t == null || Session == null) return;
            Session.SellTower(t);
        }

        public void CyclePrioritySelected()
        {
            var t = Placement.Selected;
            if (t == null) return;
            t.Priority = (TargetPriority)(((int)t.Priority + 1) % EnumMeta.TargetPriorityCount);
        }

        public void ApplySettings()
        {
            Audio.ApplySettings(Settings);
            Battlefield.SetShowAllRanges(Settings.showAllRanges);
            Flow.SaveSettings();
        }

        public void ResetRecords() => Flow.ResetRecordsAndStatistics();
    }
}
