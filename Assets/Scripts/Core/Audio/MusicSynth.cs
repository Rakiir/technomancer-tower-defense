using System;

namespace Technomancer.Core
{
    /// <summary>
    /// Real-time generative retro-futuristic synth soundtrack.
    ///
    /// Instead of a short loop, the arrangement is composed on the fly from sections
    /// (intro, build, groove, breakdown, peak). Each section chooses chord progressions,
    /// arpeggio and bass patterns, and layer levels, which crossfade gradually, so the music
    /// evolves continuously without obvious repetition.
    ///
    /// Voices: detuned saw pad with slow filter sweep, filtered analog-style bass, pulse arpeggio
    /// with tempo-synced echo, soft lead, and subtle kick / snare / hi-hat.
    /// <see cref="Render"/> is allocation free and safe to call from the audio thread.
    /// </summary>
    public sealed class MusicSynth
    {
        private enum Section { Intro, Build, Groove, Breakdown, Peak }

        private const int Layers = 7;
        private const int Pad = 0, Bass = 1, Arp = 2, Kick = 3, Hat = 4, Snare = 5, Lead = 6;

        private static readonly int[] Minor = { 0, 2, 3, 5, 7, 8, 10 };
        private static readonly int[][] Progressions =
        {
            new[] { 0, 5, 2, 6 },   // i  VI  III VII
            new[] { 0, 3, 5, 4 },   // i  iv  VI  v
            new[] { 0, 6, 5, 6 },   // i  VII VI  VII
            new[] { 5, 6, 0, 0 },   // VI VII i   i
            new[] { 0, 2, 3, 5 },   // i  III iv  VI
            new[] { 3, 0, 5, 4 },   // iv i   VI  v
        };
        private static readonly int[] KeyRoots = { 45, 43, 48, 41, 46 }; // A, G, C, F, Bb (minor keys)

        // Bass patterns: -1 = rest, otherwise chord-tone index offset (0 root, 1 fifth, 2 octave)
        private static readonly int[][] BassPatterns =
        {
            new[] { 0, -1, -1, 0, -1, -1, 0, -1, 0, -1, -1, 0, -1, -1, 2, -1 },
            new[] { 0, -1, 0, -1, 2, -1, 0, -1, 0, -1, 0, -1, 1, -1, 2, -1 },
            new[] { 0, -1, -1, -1, -1, -1, -1, -1, 0, -1, -1, -1, 1, -1, -1, -1 },
            new[] { 0, 0, -1, 0, -1, 0, 2, -1, 0, 0, -1, 0, -1, 1, 2, -1 },
        };

        private readonly int _sr;
        private readonly float _invSr;
        private readonly float[] _midiFreq = new float[128];
        private uint _noise = 0x9E3779B9u;
        private readonly Rng _rng;

        // Timing
        private readonly int _samplesPerStep;
        private int _stepCounter;
        private int _step;      // 0..15 within the bar
        private long _bar;

        // Arrangement
        private Section _section = Section.Intro;
        private int _sectionBarsLeft;
        private int[] _progression = Progressions[0];
        private int _keyRoot = 45;
        private int _bassPattern;
        private int _arpPattern;
        private int _arpOctave;
        private int _sectionsSinceKeyChange;
        private readonly float[] _layerTarget = new float[Layers];
        private readonly float[] _layerGain = new float[Layers];

        // Current chord (MIDI notes, root position triad + 7th option)
        private readonly int[] _chord = new int[4];

        // Pad
        private readonly float[] _padPhase = new float[6];
        private readonly float[] _padFreq = new float[6];
        private readonly float[] _padTargetFreq = new float[6];
        private float _padLp1, _padLp2;
        private double _lfoPhase;

        // Bass
        private float _bassPhase, _bassSubPhase, _bassFreq, _bassEnv;
        private float _svfLow, _svfBand;

        // Arp
        private float _arpPhase, _arpFreq, _arpEnv;
        private readonly float[] _delay;
        private int _delayPos;

        // Lead
        private float _leadPhase, _leadFreq, _leadTargetFreq, _leadEnv, _leadEnvTarget;
        private double _vibPhase;

        // Drums
        private float _kickPhase, _kickEnv, _kickPitch;
        private float _snareEnv, _hatEnv, _hatHp, _hatPrev, _snareLp;

        public float MasterGain = 0.9f;

