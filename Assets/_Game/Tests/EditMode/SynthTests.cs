using NUnit.Framework;
using StandingWave.Audio;

namespace StandingWave.Tests
{
    public class SynthTests
    {
        [Test]
        public void Notes_AreAscendingPentatonic()
        {
            double prev = 0;
            for (int i = 0; i < Synth.NoteCount; i++) { double f = Synth.NoteFreq(i); Assert.Greater(f, prev); prev = f; }
            Assert.AreEqual(2.0, Synth.NoteFreq(5) / Synth.NoteFreq(0), 1e-6);
        }

        [Test]
        public void Samples_AreFinite_AndBounded()
        {
            var all = new[] { Synth.Pluck(220), Synth.Kick(), Synth.Hat(), Synth.Snare(), Synth.Pad(), Synth.Bass(), Synth.Arp(), Synth.Drums(), Synth.Lead() };
            foreach (var d in all)
            {
                Assert.Greater(d.Length, 100);
                foreach (var x in d) { Assert.IsFalse(float.IsNaN(x) || float.IsInfinity(x)); Assert.LessOrEqual(System.Math.Abs(x), 2.5f); }
            }
        }

        [Test]
        public void MusicLoops_ShareOneLength()
        {
            int n = (int)(Synth.LoopSeconds() * Synth.Rate);
            foreach (var d in new[] { Synth.Pad(), Synth.Bass(), Synth.Arp(), Synth.Drums(), Synth.Lead() }) Assert.AreEqual(n, d.Length);
        }
    }
}
