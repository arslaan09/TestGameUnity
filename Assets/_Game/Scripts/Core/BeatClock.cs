using System;

namespace StandingWave.Core
{
    /// <summary>Metronome anchored to the audio DSP clock. All maths is on doubles of seconds, so it is testable without audio.</summary>
    public sealed class BeatClock
    {
        public double Origin;
        public double Bpm = 96;
        public double BeatLength => 60.0 / Bpm;

        public void Start(double originDsp, double bpm) { Origin = originDsp; Bpm = bpm; }

        /// <summary>Change tempo without a phase jump at <paramref name="nowDsp"/>.</summary>
        public void Retempo(double nowDsp, double bpm)
        {
            double beats = (nowDsp - Origin) / BeatLength;
            Bpm = bpm;
            Origin = nowDsp - beats * BeatLength;
        }

        /// <summary>Signed seconds from the nearest beat (negative = early).</summary>
        public double Offset(double dsp)
        {
            double t = (dsp - Origin) / BeatLength;
            return (t - Math.Round(t)) * BeatLength;
        }

        public bool IsPerfect(double dsp, double window) => Math.Abs(Offset(dsp)) <= window;
        public double Phase(double dsp) { double t = (dsp - Origin) / BeatLength; return t - Math.Floor(t); }
        public long BeatIndex(double dsp) => (long)Math.Floor((dsp - Origin) / BeatLength);
    }

    public sealed class HarmonyMeter
    {
        public int Streak { get; private set; }
        public int Multiplier => Math.Min(4, 1 + Streak / 3);

        /// <summary>Returns true when the multiplier just went up.</summary>
        public bool Perfect()
        {
            int before = Multiplier;
            Streak++;
            return Multiplier > before;
        }

        public void Miss() => Streak = 0;
        public void Reset() => Streak = 0;
    }
}
