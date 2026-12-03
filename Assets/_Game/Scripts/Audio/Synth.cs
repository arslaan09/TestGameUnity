using System;

namespace StandingWave.Audio
{
    /// <summary>Pure sample synthesis (no Unity API) so it can be unit-tested.</summary>
    public static class Synth
    {
        public const int Rate = 44100;
        static readonly int[] Scale = { 0, 3, 5, 7, 10 }; // D minor pentatonic from D
        public const int NoteCount = 15;                    // three octaves
        const double D3 = 146.832;

        public static double NoteFreq(int index)
        {
            index = Math.Max(0, Math.Min(NoteCount - 1, index));
            int semis = Scale[index % 5] + 12 * (index / 5);
            return D3 * Math.Pow(2.0, semis / 12.0);
        }

        public static float[] Pluck(double freq, double seconds = 0.7, double decay = 5.0, double bright = 1.0)
        {
            int n = (int)(seconds * Rate);
            var d = new float[n];
            double w = 2 * Math.PI * freq / Rate;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Rate;
                double env = Math.Min(1.0, t / 0.004) * Math.Exp(-decay * t);
                double s = Math.Sin(w * i) + 0.35 * bright * Math.Sin(2 * w * i) * Math.Exp(-2 * t) + 0.15 * bright * Math.Sin(3 * w * i) * Math.Exp(-4 * t);
                d[i] = (float)(0.35 * env * s);
            }
            return d;
        }

