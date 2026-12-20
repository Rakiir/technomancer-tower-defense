using Technomancer.Core;
using UnityEngine;

namespace Technomancer.Game
{
    public sealed class MainMenuScreen : UIScreen
    {
        private UILabel _title, _subtitle, _footer, _version;
        private UIIcon _emblem, _emblemInner;
        private UIButton _play, _scores, _settings, _exit;

        protected override void Build()
        {
            Modal = true;
            Color cyan = C(Palette.Wave);
            _emblem = new UIIcon(R, ShapeId.Hexagram, C(Palette.Sniper).WithAlpha(0.8f), 520f, 1);
            _emblemInner = new UIIcon(R, ShapeId.PortalEntrance, cyan.WithAlpha(0.7f), 300f, 2);
            _title = Label("TECHNOMANCER", 64f, UIColors.White, TextAnchor.MiddleCenter, true);
            _subtitle = Label("T O W E R   D E F E N S E", 30f, cyan);
            _play = Button("PLAY", cyan, () => G.StartNewRun(), 44f).WithIcon(ShapeId.IconPlay, 46f, cyan);
            _scores = Button("HIGH SCORES", C(Palette.Credits), () => M.OpenHighScores(), 34f).WithIcon(ShapeId.IconWave, 40f, C(Palette.Credits));
            _settings = Button("SETTINGS", C(Palette.Thumper), () => M.OpenSettings(this), 34f).WithIcon(ShapeId.IconTarget, 40f, C(Palette.Thumper));
            _exit = Button("EXIT", C(Palette.Lives), () => Application.Quit(), 34f).WithIcon(ShapeId.IconClose, 36f, C(Palette.Lives));
            _footer = Label("Free & open source  ·  No ads  ·  No tracking  ·  Fully offline", 20f, UIColors.Dim);
            _version = Label("v" + Application.version, 18f, UIColors.Dim);
        }

        private static bool ExitSupported =>
            Application.platform != RuntimePlatform.WebGLPlayer && Application.platform != RuntimePlatform.IPhonePlayer;

        public override void Layout()
        {
            Rect s = Safe;
            float cx = s.center.x;
            float titleY = s.yMax - s.height * 0.24f;
            _emblem.SetShape(ShapeId.Hexagram, C(Palette.Sniper).WithAlpha(0.8f), 560f);
            _emblem.SetPosition(new Vector2(cx, titleY - S(10)));
            _emblemInner.SetShape(ShapeId.PortalEntrance, C(Palette.Wave).WithAlpha(0.7f), 320f);
            _emblemInner.SetPosition(new Vector2(cx, titleY - S(10)));
            Cap(_title, 64f); _title.SetPosition(cx, titleY + S(30)); _title.FitWidth(s.width * 0.92f);
            Cap(_subtitle, 30f); _subtitle.SetPosition(cx, titleY - S(50)); _subtitle.FitWidth(s.width * 0.9f);

            float bw = S(620), bh = S(120), gap = S(30);
            float y = s.yMin + s.height * 0.5f - bh;
            _play.SetRect(new Rect(cx - bw * 0.5f, y, bw, bh * 1.1f));
            y -= bh + gap;
            _scores.SetRect(new Rect(cx - bw * 0.5f, y, bw, bh));
            y -= bh + gap;
            _settings.SetRect(new Rect(cx - bw * 0.5f, y, bw, bh));
            y -= bh + gap;
            _exit.SetRect(new Rect(cx - bw * 0.5f, y, bw, bh));
            _exit.SetVisible(ExitSupported);

            Cap(_footer, 20f); _footer.SetPosition(cx, s.yMin + S(80)); _footer.FitWidth(s.width * 0.94f);
            Cap(_version, 18f); _version.SetPosition(cx, s.yMin + S(40));
        }

        public override void Tick(float dt)
        {
            float t = Time.unscaledTime;
            _emblem.SetRotation(t * 6f);
            _emblemInner.SetRotation(-t * 14f);
            float pulse = 1f + 0.015f * Mathf.Sin(t * 1.5f);
            _emblemInner.T.localScale = new Vector3(pulse, pulse, 1f);
        }

        public override bool OnBack()
        {
            if (ExitSupported) Application.Quit();
            return true;
        }
    }

    public sealed class PauseScreen : UIScreen
    {
        private UIPanel _overlay, _panel;
        private UILabel _title, _info;
        private UIButton _resume, _restart, _settings, _menu;

