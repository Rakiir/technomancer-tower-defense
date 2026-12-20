using Technomancer.Core;
using UnityEngine;

namespace Technomancer.Game
{
    /// <summary>End-of-run summary: score, leaderboard placement, run statistics and replay options.</summary>
    public sealed class GameOverScreen : UIScreen
    {
        protected override int SortBase => 40;

        private UIPanel _overlay, _panel;
        private UILabel _title, _scoreCaption, _score, _rank;
        private readonly UILabel[] _statNames = new UILabel[5];
        private readonly UILabel[] _statValues = new UILabel[5];
        private UILabel _seed;
        private UIButton _retry, _newMap, _menu;
        private float _shownAt;
        private bool _highlight;

        private static readonly string[] StatCaptions = { "WAVE REACHED", "ENEMIES DESTROYED", "LIVES REMAINING", "RUN TIME", "MAP" };

        protected override void Build()
        {
            Modal = true;
            _overlay = new UIPanel(R, UIColors.Overlay, Color.clear, 0f, 0f, 0);
            _panel = new UIPanel(R, UIColors.PanelFill, C(Palette.Lives).WithAlpha(0.6f), 24f, 2.5f, 2);
            _title = new UILabel(R, "CORE BREACHED", S(58f), C(Palette.Lives), TextAnchor.MiddleCenter, true, 6);
            _scoreCaption = new UILabel(R, "FINAL SCORE", S(24f), UIColors.Dim, TextAnchor.MiddleCenter, false, 6);
            _score = new UILabel(R, "0", S(64f), C(Palette.Credits), TextAnchor.MiddleCenter, true, 6);
            _rank = new UILabel(R, "", S(28f), C(Palette.Wave), TextAnchor.MiddleCenter, false, 6);
            for (int i = 0; i < _statNames.Length; i++)
            {
                _statNames[i] = new UILabel(R, StatCaptions[i], S(24f), UIColors.Dim, TextAnchor.MiddleLeft, false, 6);
                _statValues[i] = new UILabel(R, "", S(26f), UIColors.White, TextAnchor.MiddleRight, false, 6);
            }
            _seed = new UILabel(R, "", S(20f), UIColors.Dim, TextAnchor.MiddleCenter, false, 6);
            _retry = Button("RETRY MAP", C(Palette.Wave), RetrySameMap, 32f).WithIcon(ShapeId.IconPlay, 36f, C(Palette.Wave));
            _newMap = Button("NEW MAP", C(Palette.Credits), () => G.StartNewRun(), 32f).WithIcon(ShapeId.IconWave, 36f, C(Palette.Credits));
            _menu = Button("MAIN MENU", C(Palette.Lives), () => G.QuitToMenu(), 32f).WithIcon(ShapeId.IconClose, 32f, C(Palette.Lives));
        }

        private void RetrySameMap()
        {
            var r = G.Flow.LastResult;
            if (r != null && r.Record != null) G.StartNewRun(r.Record.mapSeed);
            else G.StartNewRun();
        }

        public override void OnShow()
        {
            _shownAt = Time.unscaledTime;
            var r = G.Flow.LastResult;
            if (r == null || r.Record == null) return;
            var rec = r.Record;
            _score.SetText(Thousands(rec.score));
            _highlight = r.Rank >= 0;
            if (r.IsPersonalBest) _rank.SetText("NEW HIGH SCORE!");
            else if (r.Rank >= 0) _rank.SetText("RANKED #" + (r.Rank + 1) + " ON THE LOCAL BOARD");
            else _rank.SetText("Best: " + Thousands(G.Flow.HighScores.BestScore));
            _rank.SetColor(_highlight ? C(Palette.Wave) : UIColors.Dim);
            _statValues[0].SetText(rec.highestWave.ToString());
            _statValues[1].SetText(Thousands(rec.enemiesDestroyed));
            _statValues[2].SetText(rec.livesRemaining.ToString());
            _statValues[3].SetText(Duration(rec.runDurationSeconds));
            _statValues[4].SetText(rec.mapPattern);
            _seed.SetText("Map seed " + rec.mapSeed + "  ·  Retry replays this exact map");
            Layout();
        }

        public override void Layout()
        {
            Rect s = Safe;
            _overlay.SetRect(new Rect(0, 0, Screen.width, Screen.height));
            float w = Mathf.Min(S(860), s.width * 0.94f), h = S(1260);
            Rect p = new Rect(s.center.x - w * 0.5f, s.center.y - h * 0.5f, w, h);
            _panel.SetRect(p);
            float cx = p.center.x;
            Cap(_title, 58f); _title.SetPosition(cx, p.yMax - S(90)); _title.FitWidth(w * 0.9f);
            Cap(_scoreCaption, 24f); _scoreCaption.SetPosition(cx, p.yMax - S(180));
            Cap(_score, 64f); _score.SetPosition(cx, p.yMax - S(250)); _score.FitWidth(w * 0.9f);
            Cap(_rank, 28f); _rank.SetPosition(cx, p.yMax - S(330)); _rank.FitWidth(w * 0.9f);

            float y = p.yMax - S(420);
            float left = p.xMin + S(60), right = p.xMax - S(60);
            for (int i = 0; i < _statNames.Length; i++)
            {
                Cap(_statNames[i], 24f); _statNames[i].SetPosition(left, y);
                Cap(_statValues[i], 26f); _statValues[i].SetPosition(right, y);
                y -= S(58);
            }
            Cap(_seed, 20f); _seed.SetPosition(cx, y - S(6)); _seed.FitWidth(w * 0.9f);

            float bw = w - S(120), bh = S(100), gap = S(22);
            float by = p.yMin + S(40) + 2 * (bh + gap);
            _retry.SetRect(new Rect(cx - bw * 0.5f, by, bw, bh)); by -= bh + gap;
            _newMap.SetRect(new Rect(cx - bw * 0.5f, by, bw, bh)); by -= bh + gap;
            _menu.SetRect(new Rect(cx - bw * 0.5f, by, bw, bh));
        }

        public override void Tick(float dt)
        {
            float t = Time.unscaledTime - _shownAt;
            // Fade the score in, then pulse the rank line on a ranked result.
            _score.SetColor(C(Palette.Credits).WithAlpha(Mathf.Clamp01(t / 0.4f)));
            if (_highlight)
            {
                float a = 0.7f + 0.3f * Mathf.Sin(t * 4f);
                _rank.SetColor(C(Palette.Wave).WithAlpha(a));
            }
        }

        public override bool OnBack()
        {
            G.QuitToMenu();
            return true;
        }
    }
}
