using System;
using NUnit.Framework;
using Technomancer.Core;

namespace Technomancer.Tests
{
    public class AudioSynthTests
    {
        [Test]
        public void EverySoundEffectRendersCleanAudio()
        {
            for (int i = 0; i < SoundInfo.Count; i++)
            {
                var id = (SoundId)i;
                float[] b = SfxSynth.Render(id, 22050);
                Assert.Greater(b.Length, 200, id.ToString());
                Assert.Less(b.Length, 22050 * 2, id + " should be short");
                float peak = 0f;
                foreach (var s in b)
                {
                    Assert.IsFalse(float.IsNaN(s) || float.IsInfinity(s), id.ToString());
                    peak = Math.Max(peak, Math.Abs(s));
                }
                Assert.That(peak, Is.InRange(0.2f, 1f), id.ToString());
            }
        }

        [Test]
        public void MusicIsBoundedAndEvolves()
        {
            const int sr = 22050;
            var synth = new MusicSynth(sr, 7);
            var buffer = new float[2048 * 2];
            double sum = 0;
            float peak = 0f;
            int blocks = (sr * 180) / 2048; // three minutes
            var rmsPerBar = new System.Collections.Generic.List<double>();
            for (int b = 0; b < blocks; b++)
            {
                synth.Render(buffer, 2);
                double block = 0;
                for (int i = 0; i < buffer.Length; i++)
                {
                    float s = buffer[i];
                    Assert.IsFalse(float.IsNaN(s) || float.IsInfinity(s));
                    peak = Math.Max(peak, Math.Abs(s));
                    block += s * s;
                }
                sum += block;
                rmsPerBar.Add(Math.Sqrt(block / buffer.Length));
            }
            Assert.LessOrEqual(peak, 1f);
            Assert.Greater(Math.Sqrt(sum / (blocks * (double)buffer.Length)), 0.01, "music is audible");
            Assert.Greater(synth.BarsPlayed, 60);
            // Loudness varies over time (sections change), i.e. not a flat loop.
            double min = double.MaxValue, max = 0;
            for (int i = 50; i < rmsPerBar.Count; i++) { min = Math.Min(min, rmsPerBar[i]); max = Math.Max(max, rmsPerBar[i]); }
            Assert.Greater(max, min * 1.5);
        }

#if !UNITY_5_3_OR_NEWER
        [Test]
        public void MusicRenderDoesNotAllocate()
        {
            var synth = new MusicSynth(22050, 3);
            var buffer = new float[4096];
            synth.Render(buffer, 1);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 200; i++) synth.Render(buffer, 1);
            long after = GC.GetAllocatedBytesForCurrentThread();
            Assert.Less(after - before, 1024);
        }
#endif
    }
}