        public static float[] Kick()
        {
            int n = (int)(0.32 * Rate); var d = new float[n]; double ph = 0;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Rate;
                double f = 45 + 110 * Math.Exp(-t * 28);
                ph += 2 * Math.PI * f / Rate;
                d[i] = (float)(0.9 * Math.Sin(ph) * Math.Exp(-t * 11) * Math.Min(1, t / 0.002));
            }
            return d;
        }

        public static float[] Hat()
        {
            int n = (int)(0.07 * Rate); var d = new float[n]; var r = new Random(7); double prev = 0;
            for (int i = 0; i < n; i++)
            {
                double x = r.NextDouble() * 2 - 1; double hp = x - prev; prev = x;
                d[i] = (float)(0.35 * hp * Math.Exp(-(double)i / Rate * 60));
            }
            return d;
        }

        public static float[] Snare()
        {
            int n = (int)(0.22 * Rate); var d = new float[n]; var r = new Random(11);
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Rate;
                double noise = (r.NextDouble() * 2 - 1) * Math.Exp(-t * 22);
                double tone = Math.Sin(2 * Math.PI * 190 * t) * Math.Exp(-t * 30);
                d[i] = (float)(0.55 * (0.7 * noise + 0.5 * tone));
            }
            return d;
        }

        public static float[] Blip(double freq, double seconds = 0.08)
        {
            int n = (int)(seconds * Rate); var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Rate;
                d[i] = (float)(0.3 * Math.Sign(Math.Sin(2 * Math.PI * freq * t)) * Math.Exp(-t * 35) * 0.5);
            }
            return d;
        }

        public static float[] Thud()
        {
            int n = (int)(0.25 * Rate); var d = new float[n]; var r = new Random(3);
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Rate;
                d[i] = (float)(0.7 * (Math.Sin(2 * Math.PI * (90 - 40 * t * 4) * t) * 0.8 + (r.NextDouble() * 2 - 1) * 0.2) * Math.Exp(-t * 16));
            }
            return d;
        }

        /// <summary>Arpeggio jingle from scale note indices at a fixed step length.</summary>
        public static float[] Jingle(int[] notes, double step = 0.12, double tail = 0.5)
        {
            int n = (int)((notes.Length * step + tail) * Rate); var d = new float[n];
            for (int k = 0; k < notes.Length; k++)
            {
                var p = Pluck(NoteFreq(notes[k]), 0.6, 4.0);
                Mix(d, p, (int)(k * step * Rate), 1f, false);
            }
            return d;
        }

        public static void Mix(float[] dst, float[] src, int offset, float gain, bool wrap)
        {
            for (int i = 0; i < src.Length; i++)
            {
                int j = offset + i;
                if (j >= dst.Length) { if (!wrap) break; j %= dst.Length; }
                dst[j] += src[i] * gain;
            }
        }

        // ---------- music layers: 4 bars of 4/4 = 16 beats ----------
        public const int LoopBeats = 16;
        public static double LoopSeconds(double bpm = 96) => LoopBeats * 60.0 / bpm;

        static double Snap(double freq, double loopSec) => Math.Max(1.0, Math.Round(freq * loopSec)) / loopSec;

        public static float[] Pad(double bpm = 96)
        {
            double L = LoopSeconds(bpm); int n = (int)(L * Rate); var d = new float[n];
            double[] chord = { 146.83, 174.61, 220.0, 261.63 };
            for (int c = 0; c < chord.Length; c++)
            {
                double f = Snap(chord[c], L), f2 = Snap(chord[c] * 1.004, L);
                double lfo = Snap(0.3 + 0.1 * c, L);
                for (int i = 0; i < n; i++)
                {
                    double t = (double)i / Rate;
                    d[i] += (float)(0.07 * (Math.Sin(2 * Math.PI * f * t) + Math.Sin(2 * Math.PI * f2 * t)) * (0.7 + 0.3 * Math.Sin(2 * Math.PI * lfo * t)));
                }
            }
            return d;
        }

        public static float[] Bass(double bpm = 96)
        {
            double L = LoopSeconds(bpm), beat = 60.0 / bpm; int n = (int)(L * Rate); var d = new float[n];
            double[] seq = { 73.42, 73.42, 87.31, 73.42, 98.0, 98.0, 110.0, 87.31 };
            for (int b = 0; b < LoopBeats; b += 2)
            {
                var p = Pluck(seq[(b / 2) % seq.Length], 1.1, 3.0, 0.2);
                Mix(d, p, (int)(b * beat * Rate), 1.3f, true);
            }
            return d;
        }

        public static float[] Arp(double bpm = 96)
        {
            double L = LoopSeconds(bpm), beat = 60.0 / bpm; int n = (int)(L * Rate); var d = new float[n];
            int[] pat = { 5, 7, 9, 10, 12, 10, 9, 7 };
            var cache = new float[pat.Length][];
            for (int i = 0; i < pat.Length; i++) cache[i] = Pluck(NoteFreq(pat[i]), 0.25, 14.0);
            for (int s = 0; s < LoopBeats * 4; s++)
                Mix(d, cache[s % pat.Length], (int)(s * beat / 4 * Rate), 0.55f, true);
            return d;
        }

        public static float[] Drums(double bpm = 96)
        {
            double L = LoopSeconds(bpm), beat = 60.0 / bpm; int n = (int)(L * Rate); var d = new float[n];
            var k = Kick(); var s = Snare(); var h = Hat();
            for (int b = 0; b < LoopBeats; b++)
            {
                Mix(d, k, (int)(b * beat * Rate), 0.8f, true);
                if (b % 4 == 1 || b % 4 == 3) Mix(d, s, (int)(b * beat * Rate), 0.7f, true);
                Mix(d, h, (int)((b + 0.5) * beat * Rate), 0.6f, true);
            }
            return d;
        }

        public static float[] Lead(double bpm = 96)
        {
            double L = LoopSeconds(bpm), beat = 60.0 / bpm; int n = (int)(L * Rate); var d = new float[n];
            int[] mel = { 8, 9, 10, 9, 8, 7, 5, 7 };
            for (int b = 0; b < LoopBeats; b += 2)
                Mix(d, Pluck(NoteFreq(mel[(b / 2) % mel.Length]), 0.9, 3.5, 1.6), (int)(b * beat * Rate), 0.7f, true);
            return d;
        }
    }
}