        public MusicSynth(int sampleRate, int seed = 0)
        {
            _sr = Math.Max(8000, sampleRate);
            _invSr = 1f / _sr;
            for (int i = 0; i < 128; i++) _midiFreq[i] = 440f * (float)Math.Pow(2.0, (i - 69) / 12.0);
            _rng = new Rng(seed == 0 ? 20261220 : seed);
            const float bpm = 100f;
            _samplesPerStep = (int)(_sr * 60f / bpm / 4f);
            _delay = new float[_samplesPerStep * 3 + 1];
            StartSection(Section.Intro);
            SetChord(0);
            for (int i = 0; i < 6; i++) _padFreq[i] = _padTargetFreq[i];
        }

        public long BarsPlayed => _bar;

        private float Noise()
        {
            _noise ^= _noise << 13;
            _noise ^= _noise >> 17;
            _noise ^= _noise << 5;
            return (_noise & 0xFFFFFF) / 8388608f - 1f;
        }

        private int ScaleNote(int degree, int octaveOffset)
        {
            int oct = degree / 7;
            int d = degree % 7;
            if (d < 0) { d += 7; oct--; }
            int n = _keyRoot + Minor[d] + 12 * (oct + octaveOffset);
            return Math.Max(0, Math.Min(127, n));
        }

        private void SetChord(int barInPhrase)
        {
            int degree = _progression[barInPhrase % _progression.Length];
            _chord[0] = ScaleNote(degree, 0);
            _chord[1] = ScaleNote(degree + 2, 0);
            _chord[2] = ScaleNote(degree + 4, 0);
            _chord[3] = ScaleNote(degree + 6, 0);
            // Pad voices: triad one octave up, two detuned oscillators each.
            for (int v = 0; v < 3; v++)
            {
                float f = _midiFreq[Math.Min(127, _chord[v] + 12)];
                _padTargetFreq[v * 2] = f * 1.004f;
                _padTargetFreq[v * 2 + 1] = f * 0.996f;
            }
        }

        private void StartSection(Section s)
        {
            _section = s;
            _sectionBarsLeft = s == Section.Intro ? 8 : (_rng.Chance(0.5f) ? 8 : 16);
            if (s != Section.Intro && _rng.Chance(0.6f)) _progression = Progressions[_rng.Range(0, Progressions.Length)];
            _bassPattern = _rng.Range(0, BassPatterns.Length);
            _arpPattern = _rng.Range(0, 4);
            _arpOctave = _rng.Range(1, 3);
            _sectionsSinceKeyChange++;
            if (_sectionsSinceKeyChange >= 4 && s == Section.Build && _rng.Chance(0.6f))
            {
                _keyRoot = KeyRoots[_rng.Range(0, KeyRoots.Length)];
                _sectionsSinceKeyChange = 0;
            }

            float[] t = _layerTarget;
            switch (s)
            {
                case Section.Intro: Set(t, 0.9f, 0f, 0.45f, 0f, 0.15f, 0f, 0f); break;
                case Section.Build: Set(t, 0.8f, 0.8f, 0.7f, 0f, 0.5f, 0.2f, 0f); break;
                case Section.Groove: Set(t, 0.65f, 1f, 0.8f, 0.85f, 0.6f, 0.5f, _rng.Chance(0.4f) ? 0.4f : 0f); break;
                case Section.Breakdown: Set(t, 1f, 0.45f, 0.3f, 0f, 0.1f, 0f, 0.6f); break;
                case Section.Peak: Set(t, 0.75f, 1f, 0.9f, 1f, 0.75f, 0.65f, 0.55f); break;
            }
        }

        private static void Set(float[] t, float pad, float bass, float arp, float kick, float hat, float snare, float lead)
        {
            t[Pad] = pad; t[Bass] = bass; t[Arp] = arp; t[Kick] = kick; t[Hat] = hat; t[Snare] = snare; t[Lead] = lead;
        }

        private Section NextSection()
        {
            switch (_section)
            {
                case Section.Intro: return Section.Build;
                case Section.Build: return _rng.Chance(0.6f) ? Section.Groove : Section.Peak;
                case Section.Groove:
                {
                    float r = _rng.NextFloat();
                    return r < 0.4f ? Section.Breakdown : (r < 0.75f ? Section.Peak : Section.Groove);
                }
                case Section.Peak: return _rng.Chance(0.55f) ? Section.Breakdown : Section.Groove;
                default: return Section.Build;
            }
        }

