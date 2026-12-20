using System;

namespace Technomancer.Core
{
    /// <summary>
    /// Procedural sound-effect synthesiser. Every effect is generated from oscillators, noise and
    /// envelopes, so the game ships with no third-party audio assets.
    /// </summary>
    public static class SfxSynth
    {
        private const float TwoPi = (float)(Math.PI * 2.0);

        public static float[] Render(SoundId id, int sampleRate)
        {
            var noise = new Rng(1000 + (int)id);
            switch (id)
            {
                case SoundId.Railgun: return Railgun(sampleRate, noise);
                case SoundId.MachineGun: return MachineGun(sampleRate, noise);
                case SoundId.Burst: return BurstShot(sampleRate, noise);
                case SoundId.Thumper: return Thump(sampleRate, noise);
                case SoundId.Laser: return LaserHum(sampleRate, noise);
                case SoundId.Sniper: return SniperCrack(sampleRate, noise);
                case SoundId.EnemyDestroyed: return Shatter(sampleRate, noise);
                case SoundId.TowerBuilt: return Arpeggio(sampleRate, new[] { 0, 7, 12 }, 0.075f, 523.25f, 0.5f, false);
                case SoundId.TowerUpgraded: return Arpeggio(sampleRate, new[] { 0, 4, 7, 12, 16 }, 0.065f, 587.33f, 0.45f, true);
                case SoundId.EnemyEscaped: return Alarm(sampleRate);
                case SoundId.WaveStart: return Swell(sampleRate, noise);
                case SoundId.WaveComplete: return Arpeggio(sampleRate, new[] { 0, 3, 7, 10, 12 }, 0.09f, 440f, 0.4f, true);
                case SoundId.GameOver: return GameOverTheme(sampleRate);
                case SoundId.UiClick: return Blip(sampleRate, 1320f, 0.035f);
                case SoundId.TowerSold: return Arpeggio(sampleRate, new[] { 12, 7, 0 }, 0.06f, 440f, 0.4f, false);
                case SoundId.Invalid: return Buzz(sampleRate);
                case SoundId.Explosion: return Explosion(sampleRate, noise);
                default: return new float[1];
            }
        }

        private static float[] Buffer(int sr, float seconds) => new float[Math.Max(1, (int)(sr * seconds))];

        private static float Env(float t, float attack, float decay)
        {
            if (t < attack) return t / attack;
            return (float)Math.Exp(-(t - attack) / decay);
        }

        private static float Saw(float phase) => 2f * (phase - (float)Math.Floor(phase + 0.5f));
        private static float Square(float phase, float duty = 0.5f) => (phase - (float)Math.Floor(phase)) < duty ? 1f : -1f;
        private static float Tri(float phase) => 1f - 4f * Math.Abs((phase - (float)Math.Floor(phase)) - 0.5f);

        private static void Normalize(float[] b, float peak)
        {
            float max = 1e-6f;
            for (int i = 0; i < b.Length; i++) max = Math.Max(max, Math.Abs(b[i]));
            float g = peak / max;
            for (int i = 0; i < b.Length; i++) b[i] *= g;
            // Tiny fades to avoid clicks.
            int fade = Math.Min(b.Length / 4, 64);
            for (int i = 0; i < fade; i++)
            {
                float k = i / (float)fade;
                b[i] *= k;
                b[b.Length - 1 - i] *= k;
            }
        }

