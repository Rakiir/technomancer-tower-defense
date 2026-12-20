using Technomancer.Core;
using UnityEngine;

namespace Technomancer.Game
{
    /// <summary>
    /// Owns all screens, routes pointer input to UI elements before the battlefield, and switches
    /// screens in response to game state changes.
    /// </summary>
    public sealed class UIManager : MonoBehaviour
    {
        public GameManager Game { get; private set; }

        public MainMenuScreen MainMenu { get; private set; }
        public HudScreen Hud { get; private set; }
        public PauseScreen Pause { get; private set; }
        public GameOverScreen GameOver { get; private set; }
        public HighScoresScreen HighScores { get; private set; }
        public SettingsScreen Settings { get; private set; }
        public ConfirmDialog Confirm { get; private set; }

        private UIScreen[] _drawOrder;
        private IInteractive _captured;
        private bool _pointerDownOnUi;
        private UIScreen _settingsReturn;

        public void Init(GameManager game)
        {
            Game = game;
            gameObject.layer = Layers.UI;
            UILayout.Refresh();
            MainMenu = Make<MainMenuScreen>("MainMenu");
            Hud = Make<HudScreen>("HUD");
            HighScores = Make<HighScoresScreen>("HighScores");
            Settings = Make<SettingsScreen>("Settings");
            Pause = Make<PauseScreen>("Pause");
            GameOver = Make<GameOverScreen>("GameOver");
            Confirm = Make<ConfirmDialog>("Confirm");
            // Later entries draw on top and receive input first.
            _drawOrder = new UIScreen[] { MainMenu, Hud, HighScores, Pause, GameOver, Settings, Confirm };
            Game.Cameras.LayoutChanged += Relayout;
        }

        private T Make<T>(string name) where T : UIScreen, new()
        {
            var s = new T();
            s.Create(this, name);
            return s;
        }

        private void Relayout()
        {
            if (_drawOrder == null) return;
            foreach (var s in _drawOrder) if (s.IsVisible) s.Layout();
        }

        public void Click() => Game.Audio.Play(SoundId.UiClick, 1f, 0f);

        public void OnSessionStarted(GameSession s) => Hud.OnSessionStarted(s);

        public void OnStateChanged(GameState from, GameState to)
        {
            CancelCapture();
            Confirm.Hide();
            switch (to)
            {
                case GameState.MainMenu:
                    Hud.Hide(); Pause.Hide(); GameOver.Hide(); Settings.Hide(); HighScores.Hide();
                    MainMenu.Show();
                    break;
                case GameState.Preparing:
                case GameState.Playing:
                case GameState.WaveIntermission:
                    MainMenu.Hide(); Pause.Hide(); GameOver.Hide(); Settings.Hide(); HighScores.Hide();
                    Hud.Show();
                    Hud.OnStateChanged(to);
                    break;
                case GameState.Paused:
                    Hud.Show();
                    Pause.Show();
                    break;
                case GameState.GameOver:
                    Pause.Hide(); Settings.Hide();
                    Hud.Show();
                    Hud.OnStateChanged(to);
                    GameOver.Show();
                    break;
            }
        }

        public void OpenSettings(UIScreen returnTo)
        {
            _settingsReturn = returnTo;
            returnTo?.Hide();
            Settings.Show();
        }

        public void CloseSettings()
        {
            Settings.Hide();
            if (_settingsReturn != null) _settingsReturn.Show();
            _settingsReturn = null;
        }

        public void OpenHighScores()
        {
            MainMenu.Hide();
            HighScores.Show();
        }

        public void CloseHighScores()
        {
            HighScores.Hide();
            MainMenu.Show();
        }

        public void OnBack()
        {
            for (int i = _drawOrder.Length - 1; i >= 0; i--)
            {
                var s = _drawOrder[i];
                if (s.IsVisible && s.OnBack()) { Click(); return; }
            }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            foreach (var s in _drawOrder) if (s.IsVisible) s.Tick(dt);
        }

        // ------------------------------------------------------------ Input routing

        /// <summary>True if the point is over any visible UI element or blocker.</summary>
        public bool IsOverUi(Vector2 p)
        {
            for (int i = _drawOrder.Length - 1; i >= 0; i--)
            {
                var s = _drawOrder[i];
                if (!s.IsVisible) continue;
                if (s.Modal) return true;
                foreach (var r in s.Blockers) if (r.Contains(p)) return true;
                foreach (var it in s.Interactives) if (it.IsInteractable && it.Hit(p)) return true;
            }
            return false;
        }

        private IInteractive FindTarget(Vector2 p, out bool blocked)
        {
            blocked = false;
            for (int i = _drawOrder.Length - 1; i >= 0; i--)
            {
                var s = _drawOrder[i];
                if (!s.IsVisible) continue;
                for (int k = s.Interactives.Count - 1; k >= 0; k--)
                {
                    var it = s.Interactives[k];
                    if (it.IsInteractable && it.Hit(p)) return it;
                }
                if (s.Modal) { blocked = true; return null; }
                foreach (var r in s.Blockers) if (r.Contains(p)) { blocked = true; return null; }
            }
            return null;
        }

        /// <summary>Processes the pointer; returns true when the UI consumed the current press.</summary>
        public bool HandlePointer(PointerInput input)
        {
            if (input.Down)
            {
                _captured = FindTarget(input.Position, out bool blocked);
                _pointerDownOnUi = _captured != null || blocked;
                _captured?.PointerDown(input.Position);
            }
            else if (input.Held && _captured != null)
            {
                if (!_captured.IsInteractable) CancelCapture();
                else _captured.PointerDrag(input.Position);
            }
            if (input.Up)
            {
                if (_captured != null)
                {
                    var c = _captured;
                    _captured = null;
                    bool inside = c.IsInteractable && c.Hit(input.Position) && !input.Cancelled;
                    c.PointerUp(input.Position, inside);
                }
                bool consumed = _pointerDownOnUi;
                _pointerDownOnUi = false;
                return consumed;
            }
            return _pointerDownOnUi;
        }

        private void CancelCapture()
        {
            _captured?.PointerCancel();
            _captured = null;
        }
    }
}