        private void OnStep()
        {
            int s = _step;
            if (s == 0)
            {
                if (_bar > 0)
                {
                    _sectionBarsLeft--;
                    if (_sectionBarsLeft <= 0) StartSection(NextSection());
                }
                SetChord((int)(_bar % 4));
                // Lead: occasionally start a long note on a chord tone or scale neighbour.
                if (_layerTarget[Lead] > 0f && _bar % 2 == 0 && _rng.Chance(0.7f))
                {
                    int pick = _chord[_rng.Range(0, 4)] + 12 + (_rng.Chance(0.3f) ? 2 : 0);
                    _leadTargetFreq = _midiFreq[Math.Min(127, pick)];
                    if (_leadFreq <= 0f) _leadFreq = _leadTargetFreq;
                    _leadEnvTarget = 1f;
                }
                else if (_bar % 2 == 1) _leadEnvTarget = 0f;
            }

            // Bass
            int bp = BassPatterns[_bassPattern][s];
            if (bp >= 0)
            {
                int note = bp == 0 ? _chord[0] - 12 : (bp == 1 ? _chord[2] - 12 : _chord[0]);
                _bassFreq = _midiFreq[Math.Max(0, note)];
                _bassEnv = 1f;
            }

            // Arpeggio (16ths, sometimes 8ths in calmer sections)
            bool arpOn = _section == Section.Breakdown || _section == Section.Intro ? (s % 2 == 0) : true;
            if (arpOn)
            {
                int idx;
                int count = 6;
                int pos = (s / (_section == Section.Breakdown || _section == Section.Intro ? 2 : 1)) % count;
                switch (_arpPattern)
                {
                    case 0: idx = pos; break;                                  // up
                    case 1: idx = count - 1 - pos; break;                      // down
                    case 2: idx = pos < 3 ? pos * 2 : (count - 1 - pos) * 2 + 1; break; // zigzag
                    default: idx = (pos * 5 + (int)(_bar % 3)) % count; break; // shuffled
                }
                int note = _chord[idx % 3] + 12 * (_arpOctave + idx / 3);
                _arpFreq = _midiFreq[Math.Min(127, note)];
                _arpEnv = 1f;
            }

            // Drums
            bool fourOnFloor = _section == Section.Peak;
            if (s == 0 || s == 8 || (fourOnFloor && (s == 4 || s == 12)) || (s == 14 && _bar % 4 == 3))
            {
                _kickEnv = 1f;
                _kickPitch = 1f;
                _kickPhase = 0f;
            }
            if (s == 4 || s == 12) _snareEnv = 1f;
            if (s % 2 == 0 || _section == Section.Peak) _hatEnv = (s % 4 == 2) ? 1f : 0.55f;
        }

