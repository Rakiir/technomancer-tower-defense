using Technomancer.Core;
using UnityEngine;

namespace Technomancer.Game
{
    /// <summary>Audio volumes and mutes, range display, local data reset and about/license info.</summary>
    public sealed class SettingsScreen : UIScreen
    {
        protected override int SortBase => 60;

        private UIPanel _bg;
        private UILabel _title, _musicLabel, _sfxLabel, _musicValue, _sfxValue, _rangesLabel, _dataLabel, _about;
        private UISlider _music, _sfx;
        private UIButton _musicMute, _sfxMute, _ranges, _reset, _back;
        private float _lastSfxPreview;

        protected override void Build()
        {
            Modal = true;
            _bg = new UIPanel(R, new Color(0.02f, 0.025f, 0.07f, 0.95f), Color.clear, 0f, 0f, 0);
            _title = new UILabel(R, "SETTINGS", S(52f), C(Palette.Thumper), TextAnchor.MiddleCenter, true, 6);

            _musicLabel = new UILabel(R, "MUSIC", S(28f), UIColors.White, TextAnchor.MiddleLeft, false, 6);
            _musicValue = new UILabel(R, "", S(24f), UIColors.Dim, TextAnchor.MiddleRight, false, 6);
            _music = new UISlider(R, C(Palette.Wave));
            _music.OnChanged = v => { G.Settings.musicVolume = v; G.Settings.musicMuted = false; ApplyLive(); };
            Interactives.Add(_music);
            _musicMute = Button("MUTE", C(Palette.Wave), () => { G.Settings.musicMuted = !G.Settings.musicMuted; Commit(); }, 26f);

            _sfxLabel = new UILabel(R, "SOUND EFFECTS", S(28f), UIColors.White, TextAnchor.MiddleLeft, false, 6);
            _sfxValue = new UILabel(R, "", S(24f), UIColors.Dim, TextAnchor.MiddleRight, false, 6);
            _sfx = new UISlider(R, C(Palette.MachineGun));
            _sfx.OnChanged = v =>
            {
                G.Settings.sfxVolume = v; G.Settings.sfxMuted = false; ApplyLive();
                if (Time.unscaledTime - _lastSfxPreview > 0.12f) { _lastSfxPreview = Time.unscaledTime; M.Click(); }
            };
            Interactives.Add(_sfx);
            _sfxMute = Button("MUTE", C(Palette.MachineGun), () => { G.Settings.sfxMuted = !G.Settings.sfxMuted; Commit(); }, 26f);

            _rangesLabel = new UILabel(R, "SHOW ALL TOWER RANGES", S(26f), UIColors.White, TextAnchor.MiddleLeft, false, 6);
            _ranges = Button("OFF", C(Palette.Sniper), () => { G.Settings.showAllRanges = !G.Settings.showAllRanges; Commit(); }, 26f);

            _dataLabel = new UILabel(R, "High scores and statistics are stored only on this device.", S(20f), UIColors.Dim, TextAnchor.MiddleCenter, false, 6);
            _reset = Button("RESET SCORES & STATS", C(Palette.Lives), () =>
                M.Confirm.Open("Reset all records?", "High scores and statistics will be erased. Settings are kept.", "RESET",
                    () => { G.ResetRecords(); Refresh(); }), 28f);

            _about = new UILabel(R,
                "Technomancer Tower Defense v" + Application.version + "\n" +
                "Free and open source software (GPL-3.0)\n" +
                "No ads · No purchases · No accounts · No tracking · Works offline\n" +
                "Fonts: Orbitron & Rajdhani (SIL Open Font License)\n" +
                "Music and sound are synthesized on the device",
                S(19f), UIColors.Dim, TextAnchor.MiddleCenter, false, 6);
            _back = Button("BACK", UIColors.White, () => M.CloseSettings(), 30f).WithIcon(ShapeId.IconClose, 30f, UIColors.White);
        }

        public override void OnShow() => Refresh();

        /// <summary>Applies volume changes immediately; saving waits until the screen closes.</summary>
        private void ApplyLive()
        {
            G.Audio.ApplySettings(G.Settings);
            RefreshLabels();
        }

        private void Commit()
        {
            G.ApplySettings();
            Refresh();
        }

        private void Refresh()
        {
            var st = G.Settings;
            _music.SetValue(st.musicVolume);
            _sfx.SetValue(st.sfxVolume);
            RefreshLabels();
        }

        private void RefreshLabels()
        {
            var st = G.Settings;
            _musicValue.SetText(st.musicMuted ? "MUTED" : Mathf.RoundToInt(st.musicVolume * 100f) + "%");
            _sfxValue.SetText(st.sfxMuted ? "MUTED" : Mathf.RoundToInt(st.sfxVolume * 100f) + "%");
            _musicMute.Selected = st.musicMuted;
            _musicMute.SetText(st.musicMuted ? "MUTED" : "MUTE");
            _sfxMute.Selected = st.sfxMuted;
            _sfxMute.SetText(st.sfxMuted ? "MUTED" : "MUTE");
            _ranges.Selected = st.showAllRanges;
            _ranges.SetText(st.showAllRanges ? "ON" : "OFF");
        }

        public override void Layout()
        {
            Rect s = Safe;
            _bg.SetRect(new Rect(0, 0, Screen.width, Screen.height));
            float cx = s.center.x;
            float w = Mathf.Min(S(900), s.width * 0.92f);
            float left = cx - w * 0.5f, right = cx + w * 0.5f;
            Cap(_title, 52f); _title.SetPosition(cx, s.yMax - S(90));

            float muteW = S(200), rowH = S(90);
            float y = s.yMax - S(230);
            Cap(_musicLabel, 28f); _musicLabel.SetPosition(left, y);
            Cap(_musicValue, 24f); _musicValue.SetPosition(right, y);
            y -= S(80);
            _music.SetRect(new Rect(left + S(20), y - rowH * 0.5f, w - muteW - S(70), rowH));
            _musicMute.SetRect(new Rect(right - muteW, y - rowH * 0.5f, muteW, rowH));

            y -= S(140);
            Cap(_sfxLabel, 28f); _sfxLabel.SetPosition(left, y);
            Cap(_sfxValue, 24f); _sfxValue.SetPosition(right, y);
            y -= S(80);
            _sfx.SetRect(new Rect(left + S(20), y - rowH * 0.5f, w - muteW - S(70), rowH));
            _sfxMute.SetRect(new Rect(right - muteW, y - rowH * 0.5f, muteW, rowH));

            y -= S(150);
            Cap(_rangesLabel, 26f); _rangesLabel.SetPosition(left, y); _rangesLabel.FitWidth(w - muteW - S(30));
            _ranges.SetRect(new Rect(right - muteW, y - rowH * 0.5f, muteW, rowH));

            y -= S(150);
            Cap(_dataLabel, 20f); _dataLabel.SetPosition(cx, y); _dataLabel.FitWidth(w);
            y -= S(90);
            _reset.SetRect(new Rect(cx - S(300), y - S(50), S(600), S(100)));

            float bh = S(100);
            float backY = s.yMin + S(40);
            Cap(_about, 19f);
            _about.SetPosition(cx, backY + bh + S(130));
            _about.FitWidth(w);
            _back.SetRect(new Rect(cx - S(210), backY, S(420), bh));
        }

        public override void OnHide() => G.ApplySettings();

        public override bool OnBack()
        {
            M.CloseSettings();
            return true;
        }
    }
}