        private static float[] Railgun(int sr, Rng n)
        {
            var b = Buffer(sr, 0.45f);
            float phase = 0f, lp = 0f;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)sr;
                float f = 2400f * (float)Math.Exp(-t * 9f) + 140f;
                phase += f / sr;
                lp += (n.Range(-1f, 1f) - lp) * 0.25f;
                float zap = (Saw(phase) * 0.6f + (float)Math.Sin(phase * TwoPi * 0.5f) * 0.4f) * Env(t, 0.002f, 0.12f);
                float crack = lp * Env(t, 0.001f, 0.03f) * 1.4f;
                b[i] = zap + crack;
            }
            Normalize(b, 0.9f);
            return b;
        }

        private static float[] MachineGun(int sr, Rng n)
        {
            var b = Buffer(sr, 0.07f);
            float phase = 0f, hp = 0f, prev = 0f;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)sr;
                phase += (520f - t * 3000f) / sr;
                float x = n.Range(-1f, 1f);
                hp = 0.7f * (hp + x - prev);
                prev = x;
                b[i] = (hp * 0.8f + Square(phase, 0.3f) * 0.35f) * Env(t, 0.001f, 0.018f);
            }
            Normalize(b, 0.8f);
            return b;
        }

        private static float[] BurstShot(int sr, Rng n)
        {
            var b = Buffer(sr, 0.18f);
            float phase = 0f, lp = 0f;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)sr;
                phase += (330f * (float)Math.Exp(-t * 14f) + 90f) / sr;
                lp += (n.Range(-1f, 1f) - lp) * 0.15f;
                b[i] = ((float)Math.Sin(phase * TwoPi) * 0.8f + Square(phase * 2f) * 0.15f) * Env(t, 0.002f, 0.06f) + lp * Env(t, 0.001f, 0.025f);
            }
            Normalize(b, 0.85f);
            return b;
        }

        private static float[] Thump(int sr, Rng n)
        {
            var b = Buffer(sr, 0.38f);
            float phase = 0f, lp = 0f;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)sr;
                phase += (150f * (float)Math.Exp(-t * 18f) + 42f) / sr;
                lp += (n.Range(-1f, 1f) - lp) * 0.05f;
                b[i] = (float)Math.Sin(phase * TwoPi) * Env(t, 0.003f, 0.12f) + lp * 1.2f * Env(t, 0.002f, 0.05f);
            }
            Normalize(b, 0.95f);
            return b;
        }

        private static float[] LaserHum(int sr, Rng n)
        {
            var b = Buffer(sr, 0.7f);
            float p1 = 0f, p2 = 0f, lp = 0f;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)sr;
                float vib = 1f + 0.01f * (float)Math.Sin(t * TwoPi * 22f);
                float f = (660f + 220f * (float)Math.Exp(-t * 6f)) * vib;
                p1 += f / sr;
                p2 += f * 1.503f / sr;
                float raw = Saw(p1) * 0.6f + Square(p2, 0.25f) * 0.25f;
                lp += (raw - lp) * 0.35f;
                float env = t < 0.04f ? t / 0.04f : (t > 0.45f ? Math.Max(0f, 1f - (t - 0.45f) / 0.25f) : 1f);
                b[i] = lp * env;
            }
            Normalize(b, 0.6f);
            return b;
        }

        private static float[] SniperCrack(int sr, Rng n)
        {
            var b = Buffer(sr, 0.25f);
            float phase = 0f, hp = 0f, prev = 0f;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)sr;
                phase += (1600f * (float)Math.Exp(-t * 25f) + 260f) / sr;
                float x = n.Range(-1f, 1f);
                hp = 0.85f * (hp + x - prev);
                prev = x;
                b[i] = hp * Env(t, 0.0005f, 0.02f) * 1.3f + (float)Math.Sin(phase * TwoPi) * Env(t, 0.001f, 0.07f) * 0.7f;
            }
            Normalize(b, 0.85f);
            return b;
        }

        private static float[] Shatter(int sr, Rng n)
        {
            var b = Buffer(sr, 0.3f);
            float[] freqs = { 1760f, 1320f, 990f };
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)sr;
                float v = 0f;
                for (int k = 0; k < freqs.Length; k++)
                {
                    float start = k * 0.035f;
                    if (t < start) continue;
                    float tt = t - start;
                    v += (float)Math.Sin(TwoPi * freqs[k] * tt) * Env(tt, 0.001f, 0.05f) * 0.5f;
                }
                v += n.Range(-1f, 1f) * Env(t, 0.001f, 0.035f) * 0.5f;
                b[i] = v;
            }
            Normalize(b, 0.7f);
            return b;
        }

        private static float[] Explosion(int sr, Rng n)
        {
            var b = Buffer(sr, 0.35f);
            float lp = 0f, phase = 0f;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)sr;
                lp += (n.Range(-1f, 1f) - lp) * (0.3f * (float)Math.Exp(-t * 6f) + 0.03f);
                phase += (120f * (float)Math.Exp(-t * 10f) + 50f) / sr;
                b[i] = lp * 2f * Env(t, 0.002f, 0.1f) + (float)Math.Sin(phase * TwoPi) * Env(t, 0.002f, 0.08f) * 0.6f;
            }
            Normalize(b, 0.8f);
            return b;
        }

        private static float[] Arpeggio(int sr, int[] semitones, float noteLength, float root, float decay, bool shimmer)
        {
            float total = semitones.Length * noteLength + decay;
            var b = Buffer(sr, total);
            for (int k = 0; k < semitones.Length; k++)
            {
                float f = root * (float)Math.Pow(2.0, semitones[k] / 12.0);
                int start = (int)(k * noteLength * sr);
                float phase = 0f, phase2 = 0f;
                for (int i = start; i < b.Length; i++)
                {
                    float t = (i - start) / (float)sr;
                    phase += f / sr;
                    phase2 += f * 2.005f / sr;
                    float v = Square(phase, 0.25f) * 0.35f + Tri(phase) * 0.5f;
                    if (shimmer) v += (float)Math.Sin(phase2 * TwoPi) * 0.25f;
                    b[i] += v * Env(t, 0.003f, decay * 0.35f);
                }
            }
            Normalize(b, 0.6f);
            return b;
        }

        private static float[] Alarm(int sr)
        {
            var b = Buffer(sr, 0.45f);
            float phase = 0f, lp = 0f;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)sr;
                float f = t < 0.18f ? 392f : 261.6f;
                phase += f / sr;
                lp += (Saw(phase) - lp) * 0.2f;
                float env = (t < 0.18f ? Env(t, 0.005f, 0.12f) : Env(t - 0.18f, 0.005f, 0.15f));
                b[i] = lp * env;
            }
            Normalize(b, 0.7f);
            return b;
        }

        private static float[] Swell(int sr, Rng n)
        {
            var b = Buffer(sr, 1.0f);
            float[] chord = { 220f, 261.63f, 329.63f, 440f };
            var phases = new float[chord.Length * 2];
            float lp = 0f;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)sr;
                float v = 0f;
                for (int k = 0; k < chord.Length; k++)
                {
                    phases[k * 2] += chord[k] * 1.003f / sr;
                    phases[k * 2 + 1] += chord[k] * 0.997f / sr;
                    v += Saw(phases[k * 2]) + Saw(phases[k * 2 + 1]);
                }
                float cutoff = 0.02f + 0.25f * MathUtil.Clamp01(t / 0.6f);
                lp += (v * 0.12f - lp) * cutoff;
                float env = t < 0.55f ? t / 0.55f : Math.Max(0f, 1f - (t - 0.55f) / 0.45f);
                b[i] = lp * env;
            }
            Normalize(b, 0.6f);
            return b;
        }

        private static float[] GameOverTheme(int sr)
        {
            var b = Buffer(sr, 1.8f);
            float[] notes = { 440f, 349.23f, 293.66f, 220f };
            for (int k = 0; k < notes.Length; k++)
            {
                int start = (int)(k * 0.22f * sr);
                float phase = 0f, lp = 0f;
                for (int i = start; i < b.Length; i++)
                {
                    float t = (i - start) / (float)sr;
                    phase += notes[k] / sr;
                    lp += (Saw(phase) - lp) * 0.12f;
                    b[i] += lp * Env(t, 0.01f, k == notes.Length - 1 ? 0.6f : 0.25f) * 0.5f;
                }
            }
            float dp = 0f;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)sr;
                dp += 55f / sr;
                b[i] += (float)Math.Sin(dp * TwoPi) * 0.35f * Math.Min(1f, t / 0.3f) * Math.Max(0f, 1f - t / 1.8f);
            }
            Normalize(b, 0.7f);
            return b;
        }

        private static float[] Blip(int sr, float f, float length)
        {
            var b = Buffer(sr, length);
            float phase = 0f;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)sr;
                phase += f / sr;
                b[i] = Tri(phase) * Env(t, 0.001f, length * 0.35f);
            }
            Normalize(b, 0.5f);
            return b;
        }

        private static float[] Buzz(int sr)
        {
            var b = Buffer(sr, 0.14f);
            float phase = 0f;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)sr;
                phase += 110f / sr;
                b[i] = Square(phase) * 0.5f * Env(t, 0.002f, 0.06f);
            }
            Normalize(b, 0.45f);
            return b;
        }
    }
}