        protected override void Build()
        {
            Modal = true;
            _overlay = new UIPanel(R, UIColors.Overlay, Color.clear, 0f, 0f, 0);
            _panel = new UIPanel(R, UIColors.PanelFill, UIColors.PanelOutline, 24f, 2.5f, 2);
            _title = new UILabel(R, "PAUSED", S(56f), UIColors.White, TextAnchor.MiddleCenter, true, 6);
            _info = new UILabel(R, "", S(22f), UIColors.Dim, TextAnchor.MiddleCenter, false, 6);
            Color cyan = C(Palette.Wave);
            _resume = PanelButton("RESUME", cyan, () => G.Flow.Resume());
            _restart = PanelButton("RESTART", C(Palette.Credits), () =>
                M.Confirm.Open("Restart this run?", "Your current progress will be lost.", "RESTART", () => G.StartNewRun()));
            _settings = PanelButton("SETTINGS", C(Palette.Thumper), () => M.OpenSettings(this));
            _menu = PanelButton("MAIN MENU", C(Palette.Lives), () =>
                M.Confirm.Open("Quit to main menu?", "This run will end without a high score.", "QUIT", () => G.QuitToMenu()));
        }

        protected override int SortBase => 40;

        private UIButton PanelButton(string text, Color accent, System.Action action) => Button(text, accent, action, 36f);

        public override void Layout()
        {
            Rect s = Safe;
            _overlay.SetRect(new Rect(0, 0, Screen.width, Screen.height));
            float w = S(720), h = S(860);
            Rect p = new Rect(s.center.x - w * 0.5f, s.center.y - h * 0.5f, w, h);
            _panel.SetRect(p);
            Cap(_title, 56f); _title.SetPosition(p.center.x, p.yMax - S(90));
            Cap(_info, 22f); _info.SetPosition(p.center.x, p.yMax - S(160));
            float bw = S(560), bh = S(110), gap = S(28);
            float y = p.yMax - S(320);
            foreach (var b in new[] { _resume, _restart, _settings, _menu })
            {
                b.SetRect(new Rect(p.center.x - bw * 0.5f, y, bw, bh));
                y -= bh + gap;
            }
        }

        public override void Tick(float dt)
        {
            var s = G.Session;
            if (s != null) _info.SetText("Wave " + Mathf.Max(1, s.WaveNumber) + "  ·  Score " + Thousands(s.Score.Score) + "  ·  Map " + s.Map.PatternName + " #" + s.Seed);
        }

        public override bool OnBack()
        {
            G.Flow.Resume();
            return true;
        }
    }

    public sealed class ConfirmDialog : UIScreen
    {
        protected override int SortBase => 80;

        private UIPanel _overlay, _panel;
        private UILabel _title, _body;
        private UIButton _ok, _cancel;
        private System.Action _onConfirm;

        protected override void Build()
        {
            Modal = true;
            _overlay = new UIPanel(R, UIColors.Overlay, Color.clear, 0f, 0f, 0);
            _panel = new UIPanel(R, UIColors.PanelFill, C(Palette.Lives).WithAlpha(0.7f), 24f, 2.5f, 2);
            _title = new UILabel(R, "", S(40f), UIColors.White, TextAnchor.MiddleCenter, false, 6);
            _body = new UILabel(R, "", S(24f), UIColors.Dim, TextAnchor.MiddleCenter, false, 6);
            _cancel = Button("CANCEL", UIColors.White, Hide, 32f);
            _ok = Button("CONFIRM", C(Palette.Lives), () => { Hide(); _onConfirm?.Invoke(); }, 32f);
        }

        public void Open(string title, string body, string confirmLabel, System.Action onConfirm)
        {
            _title.SetText(title);
            _body.SetText(body);
            _ok.SetText(confirmLabel);
            _onConfirm = onConfirm;
            Show();
            Layout();
        }

        public override void Layout()
        {
            Rect s = Safe;
            _overlay.SetRect(new Rect(0, 0, Screen.width, Screen.height));
            float w = S(820), h = S(440);
            Rect p = new Rect(s.center.x - w * 0.5f, s.center.y - h * 0.5f, w, h);
            _panel.SetRect(p);
            Cap(_title, 40f); _title.SetPosition(p.center.x, p.yMax - S(90)); _title.FitWidth(w * 0.9f);
            Cap(_body, 24f); _body.SetPosition(p.center.x, p.yMax - S(170)); _body.FitWidth(w * 0.9f);
            float bw = S(330), bh = S(110);
            _cancel.SetRect(new Rect(p.center.x - bw - S(15), p.yMin + S(40), bw, bh));
            _ok.SetRect(new Rect(p.center.x + S(15), p.yMin + S(40), bw, bh));
        }

        public override bool OnBack()
        {
            Hide();
            return true;
        }
    }
}