        /// <summary>Fills an interleaved buffer with music.</summary>
        public void Render(float[] data, int channels)
        {
            if (channels < 1) channels = 1;
            int frames = data.Length / channels;
            float gainSmooth = 1f - (float)Math.Exp(-1.0 / (_sr * 2.5)); // ~2.5 s layer crossfades
            float glide = 1f - (float)Math.Exp(-1.0 / (_sr * 0.25));
            float bassDecay = (float)Math.Exp(-1.0 / (_sr * 0.22));
            float arpDecay = (float)Math.Exp(-1.0 / (_sr * 0.12));
            float kickDecay = (float)Math.Exp(-1.0 / (_sr * 0.16));
            float kickPitchDecay = (float)Math.Exp(-1.0 / (_sr * 0.03));
            float snareDecay = (float)Math.Exp(-1.0 / (_sr * 0.09));
            float hatDecay = (float)Math.Exp(-1.0 / (_sr * 0.025));
            float leadEnvRate = 1f - (float)Math.Exp(-1.0 / (_sr * 0.6));

            for (int f = 0; f < frames; f++)
            {
                if (_stepCounter <= 0)
                {
                    OnStep();
                    _stepCounter = _samplesPerStep;
                    _step++;
                    if (_step >= 16) { _step = 0; _bar++; }
                }
                _stepCounter--;

                for (int l = 0; l < Layers; l++) _layerGain[l] += (_layerTarget[l] - _layerGain[l]) * gainSmooth;

                // ---- Pad: detuned saws through a slowly sweeping two-pole lowpass
                _lfoPhase += 0.045 * _invSr;
                if (_lfoPhase > 1.0) _lfoPhase -= 1.0;
                float lfo = (float)Math.Sin(_lfoPhase * Math.PI * 2.0);
                float pad = 0f;
                for (int v = 0; v < 6; v++)
                {
                    _padFreq[v] += (_padTargetFreq[v] - _padFreq[v]) * glide;
                    _padPhase[v] += _padFreq[v] * _invSr;
                    if (_padPhase[v] >= 1f) _padPhase[v] -= 1f;
                    pad += _padPhase[v] * 2f - 1f;
                }
                float padCut = 0.025f + 0.02f * lfo;
                _padLp1 += (pad - _padLp1) * padCut;
                _padLp2 += (_padLp1 - _padLp2) * padCut;
                float padOut = _padLp2 * 0.16f;

                // ---- Bass: saw + sub square through resonant SVF with envelope
                _bassEnv *= bassDecay;
                _bassPhase += _bassFreq * _invSr;
                if (_bassPhase >= 1f) _bassPhase -= 1f;
                _bassSubPhase += _bassFreq * 0.5f * _invSr;
                if (_bassSubPhase >= 1f) _bassSubPhase -= 1f;
                float braw = (_bassPhase * 2f - 1f) * 0.7f + (_bassSubPhase < 0.5f ? 0.45f : -0.45f);
                float cutoffHz = 140f + 1300f * _bassEnv * _bassEnv;
                float fc = 2f * (float)Math.Sin(Math.PI * Math.Min(cutoffHz, _sr * 0.2f) * _invSr);
                _svfLow += fc * _svfBand;
                float high = braw - _svfLow - 0.45f * _svfBand;
                _svfBand += fc * high;
                float bassOut = _svfLow * (0.25f + 0.75f * Math.Min(1f, _bassEnv * 3f)) * 0.42f;

                // ---- Arp: pulse wave with echo
                _arpEnv *= arpDecay;
                _arpPhase += _arpFreq * _invSr;
                if (_arpPhase >= 1f) _arpPhase -= 1f;
                float duty = 0.3f + 0.15f * lfo;
                float arpDry = (_arpPhase < duty ? 1f : -1f) * _arpEnv * 0.12f * _layerGain[Arp];
                float echo = _delay[_delayPos];
                _delay[_delayPos] = arpDry + echo * 0.38f + padOut * _layerGain[Pad] * 0.08f;
                _delayPos++;
                if (_delayPos >= _delay.Length) _delayPos = 0;

                // ---- Lead: soft triangle with vibrato and glide
                _leadEnv += (_leadEnvTarget * _layerGain[Lead] - _leadEnv) * leadEnvRate;
                _leadFreq += (_leadTargetFreq - _leadFreq) * glide;
                _vibPhase += 5.2 * _invSr;
                float vib = 1f + 0.006f * (float)Math.Sin(_vibPhase * Math.PI * 2.0);
                _leadPhase += _leadFreq * vib * _invSr;
                if (_leadPhase >= 1f) _leadPhase -= 1f;
                float tri = 1f - 4f * Math.Abs(_leadPhase - 0.5f);
                float leadOut = tri * _leadEnv * 0.09f;

                // ---- Drums
                _kickEnv *= kickDecay;
                _kickPitch *= kickPitchDecay;
                _kickPhase += (48f + 110f * _kickPitch) * _invSr;
                float kick = (float)Math.Sin(_kickPhase * Math.PI * 2.0) * _kickEnv * 0.55f;

                float n = Noise();
                _snareEnv *= snareDecay;
                _snareLp += (n - _snareLp) * 0.35f;
                float snare = (_snareLp * 0.8f + n * 0.2f) * _snareEnv * 0.16f;

                _hatEnv *= hatDecay;
                _hatHp = 0.6f * (_hatHp + n - _hatPrev);
                _hatPrev = n;
                float hat = _hatHp * _hatEnv * 0.07f;

                float mix = padOut * _layerGain[Pad]
                          + bassOut * _layerGain[Bass]
                          + arpDry + echo * 0.6f
                          + leadOut
                          + kick * _layerGain[Kick]
                          + snare * _layerGain[Snare]
                          + hat * _layerGain[Hat];
                mix *= MasterGain;
                float o = mix / (1f + Math.Abs(mix)); // soft clip

                for (int c = 0; c < channels; c++) data[f * channels + c] = o;
            }
        }
    }
}
