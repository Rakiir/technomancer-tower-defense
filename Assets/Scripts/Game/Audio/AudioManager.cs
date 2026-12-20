using Technomancer.Core;
using UnityEngine;

namespace Technomancer.Game
{
    /// <summary>
    /// Music and sound effects. Music is synthesised in real time by <see cref="MusicSynth"/>
    /// through a streaming AudioClip; effects are pre-rendered by <see cref="SfxSynth"/> at startup.
    /// A small voice pool with per-sound throttling keeps large battles from becoming noisy.
    /// </summary>
    public sealed class AudioManager : MonoBehaviour
    {
        private const int MusicSampleRate = 24000;
        private const int SfxSampleRate = 22050;
        private const int VoiceCount = 12;

        private AudioSource _music;
        private AudioSource[] _voices;
        private float[] _voiceStart;
        private SoundId[] _voiceSound;
        private AudioClip[] _clips;
        private readonly float[] _lastPlay = new float[SoundInfo.Count];
        private MusicSynth _synth;
        private float _musicVolume = 0.6f, _sfxVolume = 0.8f;
        private bool _musicMuted, _sfxMuted;
        private float _duck = 1f, _duckTarget = 1f;

        public void Init(SettingsData settings)
        {
            _synth = new MusicSynth(MusicSampleRate);
            var clip = AudioClip.Create("Technomancer Synth", MusicSampleRate * 60 * 10, 1, MusicSampleRate, true, OnMusicRead);
            _music = gameObject.AddComponent<AudioSource>();
            _music.clip = clip;
            _music.loop = true;
            _music.playOnAwake = false;
            _music.spatialBlend = 0f;
            _music.priority = 0;

            _clips = new AudioClip[SoundInfo.Count];
            for (int i = 0; i < SoundInfo.Count; i++)
            {
                float[] data = SfxSynth.Render((SoundId)i, SfxSampleRate);
                var c = AudioClip.Create(((SoundId)i).ToString(), data.Length, 1, SfxSampleRate, false);
                c.SetData(data, 0);
                _clips[i] = c;
            }
            _voices = new AudioSource[VoiceCount];
            _voiceStart = new float[VoiceCount];
            _voiceSound = new SoundId[VoiceCount];
            for (int i = 0; i < VoiceCount; i++)
            {
                var src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                src.priority = 64;
                _voices[i] = src;
            }
            for (int i = 0; i < _lastPlay.Length; i++) _lastPlay[i] = -10f;
            ApplySettings(settings);
            _music.Play();
        }

        private void OnMusicRead(float[] data)
        {
            // Called by Unity's audio system to stream the next block of music.
            _synth.Render(data, 1);
        }

        public void ApplySettings(SettingsData s)
        {
            _musicVolume = s.musicVolume;
            _sfxVolume = s.sfxVolume;
            _musicMuted = s.musicMuted;
            _sfxMuted = s.sfxMuted;
            UpdateMusicVolume();
        }

        /// <summary>Lowers music while paused or in menus overlays.</summary>
        public void SetDucked(bool ducked) => _duckTarget = ducked ? 0.45f : 1f;

        private void UpdateMusicVolume()
        {
            if (_music == null) return;
            _music.volume = _musicMuted ? 0f : _musicVolume * _duck;
        }

        private void Update()
        {
            if (!Mathf.Approximately(_duck, _duckTarget))
            {
                _duck = Mathf.MoveTowards(_duck, _duckTarget, Time.unscaledDeltaTime * 1.5f);
                UpdateMusicVolume();
            }
        }

        public void Play(SoundId id, float volumeScale = 1f, float pitchJitter = 0.04f)
        {
            if (_sfxMuted || _sfxVolume <= 0f || _clips == null) return;
            float now = Time.unscaledTime;
            int idx = (int)id;
            if (now - _lastPlay[idx] < SoundInfo.MinInterval(id)) return;

            int active = 0, free = -1, oldest = 0;
            for (int i = 0; i < _voices.Length; i++)
            {
                bool playing = _voices[i].isPlaying;
                if (playing && _voiceSound[i] == id) active++;
                if (!playing && free < 0) free = i;
                if (_voiceStart[i] < _voiceStart[oldest]) oldest = i;
            }
            if (active >= SoundInfo.MaxVoices(id)) return;
            int v = free >= 0 ? free : oldest;
            var src = _voices[v];
            src.Stop();
            src.clip = _clips[idx];
            src.volume = _sfxVolume * SoundInfo.Volume(id) * volumeScale;
            src.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            src.Play();
            _voiceStart[v] = now;
            _voiceSound[v] = id;
            _lastPlay[idx] = now;
        }

        // ------------------------------------------------------------ Session wiring

        private GameSession _session;

        public void Bind(GameSession s)
        {
            Unbind();
            _session = s;
            var ev = s.Events;
            ev.TowerFired += OnTowerFired;
            ev.EnemyKilled += OnEnemyKilled;
            ev.EnemyEscaped += OnEnemyEscaped;
            ev.TowerBuilt += OnTowerBuilt;
            ev.TowerUpgraded += OnTowerUpgraded;
            ev.TowerSold += OnTowerSold;
            ev.WaveStarted += OnWaveStarted;
            ev.WaveCompleted += OnWaveCompleted;
            ev.ProjectileImpact += OnImpact;
            ev.RunEnded += OnRunEnded;
        }

        public void Unbind()
        {
            if (_session == null) return;
            var ev = _session.Events;
            ev.TowerFired -= OnTowerFired;
            ev.EnemyKilled -= OnEnemyKilled;
            ev.EnemyEscaped -= OnEnemyEscaped;
            ev.TowerBuilt -= OnTowerBuilt;
            ev.TowerUpgraded -= OnTowerUpgraded;
            ev.TowerSold -= OnTowerSold;
            ev.WaveStarted -= OnWaveStarted;
            ev.WaveCompleted -= OnWaveCompleted;
            ev.ProjectileImpact -= OnImpact;
            ev.RunEnded -= OnRunEnded;
            _session = null;
        }

        private void OnTowerFired(Tower t) => Play(SoundInfo.ForTower(t.Type));
        private void OnEnemyKilled(Enemy e, Tower t) => Play(SoundId.EnemyDestroyed, e.Type == EnemyType.Tank ? 1f : 0.8f, 0.1f);
        private void OnEnemyEscaped(Enemy e) => Play(SoundId.EnemyEscaped);
        private void OnTowerBuilt(Tower t) => Play(SoundId.TowerBuilt, 1f, 0f);
        private void OnTowerUpgraded(Tower t) => Play(SoundId.TowerUpgraded, 1f, 0f);
        private void OnTowerSold(Tower t, int refund) => Play(SoundId.TowerSold, 1f, 0f);
        private void OnWaveStarted(WavePlan p) => Play(SoundId.WaveStart, 1f, 0f);
        private void OnWaveCompleted(int w, int r) => Play(SoundId.WaveComplete, 1f, 0f);
        private void OnImpact(Vec2 at, float radius, TowerType type) { if (radius > 0f) Play(SoundId.Explosion, 0.6f, 0.1f); }
        private void OnRunEnded() => Play(SoundId.GameOver, 1f, 0f);
    }
}
